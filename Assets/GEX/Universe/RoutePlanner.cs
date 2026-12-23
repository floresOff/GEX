using System;

namespace Gex.Universe
{
    public enum TravelStyle { Local, Direct, Express, Careful, Risk, Convoy, Economy }

    [Serializable]
    public sealed class Itinerary
    {
        public int[] path=Array.Empty<int>();
        public int cursor, lanes, waypoint, plannedAt, excluded;
        public int seconds, fastest, peak, fastestPeak, hotSpot, bypassed, exposure, fuel;
        public int expectedThreat, storm;
        public TravelStyle style;
        public bool Active=>cursor+1<path.Length;
        public int Next=>Active?path[cursor+1]:-1;
        public int End=>path.Length==0?-1:path[path.Length-1];
        public bool Express=>Active && (lanes & (1<<cursor))!=0;
        public int Direction=>Express?GreatRing.Direction(path[cursor],Next):0;
    }

    // Dijkstra over directed arrivals, not just sector IDs. A freighter entering
    // through the far gate may have several extra kilometres to the next exit.
    // The static geometry is shared. Each simulation owns its own search scratchpad.
    internal sealed class RoutePlanner
    {
        readonly struct Leg
        {
            public readonly float direct, approach, along;
            public Leg(int sector,Place position,int to)
            {
                direct=(position-Atlas.Gate(sector,to)).Length;
                int flow=GreatRing.Direction(sector,to);
                approach=along=0;
                if(flow==0)return;
                float t=BoardingPoint(sector,position,flow);
                approach=(position-GreatRing.Point(sector,t,flow)).Length;
                float offset=GreatRing.Along(sector,t,flow);
                along=flow>0?GreatRing.Length(sector,flow)-offset:offset;
            }
        }

        sealed class Arrival
        {
            public int sector;
            public Place position;
            public Leg[] paths;
        }

        static readonly Arrival[] arrivals;
        static readonly int[][] exits=new int[Atlas.Count][];
        static readonly int origin;
        static RoutePlanner()
        {
            foreach(var list in Atlas.Links)origin+=list.Length;
            arrivals=new Arrival[origin];
            int id=0;
            for(int s=0;s<Atlas.Count;s++)
            {
                exits[s]=new int[Atlas.Links[s].Length];
                for(int i=0;i<exits[s].Length;i++)
                {
                    int next=Atlas.Links[s][i];
                    exits[s][i]=id;
                    arrivals[id++]=new Arrival { sector=next,position=Atlas.Gate(next,s)*.95f };
                }
            }
            foreach(var a in arrivals)
            {
                int[] targets=Atlas.Links[a.sector];
                a.paths=new Leg[targets.Length];
                for(int i=0;i<targets.Length;i++)a.paths[i]=new Leg(a.sector,a.position,targets[i]);
            }
        }

        internal static float BoardingPoint(int sector,Place point,int direction)
        {
            float t=GreatRing.Nearest(sector,point);
            if((point-GreatRing.Point(sector,t,direction)).Length<65)return t;
            return Math.Min(.975f,Math.Max(.025f,t));
        }

        struct Cost
        {
            public int previous, visited, hops, lanes, peak, hotSpot, exposure;
            public float seconds, score, burn;
        }
        readonly Cost[] reached=new Cost[origin+1];
        readonly bool[] closed=new bool[origin];
        readonly int[] pending=new int[origin];
        readonly Leg[] departure=new Leg[Atlas.Count];
        readonly int[] threat=new int[Atlas.Count];
        readonly float[] speed=new float[Atlas.Count];
        int finish;

