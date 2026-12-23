using System;
using System.Collections.Generic;

namespace Gex.Universe
{
    [Serializable]
    public sealed class Deposit
    {
        public int id, sector, good, reserve, capacity, claimed;
        public int band, grade, cycle, respawnAt, spotted, radius;
        public int Free=>reserve-claimed;
        public bool Known(int owner)=>reserve>0 && (spotted&(1<<owner))!=0;
        public Place pos;
    }

    [Serializable]
    public sealed class Station
    {
        public int id, sector, owner, manager=-1, plot=-1;
        public string name;
        public Site kind;
        public Place pos;
        public int[] stock=new int[Goods.Count], target=new int[Goods.Count], incoming=new int[Goods.Count],
            outgoing=new int[Goods.Count], buildStock=new int[Goods.Count], lines=new int[4];
        public int[] cycles=new int[4];
        public int buildLeft, builder=-1, created, commissioned;
        public int hub, arm, access, dailyLimit, booked, governor, linkedUnits;
        public bool isolated;
        public int condition=85, residents, workers, shortage=-1, shortageSince, orders, homeCount;
        public long balance, turnover;
        public int procurement;
        public int orderOwner=-1, orderLeft, orderTime;
        public Hull order;
        public Estimate forecast=new Estimate();
        public int lastBlocked;
        public int integrity=100, struck, damageWar, rebuildLeft, rebuildAt, downSince;
        public bool rebuilding;
        public bool Ruin=>rebuildLeft>0;
        public bool Project=>Building || Ruin;
        public bool paused;
        public bool Building => buildLeft>0;
        public bool Ordered => orderOwner>=0;
        public FacilityPlan Plan => Plans.For(kind);
        public int[] Store => Building ? buildStock : stock;
        public int Free(int g) => Store[g]-outgoing[g];
        public int Need(int g) => Math.Max(0,target[g]-Store[g]-incoming[g]);
        public int Projected(int g) => Free(g)+incoming[g];
    }

    public enum Activity { Idle, ToPickup, Deliver, ToField, Extract, ToBuild, Assemble, Ferry,
        Patrol, Returning, Standby, Refitting, Wreck, Embark, Refuel, Scout, Mobilize, Deploy, Defend, Escort, Service, Decommission, KitOut, Relay, Minefield, Geoscan }
    [Serializable]
    public sealed class Vessel
    {
        public int id, owner, sector, captain=-1, home, dock=-1, goal=-1, pickup=-1, field=-1;
        public Hull hull;
        public Activity task;
        public Place pos, last, facing;
        public int goods=-1, load, quantity, pay, cost, wait, progress, launches, built, miles, trips;
        public int passenger=-1, health=100, nextIncident, inspectAt, restrictGood=-1, restrictSector=-1;
        // Equivalent metres since construction. Structural wear survives a refit.
        public int damageTaken, services, priorWear;
        public long lastService;
        public long Wear => miles+800L*launches+900L*trips+4500L*damageTaken+priorWear;
        public int Interval => 2450000+Radius*48000+(id*47%13)*31000;
        public long ServiceDue => lastService+Interval;
        public long ServiceLife => (5+Radius/9)*((long)Interval);
        public int WearPercent => (int)Math.Min(999,(Wear-lastService)*100/Interval);
        public Estimate forecast=new Estimate();
        public int group, runFor, stage;
        public int watchFrom, watchTo, watched, reportChance, payload;
        public int funded, raid, destroyedAt, lostTo, lostGoods=-1, lostUnits;
        public string rationale;
        public int prospect=-1;
        public int campaign, tourEnd, lastShot, shotAt, wing, escorted, meeting, joinedAt, formationY;
        [NonSerialized]public int movedAt;
        public bool formed;
        public float sweepHeight;
        // Whole units held in the drive, denominated in Plan.energy. spentRange stores the fractional use.
        public int fuel;
        public float spentRange;
        // A positive berth refers to station+1, a negative one to -(deposit+1).
        public int berth, yielding, pace;
        public Itinerary route=new Itinerary();
        public int rail, blockedRail, sweep;
        public bool riding;
        public float laneT, meterStart, meterEnd;
        public Place Sample(float fraction)
        {
            if(sweep==0)return last+(pos-last)*fraction;
            float m=meterStart+(meterEnd-meterStart)*fraction;
            return GreatRing.Point(sector,GreatRing.Parameter(sector,m,sweep),sweep)+new Place(0,sweepHeight,0);
        }
        public Place anchor;
        public int Radius=>hull switch
        {
            Hull.Carrier=>38,
            Hull.Heavy or Hull.Builder or Hull.Destroyer=>27,
            Hull.Freighter or Hull.Liner or Hull.Corvette=>16,
            _=>9
        };
        public float Range=>Math.Max(0,fuel*Plan.rangePerUnit-spentRange);
        public int Fill=>fuel==0?0:Math.Max(1,World.Percent((int)Range,Plan.tank*Plan.rangePerUnit));
        public int[] fittings=new int[Goods.Count];
        public bool hold;
        public int rendezvous; // Dock ID plus one while a return order is outstanding.
        public long profit;
        public ShipPlan Plan => Plans.For(hull);
        public bool Active => task!=Activity.Wreck;
        public string Serial => Plan.size+"-"+(id+1).ToString("000");
        public string CallSign => Atlas.States[owner]+" · "+Serial;
    }

