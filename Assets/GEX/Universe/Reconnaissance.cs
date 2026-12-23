using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    [Serializable]
    public sealed class Cordon
    {
        public int id, owner, victim, from, to, craft, placed, expires, predicted, seen, war;
        public Place pos;
        public bool Known(int nation)=>(seen&(1<<nation))!=0;
        public string Lane=>Atlas.Names[from]+" → "+Atlas.Names[to];
    }

    public sealed partial class World
    {
        public List<Cordon> hazards=new List<Cordon>();

        // A scanner covers exactly one approach, except for domestic traffic control.
        static Place Marker(int to,int from)=>Atlas.Gate(to,from)*.91f+new Place(0,125,0);
        static bool Seeding(Vessel v)=>v.task==Activity.Relay || v.task==Activity.Minefield || v.task==Activity.Geoscan;
        static void ClearWatch(Vessel v)
        {
            if(v.payload==3)v.prospect=-1;
            v.watchFrom=v.watchTo=v.watched=v.reportChance=v.payload=0;
        }

        public bool Tracking(Flow f)
        {
            if(visibility==null || relayRevision!=visibleRevision)CacheCoverage();
            return Sees(f.observer,f.from,f.to);
        }
        public bool Armed(Cordon h)=>h.war>0 && wars[h.war-1].Active;

        public static int WindowChance(Flow f,int slot)
        {
            // Blend a sparse histogram with the short-horizon predictor. A stale
            // model without a live sensor can only contribute its long-run mean.
            int history=(f.found[slot]+1)*1000/(f.windows[slot]+5);
            int signal=f.coverage>0?f.predicted:f.baseRate;
            return (history+2*signal)/3;
        }
        int Relevance(Flow f,int arrival)
        {
            if(f.valuable<2 || tick-f.lastRich>3*Day || f.watches<5 || f.coverage==0)return 0;
            int probability=WindowChance(f,arrival/Window%Slots);
            int ratio=100-62*f.seenGuard/Math.Max(1,f.valuable);
            int worth=Clamp(f.estimatedValue,330,7000);
            networks[f.observer].consultations++;
            return (int)((long)probability*worth*ratio/100000);
        }

        bool CanIntercept(Treaty t,int f)
        {
            if(t==null || t.truce>tick || t.alliance)return false;
            if(t.war>0)return true;
            return t.value<=-24 && (t.a==f?t.strainA:t.strainB)>=26 && nations[f].campaign==0;
        }
        Flow CordonCandidate(Vessel v)
        {
            int best=0;
            Flow candidate=null;
            foreach(var f in channels)
            {
                if(f.observer!=v.owner || f.actor==v.owner || f.actor==Player)continue;
                var t=Pair(v.owner,f.actor);
                if(!CanIntercept(t,v.owner))continue;
                int distance=Atlas.Distance(v.sector,f.to);
                int signal=Relevance(f,tick+25+distance*16);
                if(signal<52 || f.valuable<3 || f.predicted<90)continue;
                if(rulers[f.to]!=v.owner && rulers[f.to]!=f.actor)continue;
                bool occupied=false;
                foreach(var c in hazards)if(c.owner==v.owner && c.from==f.from && c.to==f.to){occupied=true;break;}
                if(occupied)continue;
                int priority=signal-(distance*12+protection[f.to]*2)+(t.war>0?95:0);
                if(priority<=best)continue;
                candidate=f;best=priority;
            }
            return candidate;
        }

        bool Lookout(Vessel v,out int from,out int to)
        {
            int best=0;from=to=-1;
            var cabinet=nations[v.owner];
            if(visibility==null || relayRevision!=visibleRevision)CacheCoverage();
            for(int s=0;s<Atlas.Count;s++)
            {
                int host=rulers[s];
                if(host==v.owner)continue;
                var t=Pair(v.owner,host);
                if(t.alliance || t.value>24 && t.incidents==0)continue;
                int dispute=Math.Max(t.strainA,t.strainB);
                int interest=10+Math.Max(0,-t.value)/2+dispute/3+(t.war!=0?65:0)+
                    Math.Min(30,cabinet.traffic[s]/7)+LocalStations(s).Count+cabinet.commerce/8-
                    6*Atlas.Distance(v.sector,s)-protection[s]/3;
                foreach(int origin in Atlas.Links[s])
                {
                    if(Sees(v.owner,origin,s))continue;
                    var traffic=Signal(v.owner,host,s,origin);
                    int reports=traffic==null?0:Math.Min(40,traffic.valuable*2);
                    int mark=interest+reports+(rulers[origin]==v.owner?16:0)+
                        (Atlas.RingEdge(s,origin)?19:0)+Roll(30);
                    if(mark<=best)continue;
                    best=mark;from=origin;to=s;
                }
            }
            return to>=0;
        }

        Station Outfitter(Vessel v,int sector,bool mine)
        {
            Station choice=null;
            int best=int.MaxValue;
            foreach(var s in sites)
            {
                if(s.Project || s.paused || s.owner==Player || !Allowed(s.owner,v.owner,Survey) ||
                    Supply(s,Survey)<1 || mine && Supply(s,Missile)<2)continue;
                int n=Atlas.Distance(v.sector,s.sector)+Atlas.Distance(s.sector,sector);
                int price=s.owner==v.owner?0:Ask(s,Survey,v.owner)+(mine?2*Ask(s,Missile,v.owner):0);
                int rank=price+n*68;
                if(rank>=best || Available(v.owner)<price)continue;
                best=rank;choice=s;
            }
            return choice;
        }

        bool ReconOrder(Vessel v,Person p)
        {
            var net=networks[v.owner];
            if(tick<net.next || v.health<65 || v.Fill<38 || v.Radius>19 || p.fatigue>63 || v.hold ||
                Available(v.owner)<75000 || v.restrictSector>=0)return false;
            net.next=tick+110;
            foreach(var ship in ActiveShips)if(ship.owner==v.owner && (ship.payload==1 || ship.payload==2))return false;
            int mines=0,probes=0;
            foreach(var c in hazards)if(c.owner==v.owner)mines++;
            foreach(var l in relays)if(l.owner==v.owner)probes++;
            var flow=mines<2?CordonCandidate(v):null;
            bool mine=flow!=null;
            if(!mine && probes>=2+nations[v.owner].commerce/29){net.next=tick+Day;return false;}
            int from,to;
            if(mine){from=flow.from;to=flow.to;}
            else if(!Lookout(v,out from,out to))return false;
            var supplier=Outfitter(v,to,mine);
            if(supplier==null)return false;
            v.watchFrom=from;v.watchTo=to;v.watched=mine?flow.actor:rulers[to];
            v.payload=mine?2:1;
            v.reportChance=mine?flow.predicted:0;
            v.task=Activity.KitOut;v.goal=supplier.id;p.plan=Intention.Security;
            net.next=tick+Day*(mine?2:3)+Roll(320);
            p.Remember("Аппаратура · "+supplier.name+" · "+Atlas.Names[from]+" → "+Atlas.Names[to]);
            return true;
        }

        void FetchGear(Vessel v,Person p)
        {
            var s=sites[v.dock];
            bool mine=v.payload==2;
            int price=Lot(s,Survey,1,true,v.owner);
            int ammunition=mine?Lot(s,Missile,2,true,v.owner):0;
            if(s.paused || s.Project || s.owner==Player || !Allowed(v.owner,s.owner,Survey) ||
                Supply(s,Survey)<1 || mine && Supply(s,Missile)<2 || Available(v.owner)<price+ammunition ||
                mine && !CanIntercept(Pair(v.owner,v.watched),v.owner))
            {
                ClearWatch(v);Finish(v);return;
            }
            void Load(int g,int amount,int total)
            {
                s.stock[g]-=amount;v.fittings[g]+=amount;
                Transfer(v.owner,s.owner,total);
                s.turnover+=total;s.balance+=total;v.profit-=total;
                Traded(g,amount,total);TrackTrade(s.owner,v.owner,g,amount,total);
            }
            Load(Survey,1,price);
            if(mine)Load(Missile,2,ammunition);
            v.task=v.payload==3?Activity.Geoscan:mine?Activity.Minefield:Activity.Relay;v.goal=v.watchTo;v.wait=2;
            p.Remember((v.payload==3?"Поиск сырья · ":mine?"Охрана перехода · ":"Наблюдение · ")+Atlas.Names[v.watchTo]);
        }

        void DeployGear(Vessel v,Person p)
        {
            int f=v.owner,to=v.watchTo,from=v.watchFrom;
            var net=networks[f];
            bool mine=v.payload==2;
            v.dock=-1;
            v.fittings[Survey]--;ledger.used[Survey]++;
            if(v.payload==3)
            {
                PlaceSpectrometer(v,p);
                ClearWatch(v);PayCaptain(v,14);Finish(v);
                return;
            }
            var where=v.pos;
            // A ceasefire during transit converts the already transported kit to
            // an inert listening post. Spare ordnance is consumed by safe disposal.
            if(mine){v.fittings[Missile]-=2;ledger.used[Missile]+=2;}
            var pair=Pair(f,v.watched);
            if(mine && CanIntercept(pair,f))
            {
                int expected=v.reportChance;
                var c=new Cordon {owner=f,from=from,to=to,placed=tick,expires=tick+Day*14,
                    id=++ledger.minefields,victim=v.watched,war=pair.war,predicted=expected,seen=1<<f,craft=v.id,pos=where};
                hazards.Add(c);net.mines++;
                if(c.war==0)ledger.covert++;
                string line=(c.war==0?"Спящая мина":"Мина")+" · "+c.Lane+" · прогноз "+(expected/10)+"%";
                Note(LandmarkEvent.Mine,f,c.victim,to,Atlas.States[f]+" · "+line,c.war,c.id,false);
                net.advice=line;net.lastDecision=tick;
                p.Remember(line);
            }
            else
            {
                var station=new Listener {owner=f,sector=to,from=from,placed=tick,expires=tick+Day*(9+Roll(10)),
                    id=++ledger.relaysPlaced,craft=v.id,pos=where,seen=1<<f};
                relays.Add(station);net.deployments++;
                ResetVisibility();
                string line="Наблюдение · "+Atlas.Names[from]+" → "+Atlas.Names[to];
                if(net.deployments==1)Note(LandmarkEvent.Recon,f,rulers[to],to,Atlas.States[f]+" · "+line,0,station.id,false);
                net.advice=line;net.lastDecision=tick;
                p.Remember(line);
            }
            ClearWatch(v);PayCaptain(v,14);Finish(v);
        }
    }
}
