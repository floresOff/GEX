using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        // Procurement and retirement use the same local demand and pending builds.
        void FleetNeeds(int f,int[] supply,int[] wanted)
        {
            var state=nations[f];
            int facilities=0, works=0, refineries=0, passengers=0,unfilled=0;
            foreach(var v in ActiveShips)if(v.owner==f)supply[(int)v.Plan.duty]++;
            foreach(var site in sites)
            {
                if(site.orderOwner==f)supply[(int)Plans.For(site.order).duty]++;
                if(site.owner!=f)continue;
                if(site.Project)works++;
                if(site.kind==Site.Refinery)refineries++;
                if(site.shortage>=0 || !shadowOnly && site.forecast.Active && site.kind!=Site.City &&
                    site.forecast.predicted>=720)unfilled++;
                facilities++;
            }
            foreach(var p in people)
                if(p.faction==f && p.preferred>=0 && p.ship<0 && p.reservation==0)passengers++;
            int n=state.sectors;
            wanted[(int)Duty.Trade]=Math.Max(12,facilities*9/10+Math.Min(6,unfilled/2));
            wanted[(int)Duty.Ore]=Math.Max(5,2*n+1+(state.pressure[Ore]+state.pressure[Ice]+state.pressure[Crystal])/60);
            wanted[(int)Duty.Gas]=Math.Max(3,n+state.pressure[Gas]/32);
            wanted[(int)Duty.Oil]=Math.Max(2,refineries+1+state.pressure[Oil]/42);
            wanted[(int)Duty.Build]=1+n/3+Math.Min(works,2);
            wanted[(int)Duty.Transport]=Math.Max(3,n+Math.Min(3,passengers/5));
            wanted[(int)Duty.Escort]=Math.Max(5,n*2+2+state.security/21+(state.campaign>0?5:0));
        }

        bool FleetRequest(Station yard,out Hull design,int customer=-1)
        {
            design=Hull.Courier;
            int f=customer>=0?customer:yard.owner;
            var state=nations[f];
            int[] supply=new int[7], wanted=new int[7];
            FleetNeeds(f,supply,wanted);
            int best=0;
            for(int i=0;i<Plans.Ships.Length;i++)
            {
                var ship=Plans.Ships[i];
                int role=(int)ship.duty;
                int gap=wanted[role]-supply[role];
                if(gap<=0)continue;
                int score=gap*120/wanted[role]+Math.Min(30,gap*2)+Roll(26);
                int stall=!shadowOnly && yard.forecast.Active && yard.owner==f?yard.forecast.predicted:0;
                if(Missing(yard,ship.parts)<0)score+=16+stall/38;
                else score-=stall/45;
                if(ship.duty==Duty.Escort && state.campaign>0)score+=40;
                if(ship.size=="XL" || ship.size=="L")score-=state.insolvency?120:9;
                if(ship.duty==Duty.Trade && ship.size=="S" && sunlight[yard.sector]>130)score+=6;
                if(score>best){design=(Hull)i;best=score;}
            }
            return best>0;
        }

        // Approximate cash yield using nearby uncovered demand, existing uncommitted output,
        // market input costs and the local star. The actual build still requires deliveries.
        int YieldEstimate(int owner,int sector,Site kind,Recipe line,out int margin,out int deficit)
        {
            margin=deficit=0;
            int g=line.product;
            int shortfall=0,volume=0,earnings=0,surplus=0;
            foreach(var s in sites)
            {
                int jumps=Atlas.Distance(s.sector,sector);
                if(jumps>2 || s.paused || !Allowed(owner,s.owner,g))continue;
                if(s.owner==Player && (s.access&(Produces(s,g)?2:1))==0)continue;
                if(s.kind==kind && s.sector==sector && s.Project)return 0;
                if(s.target[g]<=0)continue;
                if(Produces(s,g) && !s.Project)
                {
                    int available=Supply(s,g);
                    surplus+=available/(1+jumps);
                    if(jumps==0 && available>=line.batch*2)return 0;
                }
                else
                {
                    if(s.kind==Site.Port || s.Project)continue;
                    int demand=Demand(s,g)/(1+jumps);
                    if(demand<=0)continue;
                    if(s.owner!=owner && Available(s.owner)<Bid(s,g,owner)*Math.Min(line.batch,demand))continue;
                    int price=s.owner==owner?Math.Max(ticker[g],Price[g]):Bid(s,g,owner);
                    earnings+=demand*price;volume+=demand;
                    if(s.shortage==g)shortfall+=1;
                    else if(ProvisionRisk(s,g,owner)>=55)shortfall++;
                }
            }
            deficit=volume-surplus;
            if(deficit<line.batch && shortfall==0 || volume<=0 || deficit<=0)return 0;
            int cost=0;
            foreach(var input in line.inputs)
            {
                cost+=ticker[input.good]*input.count;
                if(!Raw(input.good))continue;
                int distance=99;
                foreach(var seam in fields)
                {
                    if(seam.good!=input.good || !seam.Known(owner) || seam.Free<input.count || !CanMine(owner,seam.sector,input.good))continue;
                    distance=Math.Min(distance,Atlas.Distance(seam.sector,sector));
                }
                if(distance>5)return 0;
                cost+=distance*input.count*2;
            }
            margin=line.batch*earnings/volume-cost;
            if(margin<=0)return 0;
            int cycles=Day*(kind==Site.Solar?sunlight[sector]:100)/(100*line.seconds);
            cycles=Math.Min(cycles,Math.Max(1,deficit*3/line.batch));
            long projected=cycles*margin;
            int siteCost=Plans.For(kind).fee+BuildReserve(kind)/2;
            // Do not fill every orbit with plants that could never recover their investment.
            if(projected*22<siteCost)return 0;
            return (int)Math.Min(500,projected*1000/siteCost)+shortfall*50+Math.Min(100,deficit*12/line.batch);
        }

        void Investment()
        {
            int best=0,sector=-1,plot=-1,owner=-1,margin=0,need=0,product=-1;
            Site choice=Site.Solar;
            for(int s=0;s<Atlas.Count;s++)
            {
                int f=rulers[s];
                var state=nations[f];
                if(state.nextInvestment>tick || state.insolvency || Front(s)!=null || state.strengthByRole[(int)Duty.Build]==0)continue;
                int index=5;
                while(index>=0 && !Vacant(s,index))index--;
                if(index<0)continue;
                for(int i=0;i<Plans.Sites.Length;i++)
                {
                    var plan=Plans.Sites[i];
                    if(plan.lines.Length==0 || Available(f)<(plan.fee+BuildReserve((Site)i))*2)continue;
                    foreach(var line in plan.lines)
                    {
                        int score=YieldEstimate(f,s,(Site)i,line,out int profit,out int gap);
                        if(score==0)continue;
                        if(state.relief>tick && state.seek==line.product+1)score+=state.fallback==0?550:180;
                        score+=state.pressure[line.product]*2-danger[s]/2+Roll(32);
                        if(state.campaign>0 && (line.product==Missile || line.product==Fuel || line.product==Metal))score+=120;
                        if(score<=best)continue;
                        best=score;sector=s;plot=index;owner=f;choice=(Site)i;product=line.product;need=gap;margin=profit;
                    }
                }
            }
            if(owner<0)return;
            string keep=message;
            if(Build(sector,plot,choice,owner))
            {
                var cabinet=nations[owner];
                cabinet.nextInvestment=tick+Day*(5+Roll(6));
                cabinet.investment++;cabinet.agendaSector=sector;
                Note(LandmarkEvent.Industry,owner,-1,sector,Atlas.States[owner]+" · "+Plans.For(choice).name+" в секторе "+
                    Atlas.Names[sector]+". Спрос на «"+Name[product]+"» · "+need+" ед., ожидаемая маржа цикла "+margin+" кр.",0,need,false);
            }
            message=keep;
        }
    }
}
