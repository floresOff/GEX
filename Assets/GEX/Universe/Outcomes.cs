using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public enum Forecast { Traffic, Voyage, Factory, Battle, Policy, Career }

    [Serializable]
    public sealed class Estimate
    {
        public int[] x=Array.Empty<int>();
        public int predicted,raw,reference,baseline,actor,start,until,mark,route,outcome;
        public bool Active=>until>0;
    }

    public sealed partial class World
    {
        public Network[] advisers=OpenAdvisers();
        public static readonly string[] Subjects={"Грузы","Рейсы","Снабжение","Огонь","Кампания","Города"};
        [NonSerialized]public Action<Forecast,Estimate,bool> labelled;
        [NonSerialized] Estimate shot;
        const int BrainCount=6;

        static Network[] OpenAdvisers()
        {
            var a=new Network[(BrainCount-1)*(Player+1)];
            for(int i=0;i<a.Length;i++)a[i]=new Network{id=i%(Player+1)};
            return a;
        }
        public Network Adviser(int f,Forecast model)=>model==Forecast.Traffic?networks[f]:
            advisers[((int)model-1)*(Player+1)+f];
        static short[] Model(Forecast model)=>model switch
        {
            Forecast.Traffic=>Weights.Traffic,Forecast.Voyage=>Weights.Voyage,
            Forecast.Factory=>Weights.Factory,Forecast.Career=>Weights.Career,
            Forecast.Battle=>Weights.Battle,Forecast.Policy=>Weights.Policy,
            _=>throw new ArgumentOutOfRangeException(nameof(model))
        };

        // Fill inputs before calling this method. Rate and TestAdvice never train
        // the model. Only an observed outcome can change a faction's readout.
        int Rate(int f,Forecast model,int[] x,int reference,out int raw)
        {
            var w=Model(model);
            if(w==null){raw=reference;return reference;}
            return TradeForecast.Score(x,w,Adviser(f,model),out raw);
        }
        static int[] Inputs(Estimate e)
        {
            if(e.x==null || e.x.Length!=TradeForecast.Inputs)e.x=new int[TradeForecast.Inputs];
            return e.x;
        }
        void Predict(Estimate e,Forecast model,int actor,int reference,int baseline,int duration,int mark=0)
        {
            e.actor=actor;e.start=tick;e.until=tick+duration;e.mark=mark;
            e.reference=Clamp(reference,1,999);e.baseline=Clamp(baseline,1,999);
            e.predicted=Rate(actor,model,e.x,e.reference,out e.raw);
        }
        void Record(Estimate e,Forecast model,bool result)
        {
            if(!e.Active)return;
            var n=Adviser(e.actor,model);
            int y=result?1000:0;
            e.outcome=result?1:-1;
            n.samples++;if(result)n.positive++;
            if(e.predicted>=500){n.alerts++;if(result)n.correct++;}
            n.squareError+=(y-e.predicted)*(y-e.predicted);
            n.fixedError+=(y-e.raw)*(y-e.raw);
            n.statisticalError+=(y-e.reference)*(y-e.reference);
            n.recentError+=(y-e.baseline)*(y-e.baseline);
            n.recent=e.predicted;
            labelled?.Invoke(model,e,result);
            var weights=Model(model);
            if(weights!=null)TradeForecast.Train(e.x,weights,n,y-e.predicted,model==Forecast.Policy?13:1);
            e.until=0;
        }

        // ETA and risk use the same inputs for the selected trip and the discarded
        // alternatives. There is no post-arrival information in the feature vector.
        int VoyageInputs(int[] x,Vessel v,int via,int dest,int g,int qty,Activity task,int grade=0)
        {
            int from=v.sector;
            var p=people[v.captain];
            int a=Atlas.Distance(from,via),b=Atlas.Distance(via,dest);
            var plan=v.Plan;
            int nav=Proficiency(p,Discipline.Navigation);
            int risk=Threat(v,via)+Threat(v,dest);
            int local=0,express=0;
            if(Atlas.OnRing(from) && Atlas.OnRing(via))express++;
            if(Atlas.OnRing(via) && Atlas.OnRing(dest))express++;
            if(a==0)local++;if(b==0)local++;
            int hops=a+b;
            x[0]=Feature(a,6);x[1]=Feature(b,6);x[2]=Feature(hops,7);
            x[3]=Feature(plan.speed,370);x[4]=Feature(nav,100);x[5]=Feature(risk,230);
            x[6]=Feature(v.health,100);x[7]=Feature(p.fatigue,100);x[8]=Feature(p.courage,100);
            x[9]=Feature(v.Fill,100);x[10]=Feature(v.Radius,40);x[11]=express*64;x[12]=64*local;
            x[13]=g<0?0:Feature(qty*Size[g],plan.space);
            x[14]=Feature(grade,5);x[15]=Feature(v.fittings[Shield],6);
            x[16]=task==Activity.Scout?128:0;
            x[17]=task==Activity.ToField?128:0;
            x[18]=task==Activity.ToPickup?128:0;
            x[19]=task==Activity.ToBuild?128:0;
            x[20]=task==Activity.Embark?128:0;
            x[21]=task==Activity.Patrol?128:0;
            x[22]=Feature((int)v.pos.Length,3000);
            x[23]=Feature(v.WearPercent,150);
            return 25+17*hops+(task==Activity.ToBuild?90:0)+(task==Activity.ToField?7:0);
        }

        void ObserveTrip(Vessel v)
        {
            if(v.task!=Activity.ToField && v.task!=Activity.ToPickup && v.task!=Activity.ToBuild &&
                v.task!=Activity.Embark && v.task!=Activity.Patrol && v.task!=Activity.Scout)return;
            var e=v.forecast;
            int end=v.task==Activity.Scout?bands[v.prospect].sector:sites[v.goal].sector;
            int via=v.task==Activity.ToField?fields[v.field].sector:
                v.task==Activity.ToPickup || v.task==Activity.Embark?sites[v.pickup].sector:v.sector;
            var x=Inputs(e);
            int deadline=VoyageInputs(x,v,via,end,v.goods,v.quantity,v.task,v.task==Activity.ToField?fields[v.field].grade:0);
            e.route=(int)v.task;
            Predict(e,Forecast.Voyage,v.owner,590+x[3]*2-x[5]-x[7],650,deadline,v.damageTaken);
        }
        void CloseTrip(Vessel v,bool survived)
        {
            var e=v.forecast;
            if(e.Active)Record(e,Forecast.Voyage,survived && tick<=e.until && v.damageTaken==e.mark);
        }

        static int Stock(Station s,int g)=>s.target[g]>0?Feature(s.Free(g),s.target[g]):64;
        void ObservePlant(Station s)
        {
            var e=s.forecast;
            if(e.Active)Record(e,Forecast.Factory,s.lastBlocked>e.start);
            if(s.Project || s.paused || s.kind==Site.City || s.kind==Site.Port || s.kind==Site.Depot)return;
            int lowest=128,second=128,inbound=0,outputs=0,free=0,need=0,uses=0;
            for(int g=0;g<Count;g++)
            {
                if(s.target[g]<=0)continue;
                if(Produces(s,g))
                {
                    outputs++;free+=Stock(s,g);continue;
                }
                int level=Stock(s,g);
                if(level<lowest){second=lowest;lowest=level;need=g;}
                else if(level<second)second=level;
                uses++;inbound+=Feature(s.incoming[g],s.target[g]);
            }
            var x=Inputs(e);
            x[0]=lowest;x[1]=second;x[2]=Feature(s.incoming[need],s.target[need]);
            x[3]=Feature(uses,15);x[4]=inbound/Math.Max(1,uses);x[5]=free/Math.Max(1,outputs);
            x[6]=s.shortage>=0?128:0;x[7]=s.Ordered?128:0;x[8]=s.kind==Site.Yard?128:0;
            x[9]=Feature(WorkRate(s),180);x[10]=Feature(s.workers,3);
            x[11]=Feature(s.manager<0?0:people[s.manager].skill,100);
            x[12]=Feature(danger[s.sector],100);x[13]=Feature(protection[s.sector],60);
            x[14]=AtRisk(s.owner,s.sector)?128:0;x[15]=Front(s.sector)!=null?128:0;
            x[16]=Stock(s,Cell);x[17]=Feature(ticker[need],Price[need]*2);x[18]=Raw(need)?128:0;
            x[19]=Feature(s.integrity,100);x[20]=s.owner==Player?0:Feature(nations[s.owner].thrift,80);
            x[21]=Feature(Atlas.Links[s.sector].Length,6);x[22]=Atlas.OnRing(s.sector)?128:0;
            x[23]=Feature((int)Math.Min(int.MaxValue/256,Available(s.owner)),2000000);
            e.route=need;
            Predict(e,Forecast.Factory,s.owner,s.shortage>=0?750:Math.Max(25,440-5*lowest),140,120);
        }
        void ObserveCity(Station s)
        {
            var e=s.forecast;
            if(e.Active)Record(e,Forecast.Career,s.condition>=84);
            if(s.Project || s.paused)return;
            var x=Inputs(e);
            x[0]=Feature(s.condition,100);x[1]=Feature(s.homeCount,100);x[2]=Feature(s.residents,85);
            x[3]=Stock(s,Water);x[4]=Stock(s,Food);x[5]=Stock(s,Medicine);x[6]=Stock(s,Cell);
            x[7]=Feature(s.incoming[Food],30);x[8]=Feature(s.incoming[Water],30);x[9]=Feature(s.incoming[Cell],48);
            x[10]=s.shortage>=0?128:0;x[11]=Front(s.sector)!=null?128:0;
            x[12]=Feature(danger[s.sector],100);x[13]=Feature(protection[s.sector],60);
            x[14]=AtRisk(s.owner,s.sector)?128:0;x[15]=Feature(sunlight[s.sector],220);
            x[16]=IsCapital(s.sector)?128:0;x[17]=Feature(Atlas.Links[s.sector].Length,6);
            x[18]=Atlas.OnRing(s.sector)?128:0;x[19]=storm==s.sector?128:0;x[20]=surge==s.sector?128:0;
            x[21]=Feature(s.workers,3);x[22]=Feature(LocalStations(s.sector).Count,18);
            x[23]=Feature((int)Math.Min(int.MaxValue/256,Available(s.owner)),2000000);
            Predict(e,Forecast.Career,s.owner,s.condition>=84?680:350,510,Day);
        }

        void WatchPlants()
        {
            foreach(var s in sites)
            {
                if(s.kind==Site.City){if(tick%Day==s.id%Day)ObserveCity(s);}
                else if(tick%120==s.id%120)ObservePlant(s);
            }
        }

        void FireInputs(int[] x,Vessel v,Vessel other,int support,int threats)
        {
            int[] a=v.fittings,b=other.fittings;
            var p=people[v.captain];
            x[0]=Feature(a[Gun],4);x[1]=Feature(a[Turret],6);x[2]=Feature(a[Launcher],2);
            x[3]=a[Launcher]>0 && a[Missile]>0?128:0;
            x[4]=Feature(a[Shield],6);x[5]=Feature(b[Shield],6);x[6]=Feature(other.health,100);
            x[7]=Feature(v.health,100);x[8]=Feature(other.Radius,40);x[9]=Feature(v.Radius,40);
            x[10]=Feature(p.skill,100);x[11]=Feature(p.courage,100);x[12]=Feature(p.fatigue,100);
            x[13]=Feature(b[Gun],4);x[14]=Feature(b[Turret],6);x[15]=Feature(b[Missile],16);
            x[16]=Feature(a[Missile],16);x[17]=Feature(v.Fill,100);x[18]=Feature(support,7);
            x[19]=Feature(threats,7);x[20]=Feature(danger[v.sector],100);x[21]=v.raid==0?0:128;
            x[22]=Feature(protection[v.sector],60);x[23]=Feature(other.Fill,100);
        }

        void ObserveShot(Vessel attacker,Vessel target,int allies,int opponents)
        {
            shot??=new Estimate();
            FireInputs(Inputs(shot),attacker,target,allies,opponents);
            Predict(shot,Forecast.Battle,attacker.owner,390+people[attacker.captain].skill*3,500,1);
        }

        void CouncilInputs(int[] x,int actor,int rival,int sector,Claim claim,War w)
        {
            var s=nations[actor];var t=nations[rival];
            // Opposing force and sovereign territory are public aggregate estimates,
            // never a list of ship positions or private cargo orders.
            int balance=w==null?0:w.attacker==actor?w.balance:-w.balance;
            int allies=w==null?0:w.attacker==actor?w.strengthA:w.strengthB;
            int enemy=w==null?0:w.attacker==actor?w.strengthB:w.strengthA;
            x[0]=Feature(s.readiness,380);x[1]=Feature(t.readiness/25,15);
            x[2]=Feature(s.strengthByRole[(int)Duty.Escort],24);x[3]=Feature(t.sectors,8);
            x[4]=Feature(s.fatigue,110);x[5]=Feature(s.service,100);
            x[6]=Feature((int)Math.Min(5000000,Available(actor)),5000000);
            x[7]=Feature(s.concern,100);x[8]=Feature(s.security,80);x[9]=Feature(s.resolve,100);
            x[10]=Feature(s.caution,100);x[11]=Feature(s.commerce,100);x[12]=Feature(s.expansion,100);
            x[13]=Feature(Atlas.Distance(Atlas.Capitals[actor],sector),7);
            x[14]=Feature(Atlas.Distance(Atlas.Capitals[rival],sector),7);
            x[15]=w==null || w.attacker==actor?128:0;
            x[16]=Feature(balance+1000,2000);x[17]=Feature(allies,100);x[18]=Feature(enemy,100);
            x[19]=Feature(w==null?0:tick-w.start,38*Day);
            x[20]=Feature(s.sectors,8);x[21]=Feature((int)claim,4);
            x[22]=Feature(protection[sector],60);x[23]=Feature(danger[sector],100);
        }
        void WarOutlook(War w,bool final)
        {
            void Study(Estimate e,int side)
            {
                if(!final && e.Active && tick<e.until)return;
                int balance=w.attacker==side?w.balance:-w.balance;
                if(e.Active)
                {
                    bool control=final && (w.result==Settlement.Success || w.result==Settlement.Repelled)?
                        (w.result==Settlement.Success)==(side==w.attacker):balance-e.mark>=20;
                    Record(e,Forecast.Policy,control);
                }
                if(final)return;
                CouncilInputs(Inputs(e),side,w.Other(side),w.sector,w.claim,w);
                var state=nations[side];
                Predict(e,Forecast.Policy,side,460+(state.readiness-nations[w.Other(side)].readiness)/2-state.fatigue,
                    450,Day*2,balance);
            }
            Study(w.outlookA,w.attacker);Study(w.outlookB,w.defender);
        }
    }
}
