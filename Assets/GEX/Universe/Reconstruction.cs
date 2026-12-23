using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public int ReplacementValue(Station s)
        {
            int value=0;
            foreach(var part in s.Plan.build)value+=part.count*ticker[part.good];
            return value;
        }
        // External freight containers which have already been sold are on the
        // detached loading berths. Incoming freight can still land at the recovery
        // depot. Everything else in a destroyed plant is physically written off.
        void StrikeSite(Station s,int damage,War w)
        {
            if(s.Project || damage<=0 || s.kind==Site.City)return;
            s.integrity=Math.Max(0,s.integrity-damage);
            s.struck=tick;
            s.damageWar=w?.id??0;
            ledger.bombardments++;
            if(s.integrity>0)
            {
                s.target[Frame]=Math.Max(s.target[Frame],1);
                s.target[Cell]=Math.Max(s.target[Cell],3);
                return;
            }
            if(s.orderLeft>0)
            {
                foreach(var part in Plans.For(s.order).parts)s.outgoing[part.good]-=part.count;
                s.orderLeft=0;
            }
            Array.Clear(s.lines,0,s.lines.Length);
            int value=ReplacementValue(s),stores=0;
            for(int g=0;g<Count;g++)
            {
                int lost=s.Free(g);
                if(lost<=0)continue;
                ledger.storesDestroyed[g]+=lost;ledger.losses[g]+=lost;
                stores+=ticker[g]*lost;s.stock[g]-=lost;
            }
            ledger.plantLost+=stores+value;
            ledger.ruins++;
            // Secure the wreck, clear each former module and bring heavy
            // handling equipment in. A slipway occupies far more space than a farm.
            int size=s.Plan.fee/2600;
            s.downSince=tick;s.rebuildAt=tick+Day*(1+size)+s.Plan.seconds*4;
            s.rebuildLeft=9*s.Plan.seconds;
            if(w!=null)
            {
                if(s.owner==w.attacker)w.plantsA++;else if(s.owner==w.defender)w.plantsB++;
                w.industryDamage+=value+stores;
            }
            if(s.owner!=Player)
            {
                var country=nations[s.owner];
                country.ruins++;country.fatigue=Math.Min(110,country.fatigue+3);
                country.economicDamage+=stores+value;
                if(s.kind==Site.Yard)country.shipwright=tick+Day*16;
                else if(s.Plan.lines.Length>0)NeedSupply(country,s.Plan.lines[0].product,-1,4);
                else if(PumpKind(s))NeedSupply(country,Fuel,-1,3);
            }
            Short(s,-1);
            string label=s.name+" · разрушена станция. Потеря склада и замена конструкций по рынку · "+(value+stores)+" кр.";
            Note(LandmarkEvent.Outage,s.owner==Player?-1:s.owner,w?.Other(s.owner)??-1,s.sector,label,w?.id??0,s.id);
            if(s.manager>=0)people[s.manager].Remember("Эвакуация персонала · "+s.name);
            boardTick=-1;
        }
        static bool PumpKind(Station s)=>s.kind==Site.Depot || s.kind==Site.Port || s.kind==Site.FuelWorks;

        void OperatingTargets(Station s)
        {
            SetTargets(s);
            for(int g=0;g<Count;g++)
                if(s.incoming[g]>0)s.target[g]=Math.Max(s.target[g],s.stock[g]+s.incoming[g]);
        }

        // Even a surviving plant needs real hull sections and energy to recover capacity.
        void Patch(Station s)
        {
            if(s.Project || tick<s.struck+Day/2 || s.Free(Frame)<1 || s.Free(Cell)<3)return;
            s.stock[Frame]--;s.stock[Cell]-=3;
            ledger.used[Frame]++;ledger.used[Cell]+=3;
            s.integrity=Math.Min(100,s.integrity+35);
            if(s.integrity==100)OperatingTargets(s);
        }

        void FundRestoration(Station s)
        {
            int escrow=BuildReserve(s.kind);
            s.procurement=escrow;reserved[s.owner]+=escrow;
            s.rebuilding=true;s.paused=false;
            for(int g=0;g<Count;g++)s.target[g]=s.stock[g]+s.incoming[g];
            foreach(var p in s.Plan.build)s.target[p.good]=Math.Max(s.target[p.good],s.outgoing[p.good]+p.count);
            Short(s,Missing(s,s.Plan.build));
            boardTick=-1;
        }
        public bool RestoreSite(int site)
        {
            if((uint)site>=sites.Count || sites[site].owner!=Player)return Say("Это чужой объект");
            var s=sites[site];
            if(!s.Ruin || s.rebuilding)return Say("Восстановление уже не требуется");
            if(tick<s.rebuildAt)return Say("Расчистка до "+Calendar(s.rebuildAt));
            if(Cash<BuildReserve(s.kind))return Say("Нужен резерв на запчасти");
            FundRestoration(s);
            return Say("Восстановление · "+s.name,true);
        }
        void Rebuild(Station s)
        {
            ledger.shiftsLost++;
            if(s.kind==Site.Yard){ledger.blockedYards++;if(s.owner!=Player)nations[s.owner].idleYards++;}
            else if(s.owner!=Player && s.Plan.lines.Length>0){nations[s.owner].stopped++;nations[s.owner].factoryTicks++;}
            if(!s.rebuilding)
            {
                if(s.owner==Player || tick<s.rebuildAt || tick%60!=s.id%60)return;
                // Do not feed replacement materials straight into a hostile strike wing.
                if(AtRisk(s.owner,s.sector) && tick<s.rebuildAt+4*Day)return;
                if(Available(s.owner)<BuildReserve(s.kind))return;
                FundRestoration(s);
            }
            Short(s,Missing(s,s.Plan.build));
            if(s.paused || s.shortage>=0 || s.builder<0)return;
            var builder=ships[s.builder];
            if(builder.task!=Activity.Assemble || builder.goal!=s.id || builder.dock!=s.id)return;
            if(s.rebuildLeft>1){s.rebuildLeft--;return;}
            Spend(s,s.Plan.build,ledger.construction);
            reserved[s.owner]-=s.procurement;s.procurement=0;
            s.rebuildLeft=0;s.integrity=100;s.rebuilding=false;
            PayCaptain(builder,120);Finish(builder);s.builder=-1;
            ledger.rebuilt++;ledger.rebuildingTime+=tick-s.downSince;
            ledger.recoveredCapacity+=ReplacementValue(s);
            if(s.owner!=Player)nations[s.owner].restored++;
            OperatingTargets(s);Short(s,-1);
            if(s.Ordered)Short(s,Missing(s,Plans.For(s.order).parts));
            string label=s.name+" · производство восстановлено. Простой "+((tick-s.downSince)*10L/Day/10f).ToString("0.0",
                System.Globalization.CultureInfo.InvariantCulture)+" сут.";
            Note(LandmarkEvent.Rebuilt,s.owner==Player?-1:s.owner,-1,s.sector,label,s.damageWar,s.id);
            boardTick=-1;
        }
    }
}
