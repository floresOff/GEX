using System;
using System.Collections.Generic;
using Gex.Universe;

// Check the same straight and curved paths that the player sees.
// A clearance breach counts a pair of craft in a single one-second interval,
// not a confirmed physical impact or a unique accident.
static class TrafficAudit
{
    static float Extent(Vessel v)=>v.Plan.size switch {"M"=>16,"L"=>27,"XL"=>38,_=>9};
    static float D2(Place p)=>Place.Dot(p,p);
    static float Closest(Place offset, Place motion)
    {
        float t=Math.Clamp(-Place.Dot(offset,motion)/Math.Max(.000001f,D2(motion)),0,1);
        return D2(offset+motion*t);
    }

    static bool Close(Vessel v,Vessel other,Place station,float gap)
    {
        if(v.sweep==0 && (other==null || other.sweep==0))
        {
            var offset=v.last-(other?.last??station);
            var motion=v.pos-v.last-(other==null?default:other.pos-other.last);
            return Closest(offset,motion)<gap*gap;
        }
        var a=v.last-(other?.last??station);
        for(int i=1;i<=12;i++)
        {
            float t=i/12f;
            var b=v.Sample(t)-(other?.Sample(t)??station);
            if(Closest(a,b-a)<gap*gap)return true;
            a=b;
        }
        return false;
    }

    public static void Run(int steps,int seed)
    {
        var world=World.Found(seed);
        var local=new List<Vessel>[Atlas.Count];
        for(int i=0;i<local.Length;i++)local[i]=new List<Vessel>();
        var memory=new Dictionary<int,(Activity task,int start)>();
        int near=0, headOn=0, fixedNear=0, idle=0, moving=0, all=0, empty=0, fares=0;
        int routes=0,loss=0,legs=0,maxLeg=0,stuck=0,anchored=0,closeGate=0;
        long discount=0;
        for(int t=0;t<steps;t++)
        {
            world.Step();
            if(t%100==0)world.Validate();
            foreach(var list in local)list.Clear();
            foreach(var v in world.ActiveShips)
            {
                if(!v.Active || v.id==world.personalShip)continue;
                all++;
                var delta=v.pos-v.last;
                var fly=D2(delta)>=1;
                if(fly)moving++;
                if(v.task==Activity.Idle && v.wait>0 && v.captain>=0 && world.people[v.captain].plan==Intention.Study)idle++;
                if(!memory.TryGetValue(v.id,out var past) || past.task!=v.task)
                {
                    memory[v.id]=(v.task,t);
                    if(v.task==Activity.ToPickup)
                    {
                        routes++;
                        if(v.pay>0 && v.cost>v.pay){loss++;discount+=v.cost-v.pay;}
                    }
                    if(v.task==Activity.Returning && v.hull==Hull.Liner)empty++;
                    if(v.task==Activity.Embark)fares++;
                }
                else if(v.task is Activity.ToPickup or Activity.Deliver or Activity.ToField or Activity.Returning
                    or Activity.Embark or Activity.Ferry or Activity.Patrol or Activity.ToBuild)
                {
                    if(t-past.start==1)legs++;
                    if(t-past.start==240)stuck++;
                    maxLeg=Math.Max(maxLeg,t-past.start);
                }
                if(fly)
                {
                    foreach(var s in world.LocalStations(v.sector))
                    {
                        float clearance=(s.id<Atlas.Count?150:96)+Extent(v);
                        if(D2(v.last-s.pos)<1400*1400 && Close(v,null,s.pos,clearance))fixedNear++;
                    }
                }
                foreach(var other in local[v.sector])
                {
                    float gap=Extent(v)+Extent(other);
                    var diff=other.pos-other.last;
                    var origin=v.last-other.last;
                    float bound=v.sweep!=0 || other.sweep!=0?1800:950;
                    if(D2(origin)>bound*bound)continue;
                    if(!Close(v,other,default,gap))continue;
                    if(!fly && D2(diff)<1){anchored++;continue;}
                    near++;
                    if(Place.Dot(delta.Unit,diff.Unit)<-.75f)headOn++;
                    foreach(int dest in Atlas.Links[v.sector])
                        if(D2(v.pos-Atlas.Gate(v.sector,dest))<340*340){closeGate++;break;}
                }
                local[v.sector].Add(v);
            }
        }
        world.Validate();
        Console.WriteLine($"seed={seed} t={steps} fleetSeconds={all} moving={moving} idleNoWork={idle} arrivals={world.ledger.voyages} launches={world.ledger.launches}");
        var stats=world.ledger;
        Console.WriteLine($"plans={stats.plotted} detours={stats.detours} risks={stats.risks} recalculated={stats.recharted} hostile={stats.hostileRuns} forward={stats.railForward} back={stats.railBack} leave={stats.railFallback}");
        Console.WriteLine($"guards requested={stats.guardRequests} formed={stats.convoys} allied={stats.alliedGuards} hops={stats.escortedHops} highway={stats.convoyRails} saved={stats.defended} completed={stats.guardsReturned} aborted={stats.failedLinks}");
        Console.WriteLine($"sidesteps={world.ledger.sidesteps} yields={world.ledger.yields} gateHolds={world.ledger.gateHolds}");
        Console.WriteLine($"clearance moving={near} headOn={headOn} gate={closeGate} idlePairs={anchored} stations={fixedNear}");
        Console.WriteLine($"legs={legs} over240={stuck} longest={maxLeg} departingEmpty={empty} embark={fares} routes={routes} externalLoss={loss} subsidized={discount}");
    }
}
