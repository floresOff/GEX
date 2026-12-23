using System;
using System.Linq;
using System.Text.Json;

namespace Gex.Universe
{
    // Payroll, queueing a real passenger transfer, arrears and closure in a running world.
    public sealed partial class World
    {
        internal static void CompanyTests()
        {
            void Check(bool test,string label){if(!test)throw new Exception("Company: "+label);}
            var w=Found(70419);
            var person=w.people.First(p=>w.Applicant(p) && w.Location(p)==0);
            long start=w.Cash;
            Check(w.Hire(person.id) && !w.Hire(person.id),"one contract per citizen");
            var employee=w.Staff(person.id);
            Check(start==w.Cash && w.Salary(person)==w.DailyPayroll() && w.SetTraining(person.id,Discipline.Engineering),
                "no signing fee. Reserve pay");
            int initial=w.Salary(person);
            w.Advance(180);
            Check(w.Cash==start && employee.earned==180*initial,"no early wage");
            Check(w.Dismiss(person.id) && person.job==Profession.Local && person.employee==0 &&
                w.Cash==start-(180*initial+Day-1)/Day,"partial day settlement");
            w.Validate();
            w=Found(7);
            Check(w.Build(0,0,Site.Solar),"plant");
            var plant=w.sites.Last();
            var tech=w.people.First(p=>w.Applicant(p) && w.Location(p)==0);
            Check(w.Employ(tech.id,Profession.Technician,plant.id) && !w.Employ(tech.id,Profession.Director,plant.id) &&
                tech.job==Profession.Recruit && w.Staff(tech.id).Pending,"pre-hire for a building");
            for(int i=0;i<2000 && tech.job!=Profession.Technician;i++)w.Step();
            Check(plant.workers==1 && tech.post==plant.id,"first shift");
            Check(w.Post(tech.id,Profession.Director,plant.id) && plant.manager==tech.id && plant.workers==0,"promote");
            Check(w.OrderShip(1,Hull.Courier),"order");
            for(int i=0;i<1200 && w.sites[1].Ordered;i++)w.Step();
            var ship=w.ships.First(v=>v.owner==Player && v.hull==Hull.Courier);
            int fare=w.TransferFare(tech,Profession.Captain,ship.id);
            Check(w.Post(tech.id,Profession.Captain,ship.id) && plant.manager==-1 && ship.captain<0 &&
                w.Staff(tech.id).fare==fare && fare>0,"ticket reserved");
            int same=w.Candidate(1,Profession.Captain);
            Check(same>=0 && !w.Employ(same,Profession.Captain,ship.id),"cannot steal promised ship");
            Check(w.Post(tech.id,Profession.Recruit) && w.Staff(tech.id).fare==0 && tech.preferred<0,"cancel before booking");
            Check(w.Post(tech.id,Profession.Captain,ship.id),"rebook");w.Validate();
            int waited=0;
            while(tech.reservation==0 && tech.ship<0 && waited++<2200)w.Step();
            Check(!w.Dismiss(tech.id) && !w.Post(tech.id,Profession.Recruit),"no mid-transfer changes");
            w.Validate();
            string json=JsonSerializer.Serialize(w,HistoryStudy.Fields);
            var fork=JsonSerializer.Deserialize<World>(json,HistoryStudy.Fields);
            fork.Validate();
            while(tech.ship!=ship.id && waited++<3000){w.Step();fork.Step();}
            Check(w.ledger.staffTransfers==1 && ship.captain==tech.id && tech.ship==ship.id && !w.Staff(tech.id).Pending,
                "passenger becomes captain");
            Check(JsonSerializer.Serialize(w,HistoryStudy.Fields)==JsonSerializer.Serialize(fork,HistoryStudy.Fields),"resume transfer");
            Check(ship.hold && w.Assign(ship.id,false),"captain waits for owner work order");
            w.Advance(2*Day);w.Validate();
            Check(ship.trips>0 && w.ledger.wages>0 && w.ledger.missedPayroll==0 && w.TotalMoney()==w.ledger.money,"works on payroll");
            Check(w.Recall(ship.id,1),"recall for relief");
            for(int k=0;k<600 && !w.CanRelieve(tech);k++)w.Step();
            Check(w.Post(tech.id,Profession.Recruit) && ship.captain==-1 && ship.hold,"reserve at berth");
            Check(w.Dismiss(tech.id) && w.DailyPayroll()==0 && w.WageArrears()==0,"honour termination");w.Validate();
            Console.WriteLine($"COMPANY job changes, ticket {fare} cr, {waited}s to berth, shifts {ship.trips}, wages {w.ledger.wages}, total {w.TotalMoney()}");
            w=Found(91);
            person=w.people.First(p=>w.Applicant(p));
            Check(w.Hire(person.id),"hire for debt");
            w.Transfer(Player,1,(int)w.Cash);
            w.Advance(3*Day);
            Check(w.ledger.resignations==1 && person.employee==0 && w.WageArrears()>0,"walk out after unpaid labour");
            w.Transfer(1,Player,500);
            Check(w.SettlePayroll() && w.WageArrears()==0 && w.ledger.wages>0,"ex-employee paid");
            w.Validate();
            Console.WriteLine("OK staff training, level, unpaid resignation, preserved debt and repayment");
        }
    }
}