        Cost Search(Vessel ship,int target,Place dock,float caution,float economy,int excluded)
        {
            int start=ship.sector;
            bool small=ship.Radius<=16;
            for(int i=0;i<origin;i++)
            {
                closed[i]=false;
                reached[i].score=float.PositiveInfinity;
            }
            reached[origin]=new Cost { visited=excluded|(1<<start),hotSpot=start };
            int current=origin,s=start,count=0;
            finish=-1;
            var best=new Cost {score=float.PositiveInfinity};
            for(;;)
            {
                var old=reached[current];
                if(old.score>=best.score)break;
                if(s==target)
                {
                    var point=current==origin?ship.pos:arrivals[current].position;
                    float distance=Math.Max(0,(point-dock).Length-160);
                    float time=distance/speed[s]+2;
                    float score=old.score+time+distance*economy;
                    if(score<best.score)
                    {
                        finish=current;
                        best=old;best.score=score;best.seconds+=time;best.burn+=distance;
                    }
                }
                else
                {
                    var legs=current==origin?departure:arrivals[current].paths;
                    for(int i=0;i<exits[s].Length;i++)
                    {
                        int id=exits[s][i];
                        if(closed[id])continue;
                        int dest=arrivals[id].sector;
                        if((old.visited&(1<<dest))!=0)continue;
                        var leg=legs[i];
                        float seconds=leg.direct/speed[s]+1;
                        float burn=leg.direct;
                        int lanes=old.lanes;
                        if(small && leg.along>410)
                        {
                            float express=leg.approach/speed[s]+leg.along/GreatRing.Speed+1.6f;
                            float railFuel=leg.approach+leg.along*World.RailRate;
                            if(express+railFuel*economy<seconds+burn*economy)
                            {
                                lanes|=1<<old.hops;
                                seconds=express;
                                burn=railFuel;
                            }
                        }
                        int risk=threat[dest];
                        float score=old.score+seconds+burn*economy+caution*risk;
                        if(score>=reached[id].score || score>=best.score)continue;
                        if(float.IsPositiveInfinity(reached[id].score))pending[count++]=id;
                        reached[id]=new Cost {
                            previous=current,visited=old.visited|(1<<dest),lanes=lanes,hops=old.hops+1,
                            peak=Math.Max(risk,old.peak),hotSpot=risk>old.peak?dest:old.hotSpot,
                            exposure=old.exposure+risk,seconds=old.seconds+seconds,score=score,burn=old.burn+burn
                        };
                    }
                }
                if(count==0)break;
                int bestIndex=0;
                for(int j=1;j<count;j++)
                    if(reached[pending[j]].score<reached[pending[bestIndex]].score)bestIndex=j;
                current=pending[bestIndex];
                pending[bestIndex]=pending[--count];
                closed[current]=true;
                s=arrivals[current].sector;
            }
            if(finish<0)throw new InvalidOperationException("No connected route");
            return best;
        }

        internal Itinerary Plot(World world,Vessel ship,int target,Place point,bool guarded,int excluded)
        {
            var captain=world.people[ship.captain];
            int speedLimit=ship.Plan.speed*(80+world.Proficiency(captain,Discipline.Navigation)/3)/100;
            if(guarded)speedLimit=Math.Min(speedLimit,225);
            if(ship.health<50)speedLimit=speedLimit*2/3;
            if(ship.fuel==0)speedLimit=Math.Min(48,speedLimit);
            for(int i=0;i<Atlas.Count;i++)
            {
                speed[i]=i==world.storm?speedLimit*.75f:speedLimit;
                threat[i]=world.Threat(ship,i,guarded);
            }
            int[] targets=Atlas.Links[ship.sector];
            for(int i=0;i<targets.Length;i++)departure[i]=new Leg(ship.sector,ship.pos,targets[i]);
            var fast=Search(ship,target,point,0,0,excluded);
            float concern=105-captain.courage-captain.ambition*.16f+captain.fatigue*.18f+(100-ship.health)*.67f;
            if(ship.goods>=0)
            {
                concern+=Math.Min(26,ship.load*Goods.Price[ship.goods]/550);
                if(Goods.Vital(ship.goods) && ship.goal>=0 && world.sites[ship.goal].shortage==ship.goods)
                    concern-=captain.empathy*.27f;
            }
            if(ship.task==Activity.Ferry)concern+=26;
            if(ship.task==Activity.Patrol)concern*=.23f;
            if(captain.carefulUntil>world.tick)concern+=22;
            if(ship.group>0)concern=world.Attitude(ship,concern);
            float caution=Math.Max(.02f,Math.Min(1.55f,concern*.01f));
            float economy=(ship.Fill<25?3.5f:ship.Fill<45?1.2f:.18f)/ship.Plan.rangePerUnit;
            var best=Search(ship,target,point,caution*caution*.62f,economy,excluded);
            var path=new int[best.hops+1];
            int at=finish;
            for(int i=best.hops;i>0;i--)
            {
                path[i]=arrivals[at].sector;
                at=reached[at].previous;
            }
            path[0]=ship.sector;
            var style=best.hops==0?TravelStyle.Local:guarded?TravelStyle.Convoy:
                best.exposure<fast.exposure && best.seconds>fast.seconds+.01f?TravelStyle.Careful:
                best.burn<fast.burn-350 && best.seconds>fast.seconds+.01f?TravelStyle.Economy:
                best.peak>=68?TravelStyle.Risk:best.lanes!=0?TravelStyle.Express:TravelStyle.Direct;
            return new Itinerary {
                path=path,lanes=best.lanes,seconds=(int)Math.Ceiling(best.seconds),peak=best.peak,
                exposure=best.exposure,hotSpot=best.hotSpot,fastest=(int)Math.Ceiling(fast.seconds),
                fastestPeak=fast.peak,bypassed=fast.hotSpot,style=style,plannedAt=world.tick,excluded=excluded,
                storm=world.storm,fuel=(int)Math.Ceiling(best.burn/ship.Plan.rangePerUnit),
                expectedThreat=path.Length>1?threat[path[1]]:0
            };
        }
    }
}
