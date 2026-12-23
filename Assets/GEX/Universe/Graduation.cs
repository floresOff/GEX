using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    [Serializable]
    public sealed class Pilot
    {
        public const int Limit=24, StartingCash=750;
        public string name, company;
        // The academy is a biographical fact. It never grants membership or access to a treasury.
        public int race, academy, portrait, graduationCity, father, giftShip;
        public bool departed;
        public static int NativeAcademy(int race)=>race==0 ? 0 : race+1;
        public static int PortraitStart(int race)=>race==0 ? 0 : (race+1)*5;
        public static int PortraitCount(int race)=>race==0 ? 10 : 5;
        public static bool ValidCharacter(char c)=>char.IsLetterOrDigit(c) || " -'·&.".IndexOf(c)>=0;
        public static bool ValidName(string value)
        {
            if(string.IsNullOrWhiteSpace(value) || value.Length>Limit || value.Trim()!=value)return false;
            bool readable=false;
            foreach(char c in value)
            {
                if(!ValidCharacter(c))return false;
                if(char.IsLetterOrDigit(c))readable=true;
            }
            return readable;
        }
        public bool Valid=>ValidName(name) && ValidName(company) && (uint)race<Atlas.Species.Length &&
            (uint)academy<Atlas.Nations && portrait>=PortraitStart(race) && portrait<PortraitStart(race)+PortraitCount(race);
    }

    public sealed partial class World
    {
        // Unity serializes missing inline classes as zero-initialized objects.
        public bool graduated;
        public Pilot license;
        public Pilot pilot=>graduated?license:null;
        public string Organization(int owner)=>owner==Player && pilot!=null ? pilot.company : Atlas.States[owner];

        public static World Graduate(string name,string company,int race,int academy,int portrait,int seed=70419)
        {
            var identity=new Pilot { name=name?.Trim(),company=company?.Trim(),race=race,academy=academy,portrait=portrait };
            if(!identity.Valid)throw new ArgumentException("Неверные данные выпускника");
            var w=Found(seed);
            int sector=Atlas.Capitals[academy];
            int city=w.HomeCity(sector);
            w.license=identity;
            w.graduated=true;
            identity.graduationCity=city;
            identity.giftShip=w.personalShip;
            w.bank[Player]=Pilot.StartingCash;
            var vessel=w.Flagship;
            vessel.sector=sector;
            vessel.home=w.dock=vessel.dock=city;
            vessel.wait=0;
            // A full tank comes from the same opening inventory as the original airframe.
            vessel.pos=vessel.last=w.ChooseBerth(vessel,city+1,w.sites[city].pos,w.ships);
            vessel.facing=(vessel.pos-w.sites[city].pos).Unit;
            for(int g=0;g<Count;g++)
            {
                int fitted=g==Engine || g==Gun ? 1 : 0;
                w.ledger.opening[g]-=vessel.fittings[g]-fitted;
                vessel.fittings[g]=fitted;
            }
            Person parent=null;
            int best=int.MinValue;
            foreach(var p in w.people)
            {
                if(p.home!=city || p.race!=race || p.age<44 || (race==0 && p.portrait>=5))continue;
                int score=p.skill+p.empathy+(p.portrait==portrait?-500:0)+(p.station==city?140:0)+(p.ship>=0?40:0);
                if(score<=best)continue;
                best=score; parent=p;
            }
            if(parent==null)throw new InvalidOperationException("В столице нет семьи выпускника");
            identity.father=parent.id;
            if(parent.portrait==portrait)
                parent.portrait=Pilot.PortraitStart(race)+(parent.portrait+3)%5;
            parent.followed=true;
            parent.relation=72;
            parent.Remember("Подарил старый «Сокол» на выпускной. "+identity.name+" теперь летает самостоятельно.");
            var field=w.fields.Find(d=>d.sector==sector && d.good>=Ore && d.good<=Crystal);
            var mill=w.sites.Find(s=>s.sector==sector && Uses(s,field.good));
            if(mill==null || w.Demand(mill,field.good)<8)
                throw new InvalidOperationException("Нет местной заявки для выпускника");
            // The home academy shares the coordinates of the first contract and one survey buoy.
            field.spotted|=1<<Player;
            w.surveyRack=1;
            w.ledger.opening[Survey]++;
            w.Advertise(mill,field.good,8);
            w.News("Выпуск из лётной академии · "+identity.name+". Основана компания «"+identity.company+"».",sector,city);
            w.News(parent.name+" передал тебе свой «Сокол».",sector,city,parent.id,3);
            w.ledger.money=w.TotalMoney();
            return w;
        }
    }
}
