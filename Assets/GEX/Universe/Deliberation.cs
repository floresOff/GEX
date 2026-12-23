using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // Legal orders and feasibility are checked first. Predictions are bounded
    // inputs to each actor's choices. The pilot has no autonomous decision loop.
    public sealed partial class World
    {
        [NonSerialized] int[] query;
        [NonSerialized] int[] routeKeys,routeRates;
        [NonSerialized] int queryTick,queryId;
        // Observation-only mode exists for paired offline experiments.
        [NonSerialized] public bool shadowOnly;
        int[] Query()=>query??=new int[TradeForecast.Inputs];

        int ProbeModel(int actor,Forecast model,int[] x)
        {
            var n=Adviser(actor,model);
            n.consultations++;
            return Rate(actor,model,x,500,out _);
        }

        // All cache entries belong to this vessel at this tick only. The key
        // covers every varying input including volume, extraction grade and mode.
        int VoyageChance(Vessel v,int via,int dest,Activity task,int g=-1,int qty=0,int grade=0)
        {
            if(shadowOnly)return 700;
            if(routeKeys==null){routeKeys=new int[128];routeRates=new int[128];queryTick=-1;}
            if(queryTick!=tick || queryId!=v.id)
            {
                queryTick=tick;queryId=v.id;Array.Clear(routeKeys,0,routeKeys.Length);
            }
            int volume=g<0?0:Feature(qty*Size[g],v.Plan.space);
            int key=1+(((int)task*6+grade)*129+volume)*Atlas.Count*Atlas.Count+via*Atlas.Count+dest;
            int bin=(key*887+via*101+dest)&127;
            if(routeKeys[bin]==key)return routeRates[bin];
            VoyageInputs(Query(),v,via,dest,g,qty,task,grade);
            routeKeys[bin]=key;
            return routeRates[bin]=ProbeModel(v.owner,Forecast.Voyage,query);
        }

        float ReliabilityWeight(Vessel ship,Person p,int probability)
        {
            if(shadowOnly)return 1f;
            int exposure=35-12*p.courage/100;
            if(ship.group!=0)
            {
                var policy=Orders(ship)?.policy;
                if(policy==Conduct.Prudent)exposure+=12;
                if(policy==Conduct.Rapid)exposure-=8;
            }
            return 1f-exposure*(1000-probability)*.00001f;
        }
        void ChangedTrip(Vessel v,int before,int after)
        {
            if(before<0 || before==after || shadowOnly)return;
            var n=Adviser(v.owner,Forecast.Voyage);
            n.changes++;
            if(tick-n.lastDecision<30)return;
            n.lastDecision=tick;
            n.advice=v.CallSign+" · "+sites[before].name+" → "+sites[after].name;
        }

        int ProvisionRisk(Station s,int g,int actor)
        {
            var e=s.forecast;
            if(shadowOnly || s.owner!=actor || !e.Active || e.actor!=actor || s.Project)return 0;
            if(s.kind==Site.City)
            {
                if(!Vital(g))return 0;
                Adviser(actor,Forecast.Career).consultations++;
                return (1000-e.predicted)/13;
            }
            if(e.route!=g || s.kind==Site.Port || s.kind==Site.Depot)return 0;
            Adviser(actor,Forecast.Factory).consultations++;
            return e.predicted/9;
        }

        int CityPromise(Station s,Person p)
        {
            if(shadowOnly || !s.forecast.Active || s.forecast.actor!=s.owner)return 0;
            Adviser(s.owner,Forecast.Career).consultations++;
            return (s.forecast.predicted-650)*(12+p.empathy/12)/1000;
        }

        int MotionProspect(int a,int b,int sector,Claim claim)
        {
            if(shadowOnly)return 450;
            CouncilInputs(Query(),a,b,sector,claim,null);
            return ProbeModel(a,Forecast.Policy,query);
        }

        int Momentum(War war,int side)
        {
            if(shadowOnly)return 450;
            var e=side==war.attacker?war.outlookA:war.outlookB;
            if(!e.Active)return 450;
            Adviser(side,Forecast.Policy).consultations++;
            return e.predicted;
        }

        void ConsiderTruce(War w)
        {
            if(shadowOnly || tick-w.start<Day*8 || tick<w.consultAt)return;
            w.consultAt=tick+Day*2;
            int a=w.attacker,b=w.defender;
            int A=Momentum(w,a),B=Momentum(w,b);
            int Pressure(int f,int chance,int balance)
            {
                var n=nations[f];
                return n.caution/3+n.commerce/5+n.fatigue/2+(n.insolvency?28:0)+
                    Math.Max(0,83-n.service)+(450-chance)/11-n.resolve/4-Math.Max(0,balance)/28;
            }
            if(Math.Abs(w.balance)>=680 || Pressure(a,A,w.balance)<45 || Pressure(b,B,-w.balance)<45)return;
            var pair=Pair(a,b);
            if(pair.incidents>12)return;
            Adviser(a,Forecast.Policy).changes++;Adviser(b,Forecast.Policy).changes++;
            EndWar(w,Settlement.Negotiated,"Советы приняли взаимное перемирие. Прогноз продвижения на двое суток · "+
                A/10+"% и "+B/10+"%.");
        }

        Vessel FireControl(Vessel ship,List<Vessel> enemies,int count,int focus,int initial)
        {
            var pilot=people[ship.captain];
            var suggested=enemies[initial];
            if(shadowOnly && suggested.health>0)return suggested;
            int value=int.MinValue;
            Vessel best=null;
            foreach(var target in enemies)
            {
                if(target.health<=0)continue;
                int chance=500;
                if(!shadowOnly)
                {
                    FireInputs(Query(),ship,target,count,enemies.Count);
                    chance=ProbeModel(ship.owner,Forecast.Battle,query);
                }
                int threat=target.fittings[Gun]+target.fittings[Turret]*2+target.fittings[Launcher]*2;
                int rank=chance*(80+pilot.skill)/100+(100-target.health)*2+threat*13+
                    (target==suggested?58:0)+(target==enemies[focus]?pilot.empathy:0);
                if(rank<=value)continue;
                value=rank;best=target;
            }
            if(best!=null && best!=suggested && suggested.health>0)
            {
                var n=Adviser(ship.owner,Forecast.Battle);
                n.changes++;
                if(tick-n.lastDecision>=30)
                {
                    n.advice=ship.CallSign+" · сосредоточить огонь по "+best.CallSign;
                    n.lastDecision=tick;
                }
            }
            return best;
        }

        void VerifyAdvisers()
        {
            Require(advisers!=null && advisers.Length==(BrainCount-1)*(Player+1),"advisor count");
            for(int i=0;i<BrainCount;i++)for(int f=0;f<=Player;f++)
            {
                var n=Adviser(f,(Forecast)i);
                Require(n.id==f && n.samples>=0 && n.positive>=0 && n.positive<=n.samples && n.learned==n.samples &&
                    n.correct<=n.alerts && n.correct<=n.positive && n.alerts<=n.samples && n.squareError>=0 && n.fixedError>=0 &&
                    n.weights.Length==TradeForecast.Hidden+1 && n.residual.Length==n.weights.Length &&
                    (i>0 || n.avoid.Length==Atlas.Count),"adviser ledger");
                for(int j=0;j<n.weights.Length;j++)
                    Require(Math.Abs(n.weights[j])<=1536 && Math.Abs(n.residual[j])<64000,"trained readout");
            }
        }
    }
}
