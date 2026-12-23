using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        public const int PulseRange=1920, ProbeRange=1060, PassiveRange=610, RecoverRange=190;
        [NonSerialized] List<Deposit>[] localPockets;
        public List<Deposit> Deposits(int sector)
        {
            if(localPockets==null)
            {
                localPockets=new List<Deposit>[Atlas.Count];
                for(int s=0;s<Atlas.Count;s++)localPockets[s]=new List<Deposit>();
                foreach(var f in fields)localPockets[f.sector].Add(f);
            }
            return localPockets[sector];
        }

        public bool Covered(Deposit d)
        {
            foreach(var b in beacons)
                if(b.sector==d.sector && Length2(b.pos-d.pos)<=ProbeRange*ProbeRange)return true;
            return false;
        }
        public Beacon Recoverable()
        {
            var ship=Flagship;
            foreach(var b in beacons)
                if(b.sector==ship.sector && Length2(b.pos-ship.pos)<=RecoverRange*RecoverRange)return b;
            return null;
        }
        bool Reveal(Deposit field,int faction)
        {
            if(field.Known(faction) || field.reserve<=0)return false;
            field.spotted|=1<<faction;
            if(faction==Player)
            {
                ledger.discoveries++;
                chartRevision++;
            }
            return true;
        }
        int SurveyVolume(int faction,int sector,Place position,int radius)
        {
            int found=0;
            foreach(var d in Deposits(sector))
            {
                if(d.Known(faction) || d.reserve<=0)continue;
                if(Length2(d.pos-position)<=radius*radius && Reveal(d,faction))found++;
            }
            return found;
        }

        public bool Pulse()
        {
            if(dock>=0)return Say("Выйди из дока для разведки");
            if(nextScan>tick)return Say("Сканер готов через "+(nextScan-tick)+" с");
            nextScan=tick+5;
            int n=SurveyVolume(Player,Flagship.sector,Flagship.pos,PulseRange);
            int signals=ScanTransponders(Flagship.sector,Flagship.pos,PulseRange);
            if(signals>0)return Say("Новые сигналы · "+signals+"   Участков · "+n,true);
            return Say(n>0?"Открыто участков · "+n:"В радиусе 1,92 км новых участков нет",true);
        }

        public bool ToggleBeacon()
        {
            if(dock>=0)return Say("Выйди из дока для установки зонда");
            var old=Recoverable();
            if(old!=null)
            {
                if(surveyRack==0)surveyRack++;
                else if(Room>0)cargo[Survey]++;
                else return Say("Освободи 1 м³ в трюме");
                beacons.Remove(old);ResetVisibility();
                chartRevision++;
                return Say("Ресурсный зонд возвращён на борт",true);
            }
            if(surveyRack>0)surveyRack--;
            else if(cargo[Survey]>0)cargo[Survey]--;
            else return Say("Нужен ресурсный зонд · рынок или завод горного оборудования");
            var ship=Flagship;
            var probe=new Beacon {id=nextBeacon++,sector=ship.sector,pos=ship.pos-ship.facing*(ship.Radius+19)-Up*(ship.Radius+7),placed=tick};
            beacons.Add(probe);ResetVisibility();
            chartRevision++;
            ledger.deployments++;
            int count=SurveyVolume(Player,ship.sector,ship.pos,ProbeRange);
            return Say("Зонд "+(probe.id+1)+" установлен · найдено новых участков "+count,true);
        }

        void Prospecting()
        {
            foreach(var d in fields)
            {
                if(d.respawnAt==0 || d.respawnAt>tick)continue;
                d.cycle++;
                Populate(d);
                ledger.relocated++;
                chartRevision++;
                SampleNewPocket(d);
                if(Covered(d) && Reveal(d,Player))
                    News("Ресурсный зонд · "+Name[d.good]+" · "+Atlas.Names[d.sector],d.sector,-1,-1,1);
            }
            // A local sensor sweep: a passing captain shares discoveries with their own company.
            var fleet=ActiveShips;
            for(int i=tick%5;i<fleet.Count;i+=5)
            {
                var v=fleet[i];
                if(v.Active && v.dock<0 && v.captain>=0)
                    SurveyVolume(v.owner,v.sector,v.pos,PassiveRange);
            }
            if(dock<0)SurveyVolume(Player,Flagship.sector,Flagship.pos,PassiveRange);
        }

        // If known ore has run out, send a miner to survey a suitable band.
        // Mining orders are issued only after the actual discovery.
        bool Scout(Vessel v,Person pilot,BandType interest)
        {
            var directive=v.group!=0?Orders(v):null;
            ResourceBand best=null;
            int nearest=int.MaxValue;
            foreach(var band in bands)
            {
                if(band.kind!=interest || directive!=null && directive.mode==Mandate.Survey && !Within(directive,band.sector))continue;
                int distance=Atlas.Distance(v.sector,band.sector);
                if(distance>4 && v.owner!=Player || distance*100-85>=nearest)continue;
                int wanted=directive!=null && directive.good>=0?directive.good:v.restrictGood;
                if(!Accessible(band,v.owner,wanted))continue;
                int[] seen=networks[v.owner].surveyed;
                int last=seen!=null && seen.Length==bands.Count?seen[band.id]:0;
                if(last>0 && tick-last<Day*2 || ReservedBand(v.owner,band.id))continue;
                int rank=(last==0?-35:0)+distance*100+Risk(v,pilot,band.sector)+(700-VoyageChance(v,v.sector,band.sector,Activity.Scout))/30;
                if(v.sector==band.sector)rank-=24;
                if(rank<nearest){nearest=rank;best=band;}
            }
            if(best==null)return false;
            v.prospect=best.id;
            v.task=Activity.Scout;pilot.plan=Intention.Study;
            pilot.Remember("Разведка · "+best.Name+" · "+Atlas.Names[best.sector]);
            return true;
        }
        void SurveyArrival(Vessel v,Person p)
        {
            int found=SurveyVolume(v.owner,v.sector,v.pos,PulseRange+420);
            Surveyed(v.owner,v.prospect);
            p.Remember("Разведка · "+Atlas.Names[v.sector]+" · найдено "+found);
            v.dock=-1;
            v.prospect=-1;
            ledger.prospects++;
            Finish(v);
        }
    }
}
