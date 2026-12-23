using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    [Serializable]
    public sealed class Expedition
    {
        public int id, war, aggressor, victim, site, good=-1, begin, end, until, firstShot, interruptions, losses;
        public int attackers, defenders, damage, hits, sorties;
        public int gate, strikeAt, evidence, chance, resource, sourceUntil, forecastAt, intercepted, cargoSeen;
        public bool windowMet, observed, verified;
        public int gateForecast, corridorTrips;
        public string objective, outcome;
    }

    public sealed partial class World
    {
        public List<Expedition> raiders=new List<Expedition>();
        [NonSerialized] List<Vessel> strikers,screen;

        public Expedition Raid(War war,int actor)
        {
            if(war==null)return null;
            int id=war.attacker==actor?war.raidA:war.raidB;
            return id==0?null:raiders[id-1];
        }
        public bool AtRisk(int f,int sector)
        {
            var war=CurrentWar(f);
            if(war==null)return false;
            var raid=Raid(war,war.Other(f));
            return raid!=null && sites[raid.site].sector==sector && raid.firstShot>0;
        }
        public string OperationName(Vessel v)
        {
            var r=raiders[v.raid-1];
            return (v.owner==r.aggressor?"Налёт · ":"Защита объекта · ")+sites[r.site].name+". "+r.objective;
        }

        // Parts which currently hold up hulls are more useful targets than high
        // book values. Include the suppliers of the missing component in that score.
        static void TraceDemand(int[] score,int g,int weight,int depth)
        {
            if(score[g]>=weight || depth>4)return;
            score[g]=weight;
            int source=Plans.Source(g);
            if(source<0)return;
            foreach(var r in Plans.Sites[source].lines)if(r.product==g)
                foreach(var part in r.inputs)TraceDemand(score,part.good,weight*7/10,depth+1);
        }

        void PlanRaid(War w,int actor)
        {
            int victim=w.Other(actor);
            bool offense=actor==w.attacker;
            var cabinet=nations[actor];
            int delay=tick+Day*(4+Roll(5));
            if(offense)w.nextRaidA=delay;else w.nextRaidB=delay;
            if(cabinet.strengthByRole[(int)Duty.Escort]<4 || cabinet.fatigue>74 ||
                Available(actor)<65000 || cabinet.readiness<35)return;
            int outlook=Momentum(w,actor);
            int appetite=42+cabinet.resolve/3+cabinet.commerce/4-cabinet.caution/5+(outlook-450)/35;
            if(w.claim==Claim.Trade || w.claim==Claim.Security)appetite+=13;
            if(Roll(100)>appetite)return;
            int[] weight=new int[Count],available=new int[Count];
            // Enumerate public bids. Unpublished yard orders, warehouse slots,
            // the enemy's priority list and unobserved manifests are private.
            foreach(int g in new[]{Engine,Frame,Shield,Logic,Fuel,Cell,Gun,Missile,Metal})
                TraceDemand(weight,g,27+Clamp((ticker[g]-Price[g])*28/Price[g],0,28),0);
            int yards=0;
            foreach(var s in sites)
            {
                if(s.owner!=victim || s.Project || s.paused)continue;
                foreach(var line in s.Plan.lines)available[line.product]++;
                if(s.kind==Site.Yard)yards++;
                if(s.kind==Site.City)continue;
                for(int g=0;g<Count;g++)
                {
                    if(s.target[g]<=0 || Demand(s,g)<=0)continue;
                    int urgency=Bid(s,g,actor)*100/Price[g];
                    if(urgency<95)continue;
                    TraceDemand(weight,g,Clamp(urgency-54+(s.kind==Site.Yard?32:0),34,134),0);
                }
            }
            var entries=new Flow[Atlas.Count];
            int[] intel=new int[Atlas.Count];
            foreach(var f in channels)
            {
                if(f.observer!=actor || f.actor!=victim || f.cargo<0 || !Tracking(f))continue;
                int signal=Relevance(f,tick+Window*2);
                if(signal<=0)continue;
                if(f.unitPrice>=f.recentPrice || f.valuable>=6)
                    TraceDemand(weight,f.cargo,Clamp(50+signal/8,50,123),0);
                if(signal<=intel[f.to])continue;
                intel[f.to]=signal;entries[f.to]=f;
            }
            int best=0;
            var r=new Expedition {id=raiders.Count+1,war=w.id,aggressor=actor,victim=victim,site=-1,
                begin=tick,until=tick+Day*2};
            foreach(var s in sites)
            {
                if(s.owner!=victim || s.Project || s.paused || s.kind==Site.City ||
                    s.struck>0 && tick-s.struck<Day*12 || s.downSince>0 && tick-s.downSince<Day*35)continue;
                int distance=Atlas.Distance(sites[w.Depot(actor)].sector,s.sector);
                if(distance>5)continue;
                int benefit=0,good=-1;
                if(s.kind==Site.Yard)benefit=57+39/Math.Max(1,yards);
                foreach(var line in s.Plan.lines)
                {
                    int g=line.product;
                    if(weight[g]<=0)continue;
                    int bottleneck=weight[g]+53/Math.Max(1,available[g]);
                    if(bottleneck>benefit){benefit=bottleneck;good=g;}
                }
                if(s.kind==Site.Depot){benefit=weight[Fuel]+17;good=Fuel;}
                var watch=entries[s.sector];
                if(watch!=null && s.kind==Site.Port){benefit=46;good=watch.cargo;}
                if(benefit<=0)continue;
                int evidence=watch==null?0:Math.Min(76,intel[s.sector]/6)+(watch.nextPort==s.id?29:0);
                int rank=benefit+Roll(39)+evidence+Math.Min(26,s.integrity/4)-6*distance-protection[s.sector]/3-
                    (IsCapital(s.sector)?31:0)+(s.sector==w.sector?25:0);
                if(rank<=best)continue;
                best=rank;r.site=s.id;r.good=good;
            }
            if(r.site<0)return;
            var target=sites[r.site];
            var lead=entries[target.sector];
            r.objective=r.good<0?"Остановить сборку кораблей на верфи.":
                "Нарушить снабжение · "+Name[r.good]+". Действующих линий противника · "+available[r.good]+".";
            if(lead!=null)TimeStrike(r,lead,w);
            raiders.Add(r);ledger.raids++;
            if(offense)w.raidA=r.id;else w.raidB=r.id;
            Note(LandmarkEvent.Raid,actor,victim,target.sector,Atlas.States[actor]+" · задача эскадры у «"+target.name+
                "». "+r.objective,w.id,r.id);
        }

        void TimeStrike(Expedition r,Flow f,War w)
        {
            int approach=30+17*Atlas.Distance(sites[w.Depot(r.aggressor)].sector,f.to);
            int first=(tick+approach+Window-1)/Window;
            int best=int.MinValue;
            r.gate=f.from+1;r.resource=f.cargo+1;r.sourceUntil=f.coverage;
            r.evidence=f.loads;r.forecastAt=tick;r.observed=true;
            r.gateForecast=f.predicted;
            for(int i=0;i<Slots;i++)
            {
                int slot=(first+i)%Slots;
                int lead=first+i-tick/Window;
                // Farther windows rely more on earlier visits at that time
                // of day. The two-hour estimate is strongest on short notice.
                int history=(f.found[slot]+1)*1000/(f.windows[slot]+5);
                int chance=(history*lead+2*f.predicted)/(lead+2);
                int score=chance-i*11;
                if(score<=best)continue;
                best=score;r.chance=chance;r.strikeAt=(first+i)*Window;
            }
            r.until=r.strikeAt+Day+Window*3;
            r.objective+=" По наблюдениям «"+f.Lane+"» · "+Name[f.cargo]+", окно "+Calendar(r.strikeAt)+".";
            var n=networks[r.aggressor];
            n.lastDecision=tick;n.advice="Эскадра · "+f.Lane+" · "+r.chance/10+"%";
            n.changes++;
        }

        int AllocateWing(War w,Vessel v,int available)
        {
            var attack=Raid(w,v.owner);
            var defend=Raid(w,w.Other(v.owner));
            if(attack==null && defend==null)return 0;
            int offense=0,defense=0;
            foreach(var other in ActiveShips)
            {
                if(other.owner!=v.owner || other.raid==0)continue;
                if(attack!=null && other.raid==attack.id)offense++;
                if(defend!=null && other.raid==defend.id)defense++;
            }
            var p=people[v.captain];
            if(defend!=null && defend.firstShot>0 && defense<(available>=8?2:1) &&
                (attack==null || p.empathy>=p.ambition || offense>0))return defend.id;
            if(attack!=null && tick+125>=attack.strikeAt && offense<(available>=8?2:1) && p.courage+v.fittings[Turret]*6+Roll(60)>54)
            {
                attack.sorties++;return attack.id;
            }
            return 0;
        }

        void StopRaid(War w,Expedition r,string outcome)
        {
            r.end=tick;r.outcome=outcome;
            if(r.aggressor==w.attacker)w.raidA=0;else w.raidB=0;
            foreach(var v in ActiveShips)if(v.raid==r.id)Withdraw(v);
        }
        void RecallRaids(War w)
        {
            var a=Raid(w,w.attacker);var b=Raid(w,w.defender);
            if(a!=null)StopRaid(w,a,"Заключён мир");
            if(b!=null)StopRaid(w,b,"Заключён мир");
        }
        void AdvanceRaids(War w)
        {
            void Review(int side,int next)
            {
                var r=Raid(w,side);
                if(r!=null)ResolveRaid(w,r);
                else if(tick>=next && tick-w.start>=Day)PlanRaid(w,side);
            }
            Review(w.attacker,w.nextRaidA);
            Review(w.defender,w.nextRaidB);
        }

        // A strike group must reach the actual facility and survive the defenders.
        // Fire spent on an arriving freighter cannot also damage the station.
        void ResolveRaid(War w,Expedition r)
        {
            var site=sites[r.site];
            if(site.Ruin || tick>=r.until)
            {
                StopRaid(w,r,site.Ruin?"Объект выведен из строя":r.firstShot==0?"Не удалось выйти на позицию":"Время вылета истекло");
                return;
            }
            strikers??=new List<Vessel>();screen??=new List<Vessel>();
            strikers.Clear();screen.Clear();
            foreach(var v in ActiveShips)
            {
                if(v.raid!=r.id || v.task!=Activity.Defend || v.sector!=site.sector || v.fuel<=0)continue;
                if(v.owner==r.aggressor)strikers.Add(v);else screen.Add(v);
                Burn(v,920);
                var p=people[v.captain];
                p.fatigue=Math.Min(100,p.fatigue+4);
            }
            r.attackers=strikers.Count;r.defenders=screen.Count;
            if(strikers.Count==0 || tick<r.strikeAt)return;
            if(r.firstShot==0)
            {
                r.firstShot=tick;
                Note(LandmarkEvent.Raid,r.aggressor,r.victim,site.sector,"Открыт огонь у «"+site.name+
                    "». "+Atlas.States[r.victim]+" перебрасывает прикрытие.",w.id,r.id,false);
            }
            if(screen.Count>0)
            {
                ledger.battles++;Volley(w,screen,strikers);Volley(w,strikers,screen);
                foreach(var v in screen)if(v.health<=0)CombatLoss(w,v);
                foreach(var v in strikers)if(v.health<=0)CombatLoss(w,v);
            }
            danger[site.sector]=Math.Min(90,danger[site.sector]+3);
            int cover=GroupPower(screen);
            foreach(var gunboat in strikers)
            {
                if(!gunboat.Active || site.Ruin || cover>0 && Roll(100)<Math.Min(90,45+cover*2))continue;
                var prey=SelectTransport(gunboat,r,site);
                if(prey!=null && Roll(100)<(prey.load>0?82:59))
                {
                    Interdict(w,r,gunboat,prey);continue;
                }
                int fire=gunboat.fittings[Gun]+gunboat.fittings[Turret];
                if(fire==0 || Roll(100)>=52+people[gunboat.captain].skill/3)continue;
                int missile=ShootMissile(w,gunboat);
                int damage=Math.Max(2,3+fire+missile*6+Roll(6)-protection[site.sector]/18);
                r.damage+=Math.Min(site.integrity,damage);
                gunboat.lastShot=tick;gunboat.shotAt=-site.id-1;r.hits++;
                StrikeSite(site,damage,w);
            }
            if(site.Ruin)StopRaid(w,r,"Объект выведен из строя");
        }

        int ShootMissile(War w,Vessel v)
        {
            if(v.fittings[Launcher]==0 || v.fittings[Missile]==0)return 0;
            v.fittings[Missile]--;ledger.used[Missile]++;w.ammunition++;return 1;
        }
        Vessel SelectTransport(Vessel shooter,Expedition r,Station site)
        {
            Vessel choice=null;int best=-1;
            foreach(var v in ActiveShips)
            {
                if(v.owner!=r.victim || v.sector!=site.sector || v.Plan.duty==Duty.Escort || v.dock>=0 ||
                    v.id==personalShip || v.captain<0 || v.riding || v.nextIncident>tick)continue;
                float distance=(shooter.pos-v.pos).Length;
                if(distance>2950)continue;
                int value=v.goods<0?0:Math.Min(60,v.load*ticker[v.goods]/130);
                int role=v.Plan.duty switch {Duty.Build=>28,Duty.Trade=>18,Duty.Transport=>1,_=>25};
                int guided=r.gate>0 && v.goods+1==r.resource && tick<r.strikeAt+2*Window?40:0;
                int score=role+value+guided+(100-v.health)/2+(v.goods==r.good && v.goods>=0?52:0)+
                    (v.pickup==site.id || v.goal==site.id?26:0)-(v.formed?39:0)-(int)(distance/120);
                if(score>best){best=score;choice=v;}
            }
            return choice;
        }

        void Interdict(War w,Expedition r,Vessel shooter,Vessel prey)
        {
            var p=people[prey.captain];
            if(r.observed && prey.load>0)r.intercepted++;
            if(prey.formed && prey.wing>0 && Roll(100)<75)prey=ships[prey.wing-1];
            int shields=prey.fittings[Shield];
            int power=shooter.fittings[Gun]+shooter.fittings[Turret];
            int salvo=ShootMissile(w,shooter);
            int damage=Math.Max(7,29+power*4+salvo*27+Roll(43)-shields*6);
            shooter.lastShot=tick;shooter.shotAt=prey.id+1;
            prey.nextIncident=tick+60;prey.wait+=6;r.interruptions++;
            p.hitSector=shooter.sector;p.carefulUntil=tick+2*Day;
            p.Remember("Атака эскадры · "+Atlas.Names[prey.sector]+" · меняю маршрут");
            HitHull(prey,damage,w,LossCause.Strike);
            if(!prey.Active)r.losses++;
        }
    }
}
