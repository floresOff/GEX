using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    [Serializable]
    public sealed class Snapshot
    {
        public int tick, stations, deliveries, output, losses, launches, residents;
        public long[] bank=new long[Atlas.Nations];
        public int[] fleet=new int[Atlas.Nations], districts=new int[Atlas.Nations], service=new int[Atlas.Nations];
        public int[] prices=new int[Count], volume=new int[Count], cents=new int[Count];
        public int Hundredths(int good)=>cents!=null && cents.Length==Count && cents[good]>0?cents[good]:100*prices[good];
    }

    public sealed partial class World
    {
        public List<Snapshot> almanac=new List<Snapshot>();
        public long[] dailySales=new long[Count];
        public int[] dailyVolume=new int[Count];

        // At midnight the recorded prices are volume-weighted paid invoices from the
        // preceding day. An empty market retains a labelled quote, never a fictional sale.
        void ChronicleDay()
        {
            var row=new Snapshot {tick=tick,stations=sites.Count,deliveries=ledger.voyages,output=ledger.batches,
                losses=ledger.wrecks,launches=ledger.launches,residents=people.Count};
            Array.Copy(bank,row.bank,Atlas.Nations);
            foreach(var v in ActiveShips)if(v.owner<Atlas.Nations)row.fleet[v.owner]++;
            for(int s=0;s<Atlas.Count;s++)
            {
                row.districts[rulers[s]]++;
                row.service[rulers[s]]+=sites[HomeCity(s)].condition;
            }
            for(int i=0;i<Atlas.Nations;i++)row.service[i]/=Math.Max(1,row.districts[i]);
            for(int g=0;g<Count;g++)
            {
                int n=dailyVolume[g];
                row.volume[g]=n;
                row.prices[g]=n==0?ticker[g]:(int)((dailySales[g]+n/2)/n);
                row.cents[g]=n==0?100*ticker[g]:(int)((dailySales[g]*100+n/2)/n);
                dailySales[g]=dailyVolume[g]=0;
            }
            // One year of daily observations. Keep monthly samples for the preceding years.
            for(int i=almanac.Count-1;i>0;i--)
            {
                int date=almanac[i].tick;
                if(date>=tick-Year)continue;
                if(date%Year%(Day*30)!=0)almanac.RemoveAt(i);
            }
            while(almanac.Count>=700)almanac.RemoveAt(1);
            almanac.Add(row);
        }
        void VerifyAlmanac()
        {
            Require(dailySales.Length==Count && dailyVolume.Length==Count && almanac.Count>0 && almanac.Count<=700,"market history");
            for(int g=0;g<Count;g++)Require(dailySales[g]>=0 && dailyVolume[g]>=0,"intraday turnover");
            int prev=-1;
            foreach(var s in almanac)
            {
                Require(s.tick>prev && s.tick<=tick && s.prices.Length==Count && s.volume.Length==Count &&
                    s.bank.Length==Atlas.Nations && s.districts.Length==Atlas.Nations && s.service.Length==Atlas.Nations &&
                    s.fleet.Length==Atlas.Nations,"invalid almanac sample");
                prev=s.tick;
            }
        }

        // The previous electric-drive build used the very same goods, hull IDs and money
        // ledger. Extend that world without regenerating the player, belts, citizens or jobs.
        public void UpgradeInstitutions()
        {
            if(version==Format)
            {
                if(satellites==null)satellites=new List<SampleBeacon>();
                if(channels!=null)foreach(var f in channels)if(f.results==null)
                {
                    f.results=new int[Slots];
                    if(f.reviewed>0 && f.lastOutcome>=0)f.results[(f.reviewed/Window-1)%Slots]=f.lastOutcome==1?1:-1;
                }
                return;
            }
            if(version==5){UpgradeCompany();return;}
            if(version!=4)return;
            if(cargo.Length!=Count || ledger.opening.Length!=Count)throw new InvalidOperationException("Старая таблица товаров");
            nations=new Government[Atlas.Nations]; rulers=(int[])Atlas.Rulers.Clone();
            history=new List<StrategicEvent>();wars=new List<War>();protectedUntil=new int[Atlas.Count];
            almanac=new List<Snapshot>();
            dailySales=new long[Count];dailyVolume=new int[Count];
            foreach(var t in treaties)
            {
                t.licensedSide=t.licenseGood=t.licenseSector=-1;
                t.alliance=t.value>=60;
            }
            FormGovernments();
            ChronicleDay();
            UpgradeCompany();
        }
    }
}
