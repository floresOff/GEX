using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        readonly struct Motion
        {
            public readonly Claim claim;
            public readonly int sector, good, score, evidence;
            public Motion(Claim claim,int sector,int score,int evidence,int good=-1)
            {this.claim=claim;this.sector=sector;this.score=score;this.evidence=evidence;this.good=good;}
        }

        bool Adjacent(int nation,int sector)
        {
            foreach(int n in Atlas.Links[sector])if(rulers[n]==nation)return true;
            return false;
        }

        // Competing motions use the same threshold. A frontier can be valuable for its
        // minerals, the goods actually crossing it, recent incidents or its location.
        Motion Evaluate(Government cabinet,Government rival,Treaty pair)
        {
            int a=cabinet.id,b=rival.id;
            if(pair.value>=-13 || pair.truce>tick || cabinet.campaign>0 || rival.campaign>0 ||
                cabinet.regroupUntil>tick || rival.regroupUntil>tick || cabinet.readiness<22 ||
                cabinet.fatigue>56 || Available(a)<115000 || cabinet.service<46)return default;
            int force=Clamp((cabinet.readiness-rival.readiness)*30/Math.Max(25,rival.readiness),-22,16);
            int friction=(-pair.value)/3+(cabinet.resolve-cabinet.caution)/5-cabinet.fatigue/3;
            int deficit=a==pair.a?-pair.balance:pair.balance;
            var best=default(Motion);
            for(int s=0;s<Atlas.Count;s++)
            {
                if(rulers[s]!=b || IsCapital(s) || !Adjacent(a,s))continue;
                // Evaluate the actual district. Border traffic, local patrols and
                // productive assets matter even for two gates with the same degree.
                int frontage=0;
                foreach(int l in Atlas.Links[s])if(rulers[l]==a)frontage++;
                int volume=Math.Min(16,cabinet.traffic[s]/8);
                int sitesHere=LocalStations(s).Count;
                int junction=Atlas.Links[s].Length*2+(Atlas.OnRing(s)?5:0);
                int posture=Clamp((cabinet.expansion-cabinet.commerce)/3,-10,10);
                int access=frontage*3+Math.Min(8,sitesHere/2)-protection[s]/6;
                int incidents=(cabinet.attacks[s]+5)/12;
                if((cabinet.expansion>=48 || Atlas.Rulers[s]==a) && force>=-11)
                {
                    bool home=Atlas.Rulers[s]==a;
                    int strategic=8+cabinet.expansion/2+force+junction+access+posture+(home?21:0)+(cabinet.sectors<4?5:0);
                    if(strategic+friction>best.score)
                        best=new Motion(home?Claim.Liberation:Claim.Territory,s,strategic+friction,cabinet.readiness);
                }
                if(pair.freeUntil<=tick && deficit>850 && pair.trade>1800)
                {
                    int market=23+cabinet.commerce/3+Math.Min(38,deficit/160)+junction+volume+friction-posture;
                    if(market>best.score)best=new Motion(Claim.Trade,s,market,deficit);
                }
                if(incidents>=3 && protectedUntil[s]<=tick)
                {
                    int security=22+cabinet.resolve/3+Math.Min(38,incidents*5)+danger[s]/8+friction;
                    if(security>best.score)best=new Motion(Claim.Security,s,security,incidents);
                }
                foreach(var seam in Deposits(s))
                {
                    int g=seam.good;
                    if(!seam.Known(a) || seam.Free<120 || CanMine(a,s,g))continue;
                    int shortage=cabinet.pressure[g];
                    if(shortage<15)continue;
                    bool local=false;
                    foreach(var d in fields)
                        if(d.good==g && d.Known(a) && rulers[d.sector]==a && d.Free>=300){local=true;break;}
                    int value=28+seam.grade*3+Math.Min(49,shortage)+(local?0:12)+friction+Math.Min(6,seam.Free/500);
                    if(value>best.score)best=new Motion(Claim.Mining,s,value,shortage,g);
                }
            }
            return best;
        }

        string Cause(int a,int b,Motion m)
        {
            return m.claim switch {
                Claim.Mining=>Name[m.good]+" · индекс нехватки "+m.evidence+"%, доступ к поясу закрыт",
                Claim.Trade=>"Дефицит торговли с "+Atlas.States[b]+" · "+m.evidence.ToString("N0")+" кр. за расчётный период",
                Claim.Security=>"Атаки на переходах · индекс угрозы "+m.evidence,
                Claim.Liberation=>"Претензия на бывший сектор "+Atlas.States[a],
                _=>"Контроль узла из "+Atlas.Links[m.sector].Length+" переходов · силы "+m.evidence+" против "+nations[b].readiness
            };
        }

        int Debate(Treaty pair,int a,int b,int pressure)
        {
            if(pair.war!=0)return 0;
            var cabinet=nations[a];
            var m=Evaluate(cabinet,nations[b],pair);
            int before=pressure;
            bool varied=opening.Variable && opening.consent!=null;
            int threshold=varied?opening.consent[a]:100;
            int evidence=varied?Clamp(75+(cabinet.caution-cabinet.resolve)/6+cabinet.fatigue/6,66,93):76;
            int urgency=varied?Clamp(10+(cabinet.resolve-cabinet.caution)/8+pair.incidents/4,6,19):13;
            pressure=m.score<evidence?Math.Max(0,pressure-(varied?3+cabinet.caution/19:4)):
                Math.Min(120,pressure+Math.Min(urgency,2+(m.score-evidence+4)/4));
            if(m.score<evidence)return pressure;
            if(before<65 && pressure>=65 && tick>=pair.claimsAt)
            {
                pair.claimsAt=tick+Day*15;
                Note(LandmarkEvent.Ultimatum,a,b,m.sector,Atlas.States[a]+" · требование к "+Atlas.States[b]+
                    " · сектор «"+Atlas.Names[m.sector]+"». "+Cause(a,b,m));
            }
            if(pressure<threshold)return pressure;
            int yes=0,previous=0;
            int chance=MotionProspect(a,b,m.sector,m.claim);
            for(int i=0;i<3;i++)
            {
                var member=people[delegation[3*a+i]];
                int support=member.courage/3+member.ambition/4-member.empathy/4+m.score/2+pressure/5-
                    cabinet.fatigue/2-Math.Max(0,75-cabinet.service);
                if(support>=72)previous++;
                // The simulated council reads a two-day balance forecast. Supply
                // and the vote remain binding even for high model confidence.
                int opinion=Clamp((chance-450)*(55+member.skill)/6100,-8,8);
                bool accept=support+opinion>=72;
                if(accept)yes++;
                member.Remember((accept?"Поддержал":"Отклонил")+" операцию · "+Atlas.Names[m.sector]);
            }
            var view=Adviser(a,Forecast.Policy);
            view.lastDecision=tick;
            view.advice=Atlas.Names[m.sector]+" · продвижение "+chance/10+"% · за "+yes+" из 3";
            if((previous>=2)!=(yes>=2))view.changes++;
            if(yes<2)
            {
                pair.value=Clamp(pair.value+8,-90,90);
                pair.truce=tick+Day*8;
                Note(LandmarkEvent.Ultimatum,a,b,m.sector,Atlas.States[a]+" · совет отклонил поход в сектор «"+Atlas.Names[m.sector]+"», за "+yes+" из 3.");
                return 25;
            }
            StartWar(pair,a,b,m,yes);
            wars[pair.war-1].initialProspect=chance;wars[pair.war-1].priorYes=previous;
            return 0;
        }

        void Strategy()
        {
            ReadEconomies();
            foreach(var state in nations)
            {
                if(state.campaign==0)state.fatigue=Math.Max(0,state.fatigue-2);
                else state.fatigue=Math.Min(110,state.fatigue+1+(state.service<60?2:0)+(state.insolvency?3:0));
                Elections(state);
                for(int s=0;s<Atlas.Count;s++)
                {
                    state.traffic[s]=state.traffic[s]*4/5;
                    state.attacks[s]=state.attacks[s]*9/10;
                }
            }
            if(opening.Variable && opening.pace!=null)return;
            int first=tick/Day%treaties.Count;
            for(int i=0;i<treaties.Count;i++)
            {
                var pair=treaties[(i+first)%treaties.Count];
                if((tick/Day+i)%2==0)
                {
                    pair.strainA=Debate(pair,pair.a,pair.b,pair.strainA);
                    pair.strainB=Debate(pair,pair.b,pair.a,pair.strainB);
                }
                else
                {
                    pair.strainB=Debate(pair,pair.b,pair.a,pair.strainB);
                    pair.strainA=Debate(pair,pair.a,pair.b,pair.strainA);
                }
            }
        }

        // Each capital meets at its own cadence. At a meeting the strongest
        // viable motion is heard first. The rest can still be heard if it fails.
        void Sessions()
        {
            if(!opening.Variable || opening.pace==null)return;
            foreach(var n in nations)
            {
                int a=n.id;
                if(n.nextSession==0)n.nextSession=tick+170+Roll(opening.pace[a]);
                if(tick<n.nextSession)continue;
                n.sessions++;
                n.nextSession=tick+Math.Max(225,opening.pace[a]+(n.caution-n.resolve)*2-
                    Math.Min(110,n.security/3)+n.fatigue*2);
                if(n.campaign>0)continue;
                Treaty first=null;
                int best=0;
                foreach(var t in treaties)
                {
                    if(t.a!=a && t.b!=a)continue;
                    var m=Evaluate(n,nations[t.a==a?t.b:t.a],t);
                    int rank=m.score+(t.a==a?t.strainA:t.strainB);
                    if(rank<=best)continue;
                    first=t;best=rank;
                }
                if(first!=null)Hear(first,a);
                foreach(var t in treaties)
                    if(t!=first && (t.a==a || t.b==a))Hear(t,a);
            }
        }

        void Hear(Treaty t,int a)
        {
            if(t.a==a)t.strainA=Debate(t,a,t.b,t.strainA);
            else t.strainB=Debate(t,a,t.a,t.strainB);
        }

        int StagingCity(int side,int target)
        {
            int best=HomeCity(Atlas.Capitals[side]),low=int.MaxValue;
            foreach(var city in sites)
            {
                if(city.owner!=side || city.kind!=Site.City || city.Building || city.paused || rulers[city.sector]!=side)continue;
                int score=Atlas.Distance(city.sector,target)*100-city.condition/2-Math.Min(30,city.Free(Metal));
                if(score<low){low=score;best=city.id;}
            }
            return best;
        }

        void StartWar(Treaty pair,int a,int b,Motion motion,int yes)
        {
            var w=new War { id=wars.Count+1,start=tick,attacker=a,defender=b,sector=motion.sector,claim=motion.claim,
                good=motion.good,yes=yes,score=motion.score,motive=Cause(a,b,motion),
                baseA=StagingCity(a,motion.sector),baseB=StagingCity(b,motion.sector) };
            wars.Add(w);ledger.offensives++;
            pair.war=w.id;pair.value=-78;pair.strainA=pair.strainB=0;
            pair.reason=w.motive;
            pair.freeUntil=pair.rightsUntil=pair.settlement=0;
            foreach(int f in new[]{a,b})
            {
                var state=nations[f];state.campaign=w.id;state.fought++;
                state.policy=(a==f?w.Name:"Оборона")+" · "+Atlas.Names[w.sector];
                var staging=sites[w.Depot(f)];
                staging.target[Missile]=28;
                staging.target[Metal]=Math.Max(36,staging.target[Metal]);
            }
            danger[w.sector]=Math.Max(62,danger[w.sector]);
            WarOutlook(w,false);
            Note(LandmarkEvent.War,a,b,w.sector,w.Sides+" · "+w.Name+" · "+Atlas.Names[w.sector]+". "+w.motive,w.id);
        }

        void EndWar(War w,Settlement outcome,string cause)
        {
            RecallRaids(w);
            StandDownCordon(w);
            int a=w.attacker,b=w.defender,s=w.sector;
            var pair=Pair(a,b);
            w.end=tick;w.result=outcome;
            WarOutlook(w,true);
            pair.war=0;pair.truce=tick+Day*(62+Roll(58));pair.value=-12;
            pair.conflict=pair.dispute=pair.incidents=pair.talks=pair.strainA=pair.strainB=0;
            pair.claimsAt=pair.truce;
            w.termsUntil=pair.truce;pair.settlement=w.id;
            string terms;
            if(outcome==Settlement.Success)
            {
                nations[a].won++;nations[b].lost++;
                if(w.claim==Claim.Territory || w.claim==Claim.Liberation)
                {
                    rulers[s]=a;protectedUntil[s]=0;ResetVisibility();
                    foreach(var state in nations)state.attacks[s]=0;
                    nations[a].sectors++;nations[b].sectors--;
                    ledger.annexations++;
                    terms=Atlas.Names[s]+" переходит под контроль "+Atlas.States[a];
                    Note(LandmarkEvent.Border,a,b,s,terms,w.id,0,false);
                }
                else if(w.claim==Claim.Mining)
                {
                    pair.rightsUntil=pair.truce+Day*45;pair.licensedSide=a;
                    pair.licenseSector=s;pair.licenseGood=w.good;
                    pair.value=-31;w.termsUntil=pair.rightsUntil;
                    terms=Atlas.States[a]+" получает доступ к добыче · "+Name[w.good]+" до "+Calendar(w.termsUntil,false);
                    foreach(var d in Deposits(s))if(d.good==w.good && d.reserve>0)Reveal(d,a);
                }
                else if(w.claim==Claim.Trade)
                {
                    pair.freeUntil=pair.truce+Day*35;w.termsUntil=pair.freeUntil;
                    terms="Нулевые пошлины до "+Calendar(w.termsUntil,false);
                }
                else
                {
                    protection[s]=54;protectedUntil[s]=pair.truce;
                    nations[a].attacks[s]=0;
                    danger[s]=Math.Min(18,danger[s]);
                    terms="Охрана переходов усилена до "+Calendar(pair.truce,false);
                }
            }
            else if(outcome==Settlement.Repelled)
            {
                nations[a].lost++;nations[b].won++;
                terms=Atlas.States[b]+" удерживает сектор и условия доступа";
            }
            else terms="Стороны отвели корабли, границы сохранены";
            foreach(int f in new[]{a,b})
            {
                var state=nations[f];state.campaign=0;
                state.regroupUntil=tick+Day*(16+Roll(24));
                state.fatigue=Clamp(state.fatigue+15,0,105);
                state.policy="Восстановление флота";
                var city=sites[w.Depot(f)];
                city.target[Metal]=Math.Max(18,city.Store[Metal]+city.incoming[Metal]);
                city.target[Missile]=city.Store[Missile]+city.incoming[Missile];
            }
            ledger.truces++;
            w.terms=terms+". "+cause;
            pair.reason=terms;
            danger[s]=Math.Max(8,danger[s]-17);
            Note(LandmarkEvent.Ceasefire,a,b,s,w.Sides+" · мир, "+Atlas.Names[s]+". "+w.terms,w.id);
        }
    }
}
