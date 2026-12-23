using System;
using System.Linq;
using System.Text.Json;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        internal static void DistrictTests()
        {
            var w=Found(7);
            void Check(bool test,string label)
            {if(!test)throw new Exception($"Delegation t={w.tick} · {label} · {w.message}");}
            var ship=w.AddShip(0,Hull.Freighter,Player,-1);ship.task=Activity.Standby;ship.hold=true;
            int local(Profession role)=>w.Candidate(0,role);
            long money=w.TotalMoney();
            int id=w.CreateFleet("Звезда");
            Check(w.Hire(local(Profession.Captain),ship.id) && w.Join(ship.id,id),"staffed group");
            Check(w.Build(0,0,Site.Solar),"land lease");
            var solar=w.sites.Last();
            Check(!w.Grant(solar.id,100,true) && !w.Extend(solar.id,Site.Water),"incomplete seat");
            int manager=local(Profession.Director);
            Check(w.Hire(manager,-1,solar.id),"director appointed");
            void StepWhile(Func<bool> waiting,int limit)
            {
                for(int i=0;i<limit && waiting();i++)
                {w.Step();if(i%50==0)w.Validate();}
                w.Validate();
            }
            StepWhile(()=>solar.manager<0,1800);
            Check(solar.manager==manager && solar.access==0 && !w.CanPurchase(solar,w.ships.First(v=>v.owner!=Player)),"private by default");
            Check(ship.hold && ship.trips==0 && w.Group(id).Current==null && w.ledger.ministerOrders==0,"no implicit command");
            Check(!w.Extend(solar.id,Site.City) && !w.Extend(0,Site.Farm),"invalid annex");
            Check(w.Extend(solar.id,Site.Water),"water module");
            var water=w.sites.Last();
            Check(w.Root(water)==solar && w.ModuleCount(solar)==1 && water.Project && water.governor==0,"physical annex");
            StepWhile(()=>water.Project,1600);
            Check(!water.Project && w.Permit(water.id,1,440),"trade permit");
            int deadline=(w.tick/Day+1)*Day-1;
            StepWhile(()=>w.tick<deadline,Day);
            Check(water.booked<=440 && w.ledger.internalCargo>0,"daily spending and transfer link");
            long funds=w.Cash;
            Check(w.Grant(solar.id,15000,false),"mandate");
            var office=w.Office(1);
            Check(w.Cash==funds-15000 && w.Domains(1)==2 && office.director==manager && !office.develop &&
                !w.Permit(water.id,0,0) && !w.Extend(solar.id,Site.Engines),"mandate scope");
            Check(w.Command(id,new Directive()) && !w.GrantFleet(1,id,true) && w.CancelDirective(id,0),"no unrequested replacement");
            Check(w.GrantFleet(1,id,true) && !w.Command(id,new Directive()) && !w.Assign(ship.id,false) &&
                !w.Join(ship.id,0) && !w.Disband(id),"one authority");
            Check(w.AddBudget(1,1200) && !w.AddBudget(1,int.MaxValue),"authorized operation funds");
            w.Advance(180);
            w.Validate();
            Check(office.orders>0 && w.Group(id).governor==1 && office.authorized==16200 && office.spent>0 &&
                office.funds>=0 && office.spent+office.funds==16200 && w.ledger.expansions==1,"signed budget, no building rights");
            var raw=JsonSerializer.Serialize(w,HistoryStudy.Fields);
            var twin=JsonSerializer.Deserialize<World>(raw,HistoryStudy.Fields);
            twin.Validate();
            for(int i=0;i<180;i++){w.Step();twin.Step();}
            Check(JsonSerializer.Serialize(w,HistoryStudy.Fields)==JsonSerializer.Serialize(twin,HistoryStudy.Fields),"save and replay");
            long free=w.Cash;
            Check(w.CancelOffice(1) && !w.CancelOffice(1) && w.Cash==free+office.released &&
                w.Group(id).governor==0 && ship.hold && water.governor==0 && solar.access==0 &&
                w.Domains(1)==0 && w.TotalMoney()==money,"revoke and release");
            w.Validate();
            Check(w.Grant(solar.id,27500,true),"expansion rights");
            var o=w.Office(2);
            Check(!w.Extend(solar.id,Site.Farm,1) && !w.Extend(0,Site.Farm,2),"cross-domain rejected");
            int before=o.funds;
            Check(w.Extend(solar.id,Site.Farm,o.id) && o.funds==before-ModuleQuote(Site.Farm) &&
                w.sites.Last().governor==2 && w.Domains(2)==3,"budgeted expansion");
            w.Validate();
            Check(w.Post(manager,Profession.Recruit) && w.Office(2)==null && w.Domains(2)==0,"director leaves");
            w.Advance(Day);
            w.Validate();
            Check(w.TotalMoney()==money && w.ledger.expansions==2,"cash conservation");
            Console.WriteLine($"DISTRICT wages {w.ledger.wages} links {w.ledger.internalCargo} invoices {office.spent}/{office.authorized} released {office.released} orders {office.orders} extensions {w.ledger.expansions}, exact replay");
        }
    }
}