    public enum Profession { Local, Captain, Director, Technician, Delegate, Recruit }
    public enum Intention { Home, Study, Rest, Profit, Aid, Security, Family, Career, Travel, Supply, Recover }
    [Serializable]
    public sealed class Person
    {
        public int id, race, faction, age, origin, home, station, ship=-1, post=-1;
        public int employee, navigation, commerce, engineering, command;
        public int family, kin=-1, friend=-1, trust, relation, skill, courage, empathy, ambition, fatigue, wealth;
        public int influence, jobs, lastMove, nextChoice, preferred=-1, vote, portrait;
        public bool followed;
        public int carefulUntil, hitSector;
        public int reservation, openBoarding; // Carrier ID + 1 and time open to scheduled liners.
        public string name, memory, previous;
        public Profession job;
        public Intention plan;
        public void Remember(string text)
        {
            if (memory==text) return;
            previous=memory;
            memory=text;
        }
    }

    [Serializable]
    public sealed class Treaty
    {
        public int a,b, value, flow, net, conflict, supply, talks, support, votes, lastDecision, dispute;
        public int[] positions=new int[6];
        public int war, truce, freeUntil, rightsUntil, licensedSide=-1, licenseSector=-1, licenseGood=-1;
        public int legacy;
        public int balance, trade, incidents, strainA, strainB, claimsAt, lastTalks, settlement;
        public bool alliance;
        public string reason;
        public string Status => war>0 ? "Война" : value<=-55 ? "Конфликт" : value<=-28 ? "Эмбарго" :
            value<0 ? "Трения" : value<30 ? "Нейтралитет" : value<60 ? "Договор" : "Союз";
    }

    [Serializable]
    public sealed class Chronicle
    {
        public int tick, sector, person=-1, station=-1, kind;
        public string text;
    }

    [Serializable]
    public sealed class Contract
    {
        // A signed order is a claim against both a real warehouse and the buyer's cash.
        public int site, good, quantity, remaining, until, funded;
        public int[] prices;
        public int Payment(int amount)
        {
            int sum=0;
            for(int i=0;i<Math.Min(amount,remaining);i++)sum+=prices[quantity-remaining+i];
            return sum;
        }
        public int Outstanding=>Payment(remaining);
    }

    [Serializable]
    public sealed class Accounts
    {
        // Units introduced, transformed and removed since the founding snapshot.
        public long[] opening=new long[Goods.Count], extracted=new long[Goods.Count], made=new long[Goods.Count],
            processed=new long[Goods.Count], used=new long[Goods.Count], installed=new long[Goods.Count],
            construction=new long[Goods.Count], losses=new long[Goods.Count], delivered=new long[Goods.Count];
        public long money, transitPaid, dispensed, pumpIncome, charged, chargeIncome, powered;
        public int tolls, licensedOre, safeTransits, charges, battles, wrecks, offensives, annexations, truces, deploymentsToFront, rearm, defensePacts;
        public int convoys, defended, failedLinks, escortedHops, convoyRails, guardsReturned, alliedGuards, guardRequests;
        // retirements includes hull losses. Recovered hardware is an internal transfer.
        public int overhauls, repairs, reclaimed, dismantled, delayedService;
        public int civilians, patrolLosses, combatLosses, goodsLost, barred, bombardments, raids, diversions;
        public int ruins, rebuilt, reliefLoads, reliefMines, borrowedYards, shiftsLost, blockedYards;
        public long cargoLost, plantLost, rebuildingTime, lostAssets, recoveredCapacity;
        public int[] casualties=new int[7], cargoDestroyed=new int[Goods.Count], storesDestroyed=new int[Goods.Count];
        public long serviceRevenue;
        public int fills, dryTanks, sidesteps, yields, gateHolds;
        public int discoveries, exhausted, relocated, deployments, prospects;
        public int spectrometers, deactivated, newSamples, renewals;
        public int plotted, detours, risks, direct, recharted, railForward, railBack, railFallback, hostileRuns;
        public long wages, staffTransfers, internalCargo, devolved;
        public int expansions, ministerOrders;
        public int relaysPlaced, relaysDiscovered, relaysExpired, minefields, covert, detonations, swept, disarmed, mineLosses;
        public int promotions, resignations, missedPayroll;
        public int voyages, batches, commissions, launches, retirements, migrations, ballots, incidents, fulfilled, hires, charters;
    }

