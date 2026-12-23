using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        void BeginDelegations()
        {
            for(int f=0;f<Atlas.Nations;f++)
                for(int seat=0;seat<3;seat++)
                {
                    int best=-1;
                    Person winner=null;
                    foreach(var p in people)
                    {
                        if(p.faction!=f || p.job!=Profession.Local) continue;
                        int score=p.influence+p.skill+(seat==0 ? p.ambition : seat==1 ? p.courage : p.empathy);
                        if(score<=best) continue;
                        winner=p; best=score;
                    }
                    if(winner==null) throw new InvalidOperationException("No eligible delegate");
                    delegation[f*3+seat]=winner.id;
                    winner.job=Profession.Delegate; winner.post=f; winner.plan=Intention.Security;
                    winner.Remember("Представитель · "+Atlas.States[f]);
                }
        }
        void TrackTrade(int a,int b,int g,int quantity,int paid)
        {
            var pair=Pair(a,b);
            if(pair==null) return;
            var seller=nations[a];
            var buyer=nations[b];
            seller.exports+=paid;seller.exportDay+=paid;
            buyer.imports+=paid;buyer.importDay+=paid;
            if(pair.freeUntil>tick && pair.settlement>0)wars[pair.settlement-1].tradeUnderTerms+=paid;
            pair.flow+=paid;
            pair.net+=(pair.a==a ? 1 : -1)*paid;
            if(Vital(g)) pair.supply+=quantity;
        }

        public int Vote(Person p,Treaty pair)
        {
            int need=100-sites[p.home].condition;
            int market=Math.Min(16,pair.flow/3000);
            int kin=people[p.kin].faction==(p.faction==pair.a ? pair.b : pair.a) ? 10 : 0;
            int cooperation=p.empathy/4+market+p.ambition*market/110+need/3+kin+Math.Min(18,pair.supply/2)+pair.talks*6;
            int deficit=(p.faction==pair.a ? -pair.net : pair.net);
            int resistance=16+p.courage/10+pair.conflict*9+danger[Location(p)]/9+
                Math.Max(0,Math.Min(18,deficit/1400))+pair.dispute*13;
            return cooperation>=resistance ? 1 : -1;
        }

        void Council()
        {
            Treaty dispute=null;
            int pressure=0;
            foreach(var t in treaties)
            {
                if(t.dispute>0) { t.dispute--; continue; }
                if(t.war!=0 || t.truce>tick || t.freeUntil>tick)continue;
                int volume=Math.Min(25,Math.Abs(t.net)/900);
                int local=t.a==rulers[storm] || t.b==rulers[storm] ? 15 : 0;
                int score=volume+local+t.conflict*12+Roll(24);
                if(score>pressure) { dispute=t; pressure=score; }
            }
            if(dispute!=null && pressure>=38) dispute.dispute=4;
            foreach(var pair in treaties)
            {
                pair.trade=(pair.trade*11+pair.flow)/12;
                pair.balance=(pair.balance*11+pair.net)/12;
                pair.incidents=Math.Min(30,pair.incidents*5/6+pair.conflict);
                int previously=pair.value;
                string status=pair.Status;
                int positive=0,total=0,yes=0;
                for(int seat=0;seat<6;seat++)
                {
                    var p=people[delegation[(seat<3 ? pair.a : pair.b)*3+seat%3]];
                    int weight=1+p.influence/25;
                    total+=weight; p.vote=pair.positions[seat]=Vote(p,pair);
                    if(p.vote>0) { positive+=weight; yes++; }
                }
                int council=positive*2-total;
                int drift=-pair.value/9;
                if(pair.talks>0) pair.dispute=Math.Max(0,pair.dispute-2);
                int change=Clamp(council/5+Math.Min(3,pair.flow/16000)-Math.Min(8,pair.conflict*2)+
                    Math.Min(3,pair.supply/20)+pair.talks*4+drift-pair.dispute*3,-17,13);
                if(pair.value< -28 && pair.conflict==0 && pair.dispute==0) change=Math.Max(change,1);
                pair.value=pair.war>0?-78:Clamp(previously+change,-90,90);
                if(pair.truce>tick && pair.war==0 && pair.rightsUntil<=tick)
                    pair.value=Math.Max(-24,pair.value);
                if(pair.value>=60 && !pair.alliance)
                {
                    pair.alliance=true;ledger.defensePacts++;
                    Note(LandmarkEvent.Alliance,pair.a,pair.b,Atlas.Capitals[pair.a],
                        Atlas.States[pair.a]+" и "+Atlas.States[pair.b]+" заключили союз. Оборот "+pair.trade+" кр.");
                }
                if(pair.alliance && pair.value<32)
                {
                    pair.alliance=false;
                    Note(LandmarkEvent.Alliance,pair.a,pair.b,Atlas.Capitals[pair.a],
                        Atlas.States[pair.a]+" и "+Atlas.States[pair.b]+" приостановили союз.");
                }
                pair.support=yes; pair.votes=total; pair.lastDecision=tick;
                pair.reason=pair.talks>0 ? "Переговоры при участии пилота" : pair.dispute>0 ?
                    "Спор о транзите · перевес "+Math.Abs(pair.net)+" кр." : pair.conflict>0 ?
                    "Инциденты на трассах · "+pair.conflict : pair.supply>10 ?
                    "Гуманитарные рейсы · "+pair.supply+" ед." : pair.flow>0 ?
                    "Товарооборот · "+pair.flow+" кр." : "Пересмотр транзитного соглашения";
                if(pair.war>0)pair.reason=wars[pair.war-1].motive;
                else if(status!=pair.Status || Math.Abs(change)>=8 || pair.talks>0)
                    News(Atlas.States[pair.a]+" / "+Atlas.States[pair.b]+" · "+pair.Status+" · "+pair.reason,
                        Location(people[delegation[pair.a*3]]),-1,delegation[pair.a*3],4);
                pair.net=pair.flow=pair.conflict=pair.supply=pair.talks=0;
                ledger.ballots++;
            }
        }

        public bool Mediate(int pairIndex)
        {
            if(pairIndex<0 || pairIndex>=treaties.Count) return Say("Договор не выбран");
            var pair=treaties[pairIndex];
            if(tick<aidTime) return Say("Идут переговоры · "+(aidTime-tick)+" с");
            if(Cash<1600) return Say("Для переговоров нужно 1 600 кр.");
            Transfer(Player,pair.a,800); Transfer(Player,pair.b,800);
            pair.talks+=2;pair.lastTalks=tick;
            pair.strainA=Math.Max(0,pair.strainA-45);pair.strainB=Math.Max(0,pair.strainB-45);
            standing[pair.a]=Math.Min(100,standing[pair.a]+2); standing[pair.b]=Math.Min(100,standing[pair.b]+2);
            aidTime=tick+Day/2;
            for(int i=0;i<2;i++)
            {
                var member=people[delegation[(i==0 ? pair.a : pair.b)*3+1]];
                member.relation=Math.Min(100,member.relation+4);
                member.Remember("Встреча с пилотом · "+Atlas.States[pair.a]+" / "+Atlas.States[pair.b]);
            }
            return Say("Предложение вынесено на ближайший совет",true);
        }

        void Incident(Vessel v,Person p)
        {
            if(tick<v.nextIncident || v.Plan.duty==Duty.Escort) return;
            int host=rulers[v.sector];
            int risk=Threat(v,v.sector);
            int roll=Roll(1400);
            if(roll>=risk || Intercept(v,roll))return;
            int damage=8+Roll(22);
            v.health=Math.Max(12,v.health-damage); v.wait=4+Roll(10);
            v.nextIncident=tick+90;
            p.hitSector=v.sector;p.carefulUntil=tick+Day;
            p.fatigue=Math.Min(100,p.fatigue+15);
            var pair=Pair(v.owner,host);
            // Weather damages hulls, but cannot create a diplomatic incident.
            bool ambush=storm!=v.sector || roll>=76;
            if(pair!=null && ambush)
            {
                pair.conflict++;
                var ministry=nations[v.owner];
                ministry.attacks[v.sector]=Math.Min(1200,ministry.attacks[v.sector]+12);
            }
            ledger.incidents++;
            p.Remember((ambush?"Нападение у врат · ":"Магнитная буря · ")+Atlas.Names[v.sector]);
            News(v.CallSign+" · задержка на переходе, корпус "+v.health+"%",v.sector,-1,p.id,4);
        }

        void Repair(Vessel v)
        {
            var p=people[v.captain];
            p.plan=Intention.Recover;
            foreach(var site in sites)
            {
                if(site.sector!=v.sector || site.Building || site.paused || !Allowed(site.owner,v.owner,Metal) ||
                    site.Free(Metal)<3 || site.Free(Cell)<2 || (site.owner==Player && v.owner!=Player)) continue;
                int price=site.owner==v.owner ? 0 : Ask(site,Metal,v.owner)*2+Ask(site,Cell,v.owner);
                if(Available(v.owner)<price) continue;
                Transfer(v.owner,site.owner,price);
                site.stock[Metal]-=2; site.stock[Cell]--;
                ledger.used[Metal]+=2; ledger.used[Cell]++;
                site.balance+=price;
                v.health=100;
                v.profit-=price;
                p.Remember("Ремонт · "+site.name);
                v.wait=12; v.task=Activity.Idle;
                return;
            }
            // No local parts. Limp to the nearest sector with a stocked supplier.
            int distance=int.MaxValue, goal=-1;
            foreach(var site in sites)
            {
                if(site.Building || site.paused || site.sector==v.sector || site.Free(Metal)<3 || site.Free(Cell)<2 ||
                    !Allowed(site.owner,v.owner,Metal)) continue;
                int d=Atlas.Distance(v.sector,site.sector);
                if(d<distance) { goal=site.id; distance=d; }
            }
            if(goal<0) { v.wait=10; return; }
            v.task=Activity.Returning; v.goal=goal;
        }

        // The invoice is paid only for an actual foreign crossing. The owner of a captured
        // sector collects future tolls. Allied, military and humanitarian transits are exempt.
        void TransitInvoice(Vessel v)
        {
            int from=v.owner,to=rulers[v.sector];
            var pair=Pair(from,to);
            if(from!=Player && v.campaign==0 && v.Plan.duty!=Duty.Escort)
            {
                var state=nations[from];
                state.traffic[v.sector]=Math.Min(10000,state.traffic[v.sector]+1);
            }
            if(pair==null || v.campaign!=0 || v.passenger>=0 || Vital(v.goods))return;
            if(pair.settlement>0 && pair.truce>tick)
            {
                var peace=wars[pair.settlement-1];
                if(peace.claim==Claim.Security && peace.result==Settlement.Success && peace.sector==v.sector)
                {peace.protectedTransits++;ledger.safeTransits++;}
            }
            if(pair.alliance || pair.freeUntil>tick || pair.war>0 || v.task==Activity.Escort)return;
            int amount=1+v.Radius/8+Tariff(from,to)/3;
            if(Available(from)<amount)return;
            Transfer(from,to,amount);
            v.profit-=amount;
            nations[from].tollsPaid+=amount;nations[to].tollsTaken+=amount;
            clearing[from]-=amount;clearing[to]+=amount;
            ledger.transitPaid+=amount;ledger.tolls++;
        }

        // If a treasury is running down, officials hold back discretionary imports
        // and sell excess stock sooner. This never changes the price of an existing order.
        void Budget(Government state)
        {
            int f=state.id;
            state.netChange=(int)(bank[f]-state.lastBalance);
            state.lastBalance=bank[f];
            state.netDay=state.exportDay-state.importDay;
            int runway=Math.Max(1,state.importDay);
            state.exportDay=state.importDay=0;
            int floor=Math.Max(950000,runway*4);
            int shortage=100-(int)Math.Min(100,Available(f)*100/floor);
            int goal=Clamp(shortage*3/4+Clamp(-state.netDay/6000,-10,14),0,80);
            state.thrift=(2*state.thrift+goal+2)/3;
        }

        void Climate()
        {
            if(tick%(Day/2)==1)
            {
                storm=(storm+1+Roll(Atlas.Count-1))%Atlas.Count;
                surge=(storm+1+Roll(Atlas.Count-1))%Atlas.Count;
                danger[storm]=Math.Min(90,danger[storm]+27);
                News("Магнитная буря · "+Atlas.Names[storm]+" · падает выработка энергии",storm,storm,-1,4);
                News("Сезон пересадки · повышенный спрос на воду и провизию",surge,HomeCity(surge),-1,1);
            }
            if(tick%30==0)
            {
                for(int s=0;s<Atlas.Count;s++)
                {
                    protection[s]=Math.Max(protectedUntil[s]>tick?34:0,protection[s]-7);
                    int deprivation=100-sites[HomeCity(s)].condition;
                    int normal=IsCapital(s)?12:Atlas.OnRing(s)?22:36;
                    if(protectedUntil[s]>tick)normal=Math.Max(8,normal-14);
                    if(Front(s)!=null)normal+=50;
                    if(storm==s)normal+=18;
                    danger[s]=Clamp(danger[s]+Roll(7)-3+deprivation/35+(normal-danger[s])/9,8,90);
                }
            }
            if(tick%(Day/2)==0)Council();
        }
    }
}
