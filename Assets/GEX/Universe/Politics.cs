using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public enum Claim { Mining, Trade, Territory, Security, Liberation }
    public enum LandmarkEvent { FirstSession, Mandate, Alliance, Border, Ultimatum, War, Ceasefire, Industry, Supply, Treasury, Raid, Sinking, Outage, Rebuilt, Recovery, Import, Recon, Mine, Warning, Sweep, Ambush }
    public enum Settlement { Fighting, Success, Repelled, Stalemate, Negotiated }

    [Serializable]
    public sealed class Government
    {
        public int id, resolve, commerce, expansion, caution, nextElection, seat, sectors;
        public int[] pressure=new int[Goods.Count], strengthByRole=new int[7];
        public int[] traffic=new int[Atlas.Count], attacks=new int[Atlas.Count];
        public int nextSession, sessions;
        public int readiness, critical=-1, security, service, fatigue, campaign, regroupUntil;
        public int won, lost, fought, unitsLost, victories, launches, agendaSector=-1, investment=0;
        public int concern, mandate, emergencySince, recoverySince, nextInvestment;
        public int thrift, importDay, exportDay, netDay, netChange;
        public long exports, imports, lastBalance, tollsPaid, tollsTaken;
        public long delivered, received, freightTrips, rawMined, rockMined, oilMined;
        public long motors, propellant, distillate, stopped, factoryTicks, idleYards;
        public int externalOrderAt;
        public bool distress, insolvency;
        public string policy;
        public long militarySpend;
        public int relief, seek, needAt, lastAid, lastReliefNote, fallback, shipwright, relieved, reliefPlans, importsArrived, domesticSupplies;
        public int economicDamage, civilianLosses, ruins, restored, reliefContracts, untilReview;
        public string response;
    }

    [Serializable]
    public sealed class StrategicEvent
    {
        public int tick, nation, other, sector, war, value;
        public LandmarkEvent kind;
        public string title;
    }

    [Serializable]
    public sealed class War
    {
        public Estimate outlookA=new Estimate(),outlookB=new Estimate();
        public int id, start, end, attacker, defender, sector, good=-1;
        public int baseA, baseB, balance, lossesA, lossesB, sortiesA, sortiesB, stalled;
        public int strengthA, strengthB, peakA, peakB, lastClash, supplies, ammunition;
        public int score, yes, firstShot, tollA, tollB, costA, costB, termsUntil;
        public int consultAt, initialProspect, priorYes;
        public int unitsMined, protectedTransits;
        public int nextRaidA, nextRaidB, raidA, raidB, civA, civB, plantsA, plantsB;
        public long cargoDamage, industryDamage;
        public long tradeUnderTerms;
        public Claim claim;
        public Settlement result;
        public string motive,terms;
        public bool Active=>result==Settlement.Fighting;
        public int Depot(int f)=>f==attacker?baseA:baseB;
        public int Other(int f)=>f==attacker?defender:attacker;
        public string Sides=>Atlas.States[attacker]+" → "+Atlas.States[defender];
        public string Name=>claim switch
        {
            Claim.Mining=>"Доступ к сырью",Claim.Trade=>"Торговый коридор",Claim.Security=>"Защита транзита",
            Claim.Liberation=>"Возвращение сектора",_=>"Захват территории"
        };
    }

    public sealed partial class World
    {
        // Campaign years have 365 days. There is deliberately no dependency on the OS clock.
        public const int Year=Day*365;
        static readonly int[] monthDays={31,28,31,30,31,30,31,31,30,31,30,31};
        public static string Calendar(int moment,bool includeTime=true)
        {
            int day=moment%Year/Day;
            int month=0;
            while(day>=monthDays[month])day-=monthDays[month++];
            int mins=moment%Day*1440/Day;
            return (day+1).ToString("00")+"."+(month+1).ToString("00")+"."+(moment/Year+1).ToString("000")+
                (includeTime?"  "+(mins/60).ToString("00")+":"+(mins%60).ToString("00"):"");
        }

        public int[] rulers=(int[])Atlas.Rulers.Clone();
        public int[] protectedUntil=new int[Atlas.Count];
        public Government[] nations=new Government[Atlas.Nations];
        public List<War> wars=new List<War>();
        public List<StrategicEvent> history=new List<StrategicEvent>();
        public int historyCount;
        [NonSerialized]public Action<StrategicEvent> recorded;
        public War CurrentWar(int f)=>f>=0 && f<Atlas.Nations && nations[f].campaign>0?wars[nations[f].campaign-1]:null;
        public War Front(int s)
        {
            var w=CurrentWar(rulers[s]);
            return w!=null && w.sector==s?w:null;
        }
        public string Relation(Treaty t)=>t.war>0?"Война":tick<t.truce?"Перемирие":t.freeUntil>tick?"Свободная торговля":t.Status;

        void Note(LandmarkEvent kind,int a,int b,int sector,string action,int campaign=0,int value=0,bool headline=true)
        {
            var entry=new StrategicEvent {tick=tick,nation=a,other=b,sector=sector,kind=kind,title=action,war=campaign,value=value};
            historyCount++;
            if(history.Count>=1024)history.RemoveAt(0);
            history.Add(entry);
            recorded?.Invoke(entry);
            if(headline)News(action,sector,-1,(uint)a>=Atlas.Nations?-1:delegation[3*a],4);
        }
        public bool CanMine(int f,int s,int g)
        {
            int owner=rulers[s];
            if(owner==f || Allowed(owner,f,g))return true;
            var t=Pair(f,owner);
            return t!=null && t.war==0 && t.rightsUntil>tick && t.licensedSide==f &&
                t.licenseSector==s && t.licenseGood==g;
        }
        void FormGovernments()
        {
            for(int f=0;f<Atlas.Nations;f++)
            {
                var state=nations[f]=new Government {id=f,nextElection=tick+Day*(45+Roll(65)),seat=Roll(3),lastBalance=bank[f]};
                Cabinet(state);
            }
            ReadEconomies();
            Note(LandmarkEvent.FirstSession,-1,-1,0,tick==0?"Шесть правительств открыли первый торговый год.":"Начато ведение межзвёздной хроники.",0,0,false);
        }

        void Cabinet(Government cabinet)
        {
            int f=3*cabinet.id;
            var chair=people[delegation[f]];
            var admiral=people[delegation[f+1]];
            var consul=people[delegation[f+2]];
            // Delegates and the current vote, never species, drive the mandate.
            cabinet.expansion=(chair.ambition+chair.courage+admiral.ambition+Roll(101))/4;
            cabinet.commerce=(consul.ambition+consul.skill+chair.skill+Roll(101))/4;
            cabinet.resolve=(admiral.courage+chair.ambition+admiral.skill+Roll(101))/4;
            cabinet.caution=(consul.empathy+chair.empathy+admiral.empathy+Roll(101))/4;
            cabinet.mandate++;
            SetAgenda(cabinet);
        }
        void Elections(Government state)
        {
            if(tick<state.nextElection || state.campaign>0)return;
            state.nextElection=tick+Day*(64+Roll(61));
            int f=state.id,index=f*3+state.seat;
            var old=people[delegation[index]];
            int best=-1;
            Person member=null;
            foreach(var p in people)
            {
                if(p.faction!=f || p.ship>=0 || p.preferred>=0 || p.job!=Profession.Local)continue;
                int appeal=state.seat==0?p.ambition:state.seat==1?p.courage:p.empathy;
                int score=appeal+p.influence+p.skill+(state.service<65?p.empathy/2:p.ambition/4)+Roll(39);
                if(score<=best)continue;
                best=score;member=p;
            }
            if(member==null)return;
            old.job=Profession.Local;old.post=-1;old.plan=Intention.Rest;
            old.Remember("Завершил работу в совете · "+Atlas.States[f]);
            delegation[index]=member.id;
            member.job=Profession.Delegate;member.post=f;member.plan=Intention.Security;
            member.Remember("Получено место в совете · "+Atlas.States[f]);
            state.seat=(state.seat+1)%3;
            Cabinet(state);
            Note(LandmarkEvent.Mandate,f,-1,Atlas.Capitals[f],Atlas.States[f]+" · новый делегат "+member.name+" вместо "+old.name,0,member.id);
        }

        // Public services are measured in controlled districts. Input requests belong to the companies
        // operating the factories, including establishments abroad.
        void ReadEconomies()
        {
            foreach(var state in nations)
            {
                state.sectors=state.service=state.security=state.readiness=0;
                Array.Clear(state.strengthByRole,0,state.strengthByRole.Length);
            }
            for(int s=0;s<Atlas.Count;s++)
            {
                var state=nations[rulers[s]];
                state.sectors++;
                state.service+=sites[HomeCity(s)].condition;
                state.security+=Math.Max(0,danger[s]-protection[s]/2);
            }
            foreach(var ship in ActiveShips)
            {
                if(ship.owner==Player || ship.captain<0)continue;
                var state=nations[ship.owner];
                state.strengthByRole[(int)ship.Plan.duty]++;
                if(ship.Plan.duty==Duty.Escort && ship.fuel>0 && ship.health>35)
                    state.readiness+=CombatPower(ship);
            }
            foreach(var state in nations)
            {
                state.service/=Math.Max(1,state.sectors);
                state.security/=Math.Max(1,state.sectors);
                int worst=-1;
                foreach(int g in strategicGoods)
                {
                    int capacity=0,waiting=0,stopped=0,lines=0;
                    foreach(var s in sites)
                    {
                        if(s.owner!=state.id || s.Project || s.paused || s.kind==Site.Port ||
                            s.kind==Site.Depot || s.target[g]<=0 || Produces(s,g))continue;
                        lines++;
                        capacity+=s.target[g];
                        waiting+=s.Need(g);
                        if(s.shortage==g)stopped++;
                    }
                    int score=capacity==0?0:Math.Min(125,100*waiting/capacity+80*stopped/Math.Max(1,lines));
                    state.pressure[g]=tick==0?score:(state.pressure[g]*3+score+2)/4;
                    if(state.pressure[g]>worst){worst=state.pressure[g];state.critical=g;}
                }
                state.concern=worst;
                var w=CurrentWar(state.id);
                state.policy=w!=null?(w.attacker==state.id?w.Name:"Оборона")+" · "+Atlas.Names[w.sector]:
                    state.service<65?"Снабжение городов":worst>=34?"Импорт · "+Name[state.critical]:
                    state.fatigue>35?"Восстановление флота":state.security>40?"Защита путей":
                    state.commerce>state.expansion?"Расширение торговли":"Укрепление границ";
                if(tick>0)
                {
                    ReviewHealth(state);
                    Budget(state);
                }
            }
        }
        static readonly int[] strategicGoods={Ore,Ice,Crystal,Gas,Oil,Cell,Fuel,Metal,Medicine,Frame,Chip,Polymer};
        void ReviewHealth(Government state)
        {
            int f=state.id,capital=Atlas.Capitals[f];
            if(!state.distress && state.service<56)
            {
                state.distress=true;state.emergencySince=tick;
                Note(LandmarkEvent.Supply,f,-1,capital,Atlas.States[f]+" · перебои в городах, снабжение "+state.service+"%",0,state.service);
            }
            if(state.distress && state.service>=71)
            {
                state.distress=false;state.recoverySince=tick;
                Note(LandmarkEvent.Supply,f,-1,capital,Atlas.States[f]+" · восстановлено снабжение городов, "+state.service+"%",0,state.service);
            }
            bool poor=Available(f)<(state.insolvency?700000:320000);
            if(poor!=state.insolvency)
            {
                state.insolvency=poor;
                Note(LandmarkEvent.Treasury,f,-1,capital,Atlas.States[f]+(poor?" · кассовый кризис, ":" · казна восстановилась, ")+Available(f)+" кр.");
            }
        }
        void VerifyPolitics()
        {
            Require(protectedUntil.Length==Atlas.Count,"sector patrols");
            Require(rulers.Length==Atlas.Count && nations.Length==Atlas.Nations,"sovereignty");
            for(int i=0;i<Atlas.Count;i++)Require((uint)rulers[i]<Atlas.Nations && (!IsCapital(i) || rulers[i]==Atlas.Rulers[i]),"capital");
            foreach(var state in nations)
            {
                Require(state!=null && state.id>=0 && nations[state.id]==state && state.sectors>=1 &&
                    state.pressure.Length==Count && state.campaign>=0 && state.campaign<=wars.Count,"government");
                for(int seat=0;seat<3;seat++)
                {
                    var p=people[delegation[state.id*3+seat]];
                    Require(p.job==Profession.Delegate && p.faction==state.id && p.post==state.id,"delegation");
                }
                Require(state.traffic.Length==Atlas.Count && state.attacks.Length==Atlas.Count &&
                    state.imports>=0 && state.exports>=0 && state.tollsPaid>=0 && state.tollsTaken>=0,"state balance");
                var front=CurrentWar(state.id);
                if(front!=null)Require(front.Active && (front.attacker==state.id || front.defender==state.id),"mobilization");
            }
            foreach(var war in wars)
            {
                Require(wars[war.id-1]==war && war.start<=tick && war.attacker!=war.defender && (uint)war.sector<Atlas.Count,"campaign");
                if(!war.Active){Require(war.end>war.start && war.end<=tick,"peace date");continue;}
                Require(CurrentWar(war.attacker)==war && CurrentWar(war.defender)==war && rulers[war.sector]==war.defender &&
                    Pair(war.attacker,war.defender).war==war.id && !IsCapital(war.sector),"front ownership");
            }
            foreach(var t in treaties)
            {
                Require(t.war==0 || CurrentWar(t.a)?.id==t.war && CurrentWar(t.b)?.id==t.war,"war parties");
                Require(t.settlement>=0 && t.settlement<=wars.Count &&
                    (t.settlement==0 || !wars[t.settlement-1].Active && Pair(wars[t.settlement-1].attacker,wars[t.settlement-1].defender)==t),"war settlement");
            }
        }
    }
}
