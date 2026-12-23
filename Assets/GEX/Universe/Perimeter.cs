using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        void CheckPerimeter()
        {
            CheckSamples();
            bool changed=false;
            for(int i=relays.Count-1;i>=0;i--)
            {
                var r=relays[i];
                if(r.expires>tick && rulers[r.sector]!=r.owner)continue;
                relays.RemoveAt(i);ledger.relaysExpired++;changed=true;
            }
            if(changed)ResetVisibility();
            for(int i=hazards.Count-1;i>=0;i--)
            {
                var c=hazards[i];var pair=Pair(c.owner,c.victim);
                if(c.expires<=tick || pair.truce>tick || pair.alliance || c.war!=0 && !Armed(c))
                {hazards.RemoveAt(i);ledger.disarmed++;continue;}
                if(c.war==0 && pair.war>0)c.war=pair.war;
            }
        }

        void StandDownCordon(War w)
        {
            for(int i=hazards.Count-1;i>=0;i--)
            {
                var c=hazards[i];
                if(c.owner!=w.attacker && c.owner!=w.defender || c.victim!=w.Other(c.owner))continue;
                hazards.RemoveAt(i);ledger.disarmed++;
            }
        }

        int ScanTransponders(int sector,Place pos,int range)
        {
            int signals=0;
            foreach(var r in satellites)if(bands[r.band].sector==sector && (r.seen&(1<<Player))==0 && Length2(r.pos-pos)<range*range)
            {r.seen|=1<<Player;signals++;}
            foreach(var r in relays)if(r.sector==sector && (r.seen&(1<<Player))==0 && Length2(r.pos-pos)<range*range)
            {r.seen|=1<<Player;signals++;}
            foreach(var c in hazards)if(c.to==sector && !c.Known(Player) && Length2(c.pos-pos)<range*range)
            {c.seen|=1<<Player;signals++;}
            return signals;
        }

        void Warn(Cordon c,int owner)
        {
            c.seen|=1<<owner;
            networks[owner].avoid[c.to]=tick+Day*2;
            networks[owner].reports++;
        }

        void Sweep(Vessel v,Person p)
        {
            if(v.owner==Player)return;
            int local=v.sector;
            int skill=Proficiency(p,Discipline.Command);
            for(int i=hazards.Count-1;i>=0;i--)
            {
                var c=hazards[i];
                if(c.to!=local || v.owner!=c.victim && rulers[local]!=v.owner || c.owner==v.owner)continue;
                if(!c.Known(v.owner) && Roll(1000)>7+skill/3)continue;
                Warn(c,v.owner);
                if(Roll(100)<35+skill/2)RemoveCordon(c,i,v.owner,v.CallSign);
                return;
            }
            if(rulers[local]!=v.owner)return;
            for(int i=relays.Count-1;i>=0;i--)
            {
                var r=relays[i];
                if(r.sector!=local || r.owner==v.owner || tick-r.placed<Day || Roll(1800)>3+skill/10)continue;
                var t=Pair(v.owner,r.owner);
                t.conflict++;t.value=Math.Max(-89,t.value-3);
                relays.RemoveAt(i);ledger.relaysDiscovered++;networks[v.owner].hidden++;
                ResetVisibility();
                p.Remember("Чужой зонд · "+Atlas.Names[local]);
                return;
            }
        }
        void RemoveCordon(Cordon c,int index,int by,string ship)
        {
            hazards.RemoveAt(index);ledger.swept++;networks[by].intercepted++;
            var t=Pair(by,c.owner);
            if(t!=null && t.war==0)
            {
                t.value=Math.Max(-89,t.value-8);
                t.conflict+=2;
            }
            Note(LandmarkEvent.Sweep,by,c.owner,c.to,ship+" · переход очищен · "+c.Lane,c.war,c.id,false);
        }

        void CrossCordon(Vessel v,int from)
        {
            if(hazards.Count==0 || v.id==personalShip || v.Plan.duty==Duty.Escort || v.owner==Player || v.load<=0)return;
            for(int i=hazards.Count-1;i>=0;i--)
            {
                var c=hazards[i];
                if(c.to!=v.sector || c.from!=from || c.victim!=v.owner || c.expires<=tick)continue;
                var t=Pair(c.owner,c.victim);
                if(t.war==0)continue;
                if(c.war==0)c.war=t.war;
                if(!Armed(c))continue;
                int value=v.load*ticker[v.goods];
                if(value<RichLoad && c.expires-tick>Day)continue;
                var p=people[v.captain];
                int sense=(v.formed?54:0)+Proficiency(p,Discipline.Navigation)/6+(c.Known(v.owner)?46:0);
                if(Roll(100)<sense)
                {
                    Warn(c,v.owner);
                    if(v.formed)RemoveCordon(c,i,v.owner,ships[v.wing-1].CallSign);
                    else
                    {
                        v.wait+=3;p.carefulUntil=tick+Day;p.hitSector=v.sector;
                        p.Remember("Сигнал у перехода · изменение курса");
                    }
                    return;
                }
                var w=wars[t.war-1];
                Warn(c,v.owner);
                hazards.RemoveAt(i);ledger.detonations++;networks[c.owner].confirmed++;
                int damage=Math.Max(8,67+Roll(68)-v.fittings[Shield]*16-(v.formed?23:0));
                v.wait+=5;v.nextIncident=tick+60;
                p.hitSector=v.sector;p.carefulUntil=tick+Day*4;
                string manifest=Name[v.goods]+" × "+v.load;
                HitHull(v,damage,w,LossCause.Mine);
                if(!v.Active)ledger.mineLosses++;
                Note(LandmarkEvent.Ambush,c.owner,v.owner,v.sector,Atlas.States[c.owner]+" · сработала мина у перехода «"+
                    c.Lane+"». "+v.CallSign+" · "+manifest+" · "+(v.Active?"корпус "+v.health+"%":"потерян"),w.id,c.id);
                return;
            }
        }

        void VerifyPerimeter()
        {
            VerifyProspecting();
            Require(hazards!=null && ledger.relaysPlaced==relays.Count+ledger.relaysDiscovered+ledger.relaysExpired &&
                ledger.minefields==hazards.Count+ledger.swept+ledger.detonations+ledger.disarmed &&
                ledger.mineLosses<=ledger.detonations && ledger.covert<=ledger.minefields,"sensor and hazard ledger");
            foreach(var r in relays)
                Require((uint)r.owner<Atlas.Nations && Atlas.Distance(r.from,r.sector)==1 && r.placed<=tick &&
                    (uint)r.craft<ships.Count && r.expires>r.placed && (r.pos-Marker(r.sector,r.from)).Length<=116,"remote listener");
            foreach(var c in hazards)
                Require((uint)c.owner<Atlas.Nations && (uint)c.victim<Atlas.Nations && c.victim!=c.owner &&
                    Atlas.Distance(c.from,c.to)==1 && c.placed<=tick && c.war>=0 && c.war<=wars.Count &&
                    (c.war==0 || Armed(c)) && (c.pos-Marker(c.to,c.from)).Length<=116,"cordon placement");
            foreach(var v in ActiveShips)if(v.payload!=0 || v.task==Activity.KitOut || Seeding(v))
            {
                bool geo=v.payload==3;
                bool lens=geo && (uint)v.prospect<bands.Count && bands[v.prospect].sector==v.watchTo &&
                    (v.Plan.duty==Duty.Oil || v.Plan.duty==Duty.Ore || v.Plan.duty==Duty.Gas);
                bool military=(v.payload==1 || v.payload==2) && v.Plan.duty==Duty.Escort &&
                    (uint)v.watched<Atlas.Nations && Atlas.Distance(v.watchFrom,v.watchTo)==1;
                Activity delivery=geo?Activity.Geoscan:v.payload==1?Activity.Relay:Activity.Minefield;
                Require(v.owner!=Player && v.captain>=0 && v.campaign==0 && (lens || military) &&
                    (v.task==Activity.KitOut || v.task==delivery && v.goal==v.watchTo) && (uint)v.goal<sites.Count,
                    "survey order");
                if(Seeding(v))Require(v.fittings[Survey]>=1 && (v.payload!=2 || v.fittings[Missile]>=2),"physical payload");
            }
        }
    }
}
