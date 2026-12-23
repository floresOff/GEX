using System;
using System.Linq;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // Test-only partial class. These controlled fixtures never run in a game or an
    // observer experiment. They isolate each cause from the other competing claims.
    public sealed partial class World
    {
        internal static void PolicyTests()
        {
            void Check(bool ok,string detail)
            {
                if(!ok)throw new Exception("Policy scenario failed: "+detail);
            }
            Check(Calendar(0)=="01.01.001  00:00" && Calendar(Year-Day,false)=="31.12.001" &&
                Calendar(Year)=="01.01.002  00:00" && Calendar(Year+Day*59,false)=="01.03.002","calendar");
            var world=Found(70419);
            var seam=world.fields.First(d=>!IsCapital(d.sector) && Atlas.Links[d.sector].Any(i=>world.rulers[i]!=world.rulers[d.sector]));
            int sector=seam.sector,b=world.rulers[sector];
            int a=world.rulers[Atlas.Links[sector].First(i=>world.rulers[i]!=b)];
            var pair=world.Pair(a,b);
            var cabinet=world.nations[a];var rival=world.nations[b];
            cabinet.expansion=0;cabinet.resolve=cabinet.commerce=98;cabinet.caution=2;cabinet.readiness=380;
            pair.value=-53;pair.balance=pair.trade=0;
            Array.Clear(cabinet.pressure,0,Count);
            Motion Proposal()=>world.Evaluate(cabinet,rival,pair);
            Check(Proposal().score==0,"no cause, no war");
            cabinet.pressure[seam.good]=87;
            Check(Proposal().score==0 && !seam.Known(a),"no claim based on a hidden pocket");
            world.Reveal(seam,a);
            Check(!world.CanMine(a,sector,seam.good) && Proposal().claim==Claim.Mining && Proposal().score>=76,"denied access during shortage");
            cabinet.pressure[seam.good]=0;pair.trade=18000;pair.balance=pair.a==a?-13000:13000;
            Check(Proposal().claim==Claim.Trade && Proposal().score>=76,"import imbalance");
            pair.trade=pair.balance=0;cabinet.attacks[sector]=144;
            Check(Proposal().claim==Claim.Security && Proposal().sector==sector && Proposal().score>=76,"actual site of hostile encounters");
            cabinet.attacks[sector]=0;cabinet.expansion=98;
            Check(Proposal().claim==Claim.Territory && !IsCapital(Proposal().sector),"strategic target");
            pair.truce=world.tick+1;
            Check(Proposal().score==0,"truce veto");
            pair.truce=0;
            for(int i=0;i<3;i++)
            {
                var member=world.people[world.delegation[3*a+i]];
                member.courage=member.ambition=0;member.empathy=100;
            }
            world.Debate(pair,a,b,100);
            Check(pair.war==0 && pair.truce>world.tick,"council rejected invasion");

            void Resolve(Claim claim)
            {
                var w=Found(70419);
                var treaty=w.Pair(a,b);
                long total=w.TotalMoney();
                int owner=w.sites[sector].owner;
                w.StartWar(treaty,a,b,new Motion(claim,sector,100,70,seam.good),2);
                var war=w.Front(sector);
                Check(war!=null && !w.Allowed(a,b,Gun) && w.Allowed(a,b,Food),"wartime restrictions and aid");
                Check(w.sites[war.baseA].target[Missile]==28 && w.sites[war.baseB].target[Missile]==28,"mobilized orders");
                w.Advance(100);
                w.Validate();
                w.EndWar(war,Settlement.Success,"Проверка условий");
                w.Step();
                Check(w.CurrentWar(a)==null && w.CurrentWar(b)==null && treaty.truce>w.tick,"stand-down");
                Check(w.sites[sector].owner==owner,"private property retained");
                Check(w.rulers[sector]==(claim==Claim.Territory?a:b),"authority matches terms");
                if(claim==Claim.Mining)
                {
                    treaty.value=-71;
                    Check(w.CanMine(a,sector,seam.good) && !w.CanMine(a,sector,seam.good==Ore?Ice:Ore),"restricted licence");
                    treaty.rightsUntil=w.tick;
                    Check(!w.CanMine(a,sector,seam.good),"licence expiration");
                }
                if(claim==Claim.Trade)
                {
                    treaty.value=-46;
                    Check(w.Allowed(a,b,Gun) && w.Tariff(a,b)==0,"free corridor");
                    treaty.freeUntil=w.tick;
                    Check(!w.Allowed(a,b,Gun) && w.Tariff(a,b)>0,"customs resume");
                }
                if(claim==Claim.Security)Check(w.protectedUntil[sector]==treaty.truce && w.protection[sector]>=34,"joint patrols");
                w.Advance(160);
                Check(w.TotalMoney()==total && w.ledger.truces==1,"peace invoice conservation");
                w.Validate();
            }
            Resolve(Claim.Territory);Resolve(Claim.Security);Resolve(Claim.Trade);Resolve(Claim.Mining);
            Console.WriteLine("OK calendar, four distinct war causes, council veto, embargo, access, fees, ownership and ceasefire");
        }
    }
}
