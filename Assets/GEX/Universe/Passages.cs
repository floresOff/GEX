using System;

namespace Gex.Universe
{
    public sealed partial class World
    {
        void OpenJourneys()
        {
            // One existing resident per sector has already arranged a move on the opening day.
            for(int sector=0;sector<Atlas.Count;sector++)
            {
                Person client=null;
                int home=HomeCity(sector);
                foreach(var p in people)
                {
                    if(p.station!=home || p.home!=home || p.job!=Profession.Local || p.preferred>=0)continue;
                    if(client==null || p.ambition>client.ambition)client=p;
                }
                if(client==null)continue;
                int city=HomeCity(sector==0?1:Atlas.Links[sector][0]);
                client.preferred=city;
                client.plan=Intention.Travel;
                client.openBoarding=tick+180;
                client.Remember("Переезд ради работы · "+sites[city].name);
            }
        }

        public bool LookingForPassage(Person p) => p.job==Profession.Local && p.preferred>=0 &&
            p.ship<0 && p.station>=0 && p.reservation==0;

        public int PassageFare(Person p) => p.employee>0?Staff(p.id).fare:Math.Min(p.wealth,65+25*Atlas.Distance(
            sites[p.home].sector,sites[p.preferred].sector));

        public int RelocationGrant(Person p)
        {
            var city=sites[p.preferred];
            return city.owner==Player ? 0 : 900+300*Atlas.Distance(sites[p.home].sector,city.sector)+p.ambition*2;
        }

        public bool AcceptCharter(int personId)
        {
            if(charter!=0)return Say("Уже есть пассажирский рейс");
            if(personId<0 || personId>=people.Count || !LookingForPassage(people[personId]))
                return Say("Пассажир уже выбрал другой рейс");
            var p=people[personId];
            int owner=sites[p.preferred].owner;
            int grant=RelocationGrant(p);
            if(Available(owner)<grant)return Say("Город пока не может оплатить переезд");
            charter=personId+1;
            p.reservation=personalShip+1;
            pickupDeadline=tick+Day*2;
            fareHeld=PassageFare(p);
            grantHeld=grant;
            p.wealth-=fareHeld;
            reserved[owner]+=grantHeld;
            p.Remember("Бронь на твой рейс · "+sites[p.preferred].name);
            return Say("Рейс принят · "+p.name+CharterDock(),true);
        }

        public bool CancelCharter(bool late=false)
        {
            if(charter==0)return Say("Нет активного рейса");
            var p=people[charter-1];
            if(p.ship>=0)return Say("Пассажир на борту · нужна высадка в пункте назначения");
            reserved[sites[p.preferred].owner]-=grantHeld;
            p.wealth+=fareHeld;
            p.reservation=0;
            p.openBoarding=tick+15;
            if(late)p.relation=Clamp(p.relation-8,-100,100);
            p.Remember(late?"Истёк срок посадки":"Рейс отменён · деньги возвращены");
            News(p.name+" · "+p.memory,Location(p),p.station,p.id,3);
            charter=pickupDeadline=grantHeld=fareHeld=0;
            return Say(p.memory,true);
        }

        // Triggered by actual docking, changing ships at a berth, or accepting at the origin.
        string CharterDock()
        {
            if(charter==0 || dock<0)return "";
            var p=people[charter-1];
            if(p.ship<0)
            {
                if(dock!=p.station)return "";
                if(Flagship.hull!=Hull.Liner)return " · для посадки нужен лайнер M";
                Flagship.passenger=p.id;
                p.ship=personalShip; p.station=-1; p.reservation=0;
                p.Remember("На борту · "+Flagship.CallSign);
                News(p.name+" · "+p.memory,Flagship.sector,dock,p.id,3);
                CountHomes();
                return " · на борту "+p.name;
            }
            if(dock!=p.preferred)return "";
            var destination=sites[dock];
            int reward=fareHeld+grantHeld;
            reserved[destination.owner]-=grantHeld;
            Transfer(destination.owner,Player,grantHeld);
            bank[Player]+=fareHeld;
            destination.balance-=grantHeld;
            Flagship.profit+=reward; Flagship.passenger=-1; Flagship.trips++;
            p.home=p.station=dock; p.ship=p.preferred=-1; p.lastMove=tick;
            p.plan=Intention.Home; p.followed=true;
            p.relation=Clamp(p.relation+20,-100,100);
            if(destination.owner!=Player)
                standing[destination.owner]=Clamp(standing[destination.owner]+2,-100,100);
            p.Remember("Переезд с тобой · "+destination.name);
            News(p.name+" · "+p.memory+" · +"+reward+" кр.",destination.sector,dock,p.id,3);
            ledger.migrations++; ledger.charters++;
            charter=pickupDeadline=grantHeld=fareHeld=0;
            CountHomes();
            return " · пассажир доставлен · +"+reward+" кр.";
        }
    }
}
