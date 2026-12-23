using System;
using System.Linq;
using System.Text.Json;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        internal static void OrdersTests()
        {
            void Check(bool test,string label){if(!test)throw new Exception("Fleet orders: "+label);}
            var w=Found(981);
            Vessel Recruit(Hull hull)
            {
                var v=w.AddShip(1,hull,Player,-1);v.task=Activity.Standby;v.hold=true;
                Check(w.Hire(w.Candidate(1,Profession.Captain),v.id),"recruit "+v.id);
                return v;
            }
            var a=Recruit(Hull.Courier);var b=Recruit(Hull.Freighter);var guard=Recruit(Hull.Fighter);
            var team=w.CreateFleet("Дальняя линия");
            Check(team>0 && w.CreateFleet("дальняя линия")==0 && !w.Join(w.personalShip,team),"fleet identity");
            var f=w.Group(team);
            Check(w.Join(a.id,team) && w.Join(b.id,team) && w.Promote(team,b.id) && w.Commander(f).id==b.captain,"leadership");
            var first=new Directive {mode=Mandate.Autonomous,trips=3};
            Check(w.Command(team,first) && w.Command(team,new Directive{mode=Mandate.Survey,trips=1},true),"finite queue");
            first.trips=55;
            Check(f.Current.trips==3 && !w.Command(team,new Directive{mode=Mandate.Shuttle,origin=0,target=0}),"validated order snapshot");
            int serial=0;
            while(f.Current!=null && serial++<1000)
            {
                w.Step();
                if(serial%15==0)w.Validate();
                if(f.Current!=null)Check(w.InProgress(f)+f.Current.completed<=f.Current.trips,"no overbooking");
            }
            Check(f.completed==2 && f.sorties==4 && f.delivered>0 && f.surveyed==1 && f.paused,
                $"three trade runs and one survey {f.completed}/{f.sorties}/{f.surveyed}");
            Check(w.Join(guard.id,team) && w.Command(team,new Directive{mode=Mandate.Patrol,sector=1,trips=2}),"patrol request");
            for(int i=0;i<800 && f.Current!=null;i++)w.Step();
            Check(f.patrols==2 && f.sorties==6 && f.completed==3,"patrol quota");
            Check(w.Command(team,new Directive{mode=Mandate.Autonomous,policy=Conduct.Guarded}),"guarded charter");
            Check(!w.Command(team,new Directive{mode=Mandate.Transit},true),"cannot queue behind perpetual work");
            for(int i=0;i<300 && a.goods<0;i++)w.Step();
            Check(a.goods>=0,"a paid consignment");
            int qty=a.quantity,goal=a.goal,good=a.goods,old=a.trips;
            Check(w.Standby(team,true,1) && a.quantity==qty && goal==a.goal && good==a.goods,"recall never steals freight");
            for(int i=0;i<900 && new[]{a,b,guard}.Any(v=>v.rendezvous>0);i++)w.Step();
            Check(a.dock==1 && b.dock==1 && guard.dock==1 && a.trips>old,"rally in one dock");
            Check(w.Post(b.captain,Profession.Recruit) && w.Commander(f)!=null && f.lead!=b.id+1,"replacement leader");
            Check(w.Promote(team,-1) && w.Join(a.id,0) && w.Members(team)==2,"release ship");
            Check(w.Disband(team) && w.Group(team)==null && guard.group==0 && guard.hold,"dissolve");
            w.Validate();
            Console.WriteLine($"FLEET finite queue, capacity, survey, patrols, recall, acting commander and disband. {serial}s, {f.sorties} runs, {f.delivered} units");

            // A controlled departure with a real seller, a real buyer and an available fighter.
            w=Found(971);
            a=Recruit(Hull.Courier);guard=Recruit(Hull.Fighter);
            team=w.CreateFleet("Север");w.Join(a.id,team);w.Join(guard.id,team);
            var solar=w.sites.First(s=>s.kind==Site.Solar && s.sector==1);
            var town=w.sites.First(s=>s.kind==Site.City && s.sector==0);
            solar.stock[Cell]+=town.stock[Cell];town.stock[Cell]=0;
            var route=new Directive{mode=Mandate.Shuttle,origin=solar.id,target=town.id,good=Cell,policy=Conduct.Guarded,trips=1};
            Check(w.Command(team,route),"supply line");
            w.BeginTraffic();
            Check(w.FindWork(a,w.people[a.captain]) && a.goal==town.id && a.pickup==solar.id && a.goods==Cell,"directed pickup");
            w.Validate();
            var fork=JsonSerializer.Deserialize<World>(JsonSerializer.Serialize(w,HistoryStudy.Fields),HistoryStudy.Fields);
            fork.Validate();
            for(int i=0;i<320 && w.Group(team).Current!=null;i++){w.Step();fork.Step();if(i%10==0)w.Validate();}
            w.Validate();fork.Validate();
            f=w.Group(team);
            Check(f.completed==1 && f.delivered>0 && f.escorts==1,"physical escort for scheduled delivery "+f.escorts);
            Check(JsonSerializer.Serialize(w,HistoryStudy.Fields)==JsonSerializer.Serialize(fork,HistoryStudy.Fields),"resume command");
            Check(w.Command(team,new Directive{cashFloor=1000000}) && !w.FindWork(a,w.people[a.captain]),
                "do not spend operating floor");
            Check(w.Command(team,new Directive{minMargin=1000000}) && !w.FindWork(a,w.people[a.captain]),"respect margin");
            w.Validate();
            Console.WriteLine($"DIRECT LINE {f.delivered} cells, {f.escorts} convoy. Cash floor, minimum margin, exact recovery OK");
        }
    }
}
