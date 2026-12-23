using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    // Industrial probes watch only nearby rock, gas and oil. They do not
    // intercept trade or extend the tactical view provided by a gate relay.
    [Serializable]
    public sealed class SampleBeacon
    {
        public int id, owner, band, craft, placed, expires, seen, discoveries, renewed;
        public Place pos;
    }

    public sealed partial class World
    {
        public List<SampleBeacon> satellites=new List<SampleBeacon>();

        static bool Suitable(BandType kind,int good)=>kind switch {
            BandType.Asteroids=>good==Ore || good==Crystal || good==Ice,
            BandType.Nebula=>good==Gas,_=>good==Oil
        };

        // A public mineral belt has no public list of productive pockets.
        // An unsuccessful sweep also has value. Remember it before returning.
        bool Accessible(ResourceBand b,int actor,int wanted=-1)
        {
            if(wanted>=0)return Suitable(b.kind,wanted) && CanMine(actor,b.sector,wanted);
            if(b.kind==BandType.Nebula)return CanMine(actor,b.sector,Gas);
            if(b.kind==BandType.Shale)return CanMine(actor,b.sector,Oil);
            return CanMine(actor,b.sector,Ore) || CanMine(actor,b.sector,Crystal) || CanMine(actor,b.sector,Ice);
        }

        void Surveyed(int actor,int band)
        {
            var n=networks[actor];
            if(n.surveyed==null || n.surveyed.Length!=bands.Count)n.surveyed=new int[bands.Count];
            n.surveyed[band]=tick;
        }

        bool ReservedBand(int actor,int band)
        {
            foreach(var r in satellites)if(r.owner==actor && r.band==band && r.expires>tick)return true;
            foreach(var v in ActiveShips)if(v.owner==actor && v.prospect==band && (v.payload==3 || v.task==Activity.Scout))return true;
            return false;
        }

        bool GeoOrder(Vessel v,Person p,BandType interest)
        {
            int actor=v.owner;
            var n=networks[actor];
            if(n.prospectAt>tick || v.Fill<46 || v.health<70 || p.fatigue>63 || Available(actor)<65000 || v.hold)return false;
            n.prospectAt=tick+47;
            var state=nations[actor];
            int count=0,current=0;
            foreach(var r in satellites)if(r.owner==actor)
            {
                count++;
                if(bands[r.band].kind==interest)current++;
            }
            int wanted=state.relief>tick && Suitable(interest,state.seek-1)?state.seek-1:-1;
            if(count>=3+state.sectors/3){n.prospectAt=tick+Day;return false;}
            if(current>=(wanted>=0?2:1))return false;
            foreach(var ship in ActiveShips)if(ship.owner==actor && ship.payload==3)return false;
            int best=0;
            ResourceBand choice=null;
            foreach(var band in bands)
            {
                int s=band.sector;
                if(band.kind!=interest || !Accessible(band,actor,wanted) || Atlas.Distance(v.sector,s)>4 ||
                    AtRisk(actor,s) || ReservedBand(actor,band.id))continue;
                int demand=0,grade=0,known=0;
                foreach(var d in Deposits(s))if(d.band==band.id && d.Known(actor))
                {
                    known++;
                    demand=Math.Max(demand,state.pressure[d.good]);
                    grade=Math.Max(grade,d.grade);
                }
                int rank=52+grade*6+demand/3+(known==0?16:0)+(rulers[s]==actor?18:0)+
                    (wanted>=0?25:0)-Atlas.Distance(v.sector,s)*12-Risk(v,p,s)+
                    (VoyageChance(v,v.sector,s,Activity.Scout)-600)/29;
                if(rank>best){best=rank;choice=band;}
            }
            if(choice==null)return false;
            var shop=Outfitter(v,choice.sector,false);
            if(shop==null)return false;
            v.prospect=choice.id;v.watchTo=choice.sector;
            v.payload=3;v.task=Activity.KitOut;v.goal=shop.id;p.plan=Intention.Study;
            n.prospectAt=tick+Day+actor*11;
            p.Remember("Ресурсный зонд · "+shop.name+" → "+Atlas.Names[choice.sector]);
            return true;
        }

        void PlaceSpectrometer(Vessel v,Person p)
        {
            var n=networks[v.owner];
            var b=bands[v.prospect];
            int found=SurveyVolume(v.owner,b.sector,v.pos,ProbeRange);
            var device=new SampleBeacon {id=++ledger.spectrometers,owner=v.owner,band=b.id,
                craft=v.id,placed=tick,expires=tick+Day*(24+Roll(13)),seen=1<<v.owner,pos=v.pos,discoveries=found};
            satellites.Add(device);
            Surveyed(v.owner,b.id);
            ledger.newSamples+=found;n.geoProbes++;n.readings+=found;
            p.Remember("Зонд · "+b.Name+" · "+Atlas.Names[b.sector]+" · найдено "+found);
        }

        void SampleNewPocket(Deposit d)
        {
            foreach(var r in satellites)
            {
                if(r.expires<=tick || bands[r.band].sector!=d.sector || Length2(d.pos-r.pos)>ProbeRange*ProbeRange ||
                    !Reveal(d,r.owner))continue;
                r.renewed++;r.discoveries++;
                var n=networks[r.owner];
                n.readings++;n.renewals++;ledger.newSamples++;ledger.renewals++;
            }
        }

        bool GeoCoverage(Deposit d,int actor)
        {
            foreach(var r in satellites)if(r.owner==actor && bands[r.band].sector==d.sector && r.expires>tick &&
                Length2(d.pos-r.pos)<=ProbeRange*ProbeRange)return true;
            return false;
        }

        void CheckSamples()
        {
            for(int i=satellites.Count-1;i>=0;i--)
            {
                var r=satellites[i];
                if(r.expires>tick && Accessible(bands[r.band],r.owner))continue;
                satellites.RemoveAt(i);ledger.deactivated++;
            }
        }

        void VerifyProspecting()
        {
            Require(satellites!=null && ledger.spectrometers==satellites.Count+ledger.deactivated &&
                ledger.newSamples>=ledger.renewals,"resource probe ledger");
            int dropped=0,readings=0,renewals=0;
            foreach(var n in networks){dropped+=n.geoProbes;readings+=n.readings;renewals+=n.renewals;}
            Require(dropped==ledger.spectrometers && readings==ledger.newSamples && renewals==ledger.renewals,
                "resource readings by owner");
            foreach(var r in satellites)
                Require((uint)r.owner<Atlas.Nations && (uint)r.craft<ships.Count && (uint)r.band<bands.Count &&
                    (r.pos-bands[r.band].center).Length<=116 && r.discoveries>=r.renewed && r.placed<=tick &&
                    r.expires>r.placed && (r.seen&(1<<r.owner))!=0,"spectrometer");
        }
    }
}