    [Serializable]
    public sealed partial class World
    {
        public const int Format=6, Day=600, Samples=36;
        public int version=Format, tick, random, seed, sampleCount, sampleIndex, storm=-1, surge=-1;
        public List<Station> sites=new List<Station>();
        public List<Vessel> ships=new List<Vessel>();
        public List<Person> people=new List<Person>();
        public List<Deposit> fields=new List<Deposit>();
        public List<ResourceBand> bands=new List<ResourceBand>();
        public List<Beacon> beacons=new List<Beacon>();
        public int[] sunlight=new int[Atlas.Count];
        public int chartRevision, nextScan, nextBeacon, surveyRack;
        public List<Treaty> treaties=new List<Treaty>();
        public List<Chronicle> events=new List<Chronicle>();
        public List<Contract> jobs=new List<Contract>();
        public long[] bank=new long[Atlas.Nations+1], reserved=new long[Atlas.Nations+1];
        public long[] clearing=new long[Atlas.Nations];
        public int[] standing=new int[Atlas.Nations], danger=new int[Atlas.Count], protection=new int[Atlas.Count];
        public int[] cargo=new int[Goods.Count], prices=new int[Goods.Count*Samples], ticker=new int[Goods.Count];
        public long[] tradedValue=new long[Goods.Count], tradedUnits=new long[Goods.Count];
        public int[] delegation=new int[Atlas.Nations*3];
        public int dock=-1, personalShip, mined, extractedField=-1, aidTime, mineTime;
        public int charter, pickupDeadline, fareHeld, grantHeld;
        public int[] locker => Flagship.fittings;
        public Accounts ledger=new Accounts();
        [NonSerialized] public string message;
        [NonSerialized] Treaty[,] pairs;
        public const int Player=Atlas.Player;
        public Vessel Flagship => ships[personalShip];
        public long Cash => Available(Player);
        public int Capacity => Flagship.Plan.space;
        public int Room => Capacity-Goods.Space(cargo);
        public int Date => 1+tick/Day;
        public string TimeOfDay => (tick%Day*24/Day).ToString("00")+":"+(tick%Day*1440/Day%60).ToString("00");
        public long Available(int owner) => bank[owner]-reserved[owner];
        public static int Clamp(int v,int lo,int hi) => v<lo ? lo : v>hi ? hi : v;
        public static int Percent(int current,int maximum) => maximum==0 ? 0 : Clamp(100*current/maximum,0,100);
        int Roll(int n)
        {
            // Save the state, not just the seed. No platform or frame-time dependent randomness.
            uint x=unchecked((uint)random);
            x^=x<<13; x^=x>>17; x^=x<<5;
            random=unchecked((int)x);
            return (int)(x%(uint)n);
        }
        public Treaty Pair(int a,int b)
        {
            if (a==b || a==Player || b==Player) return null;
            if (pairs==null)
            {
                pairs=new Treaty[Atlas.Nations,Atlas.Nations];
                foreach (var t in treaties) pairs[t.a,t.b]=pairs[t.b,t.a]=t;
            }
            return pairs[a,b];
        }
        public int Affinity(int a,int b) => a==b ? 100 : a==Player ? standing[b] : b==Player ? standing[a] : Pair(a,b).value;
        public bool Allowed(int a,int b,int g)
        {
            if(a==b || Goods.Vital(g))return true;
            if(a==Player || b==Player)return Affinity(a,b)>-28;
            var treaty=Pair(a,b);
            return treaty.war==0 && (treaty.value>-28 || treaty.freeUntil>tick);
        }
        void Transfer(int from,int to,int credits)
        {
            if (credits<0 || (from!=to && Available(from)<credits)) throw new InvalidOperationException("Insufficient unreserved funds");
            bank[from]-=credits; bank[to]+=credits;
        }
        bool Say(string text,bool success=false) { message=text; return success; }
        void News(string text,int sector,int station=-1,int person=-1,int kind=0)
        {
            if (events.Count>=96) events.RemoveAt(0);
            events.Add(new Chronicle { tick=tick, text=text, sector=sector, person=person, station=station,kind=kind });
        }
        public int HomeCity(int sector)
        {
            foreach (var s in sites) if (s.sector==sector && s.kind==Site.City && !s.Building) return s.id;
            return sector;
        }
        public int Location(Person person) => person.ship>=0 ? ships[person.ship].sector : sites[person.station].sector;
    }
}
