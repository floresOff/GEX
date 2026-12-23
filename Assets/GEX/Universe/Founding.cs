using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public sealed partial class World
    {
        static readonly Site[][] Districts = {
            new[] {Site.Port,Site.City,Site.Solar,Site.Metals,Site.Hulls,Site.Engines,Site.Farm,Site.Rigs,Site.Water},
            new[] {Site.Yard,Site.City,Site.Solar,Site.Controls,Site.Fabricator,Site.Chips,Site.Metals,Site.Weapons,Site.Polymer},
            new[] {Site.Port,Site.City,Site.Solar,Site.Chips,Site.Controls,Site.Shields,Site.Clinic,Site.Water,Site.Polymer},
            new[] {Site.Port,Site.City,Site.Solar,Site.Farm,Site.Water,Site.Hulls,Site.Fabricator,Site.Yard,Site.Engines},
            new[] {Site.City,Site.Port,Site.Solar,Site.Water,Site.Metals,Site.Farm,Site.Polymer,Site.Clinic},
            new[] {Site.Yard,Site.City,Site.Solar,Site.Metals,Site.Chips,Site.Hulls,Site.Fabricator,Site.Shields,Site.Rigs},
            new[] {Site.City,Site.Yard,Site.Solar,Site.Polymer,Site.Farm,Site.Water,Site.Controls,Site.Weapons,Site.Engines},
            new[] {Site.Port,Site.City,Site.Solar,Site.Chips,Site.Polymer,Site.Hulls,Site.Metals,Site.Clinic,Site.Fabricator},
            new[] {Site.City,Site.Port,Site.Solar,Site.Water,Site.Metals,Site.Chips,Site.Controls,Site.Farm,Site.Clinic},
            new[] {Site.Port,Site.City,Site.Solar,Site.Farm,Site.Polymer,Site.Water},
            new[] {Site.Yard,Site.City,Site.Solar,Site.Water,Site.Rigs,Site.Shields,Site.Engines,Site.Metals},
            new[] {Site.Port,Site.City,Site.Solar,Site.Farm,Site.Chips,Site.Controls},
            new[] {Site.Yard,Site.City,Site.Solar,Site.Polymer,Site.Weapons,Site.Water,Site.Hulls},
            new[] {Site.Port,Site.City,Site.Solar,Site.Farm,Site.Metals,Site.Clinic},
            new[] {Site.City,Site.Solar,Site.Water,Site.Chips},
            new[] {Site.City,Site.Port,Site.Solar,Site.Water,Site.Farm,Site.Metals,Site.Clinic,Site.Engines,Site.Weapons},
            new[] {Site.Yard,Site.City,Site.Solar,Site.Controls,Site.Rigs,Site.Hulls,Site.Fabricator},
            new[] {Site.Port,Site.City,Site.Solar,Site.Polymer,Site.Water},
            new[] {Site.Port,Site.City,Site.Solar,Site.Shields,Site.Metals,Site.Farm},
            new[] {Site.City,Site.Solar,Site.Chips,Site.Polymer},
            new[] {Site.Port,Site.City,Site.Solar,Site.Water,Site.Metals,Site.Controls},
            new[] {Site.Yard,Site.City,Site.Solar,Site.Hulls,Site.Shields,Site.Rigs,Site.Weapons},
            new[] {Site.City,Site.Solar,Site.Water,Site.Farm,Site.Clinic},
            new[] {Site.Port,Site.City,Site.Solar,Site.Polymer,Site.Chips,Site.Fabricator},
            new[] {Site.City,Site.Solar,Site.Water},
            new[] {Site.Port,Site.City,Site.Solar,Site.Metals}
        };
        static readonly string[][] Given = {
            new[] {"Саша","Илья","Ада","Инга","Глеб","Ян","Лев","Рина","Кай","Амира","Эрик","Ника","Дан","Мира","Сен","Тай","Зоя","Райан","Лея","Лука","Вера","Макс","Ким","Анна","Чен","Майя","Нил","Эмма","Марек","Дана","Алекс","Юна"},
            new[] {"Эй","Эн","Шаа","Ио","Руо","Аэ","Лии","Ори","Ый","Миэ","Эол","Ару","Ари","Эфа","Лэй","Фай"},
            new[] {"Хат","Тер","Кет","Тир","Ант","Рот","Кал","Нах","Сун","Сат","Лак","Вет","Зик","Орт","Чет","Гар"},
            new[] {"Отблеск","Отзвук","Слой","Семя","Свет","Круг","Грань","Сумма","Память","Зерно","Кромка","Отлив","Ветер","Узел","Голос","Пульс"}
        };
        static readonly string[][] Family = {
            new[] {"Волк","Рид","Белович","Со","Берн","Кадо","Лин","Пак","Мельник","Коваленко","Кхан","Брукс","Штерн","Ким","Кларк","Мори","Коваль","Вей","Накамура","Юнг","Ильчук","Грин","Рэй","Саид","Хан","Цой","Кимура","Фрост","Вальд","Грант","Гарсия","Леви"},
            new[] {"Лоа","Сиа","Нэо","Иэй","Оли","Эль","Хай","Эри","Ниэ","Тиа","Вэя","Шоа","Тау","Ири","Аий","Уна","Оэй","Ани","Хио","Лио","Ави","Яро","Куа","Йен"},
            new[] {"Кхар","Ток","Тэк","Вар","Корт","Лур","Хет","Руук","Кер","Дак","Зан","Шат","Арк","Век","Кет","Рот","Ур","Карак","Нар","Вук","Энт","Лакт","Чар","Дарт"},
            new[] {"Соли","Инея","Истока","Реки","Полудня","Тени","Грозы","Неба","Песка","Заката","Меди","Ночи","Фазы","Прилива","Сети","Сада","Льда","Стали","Нити","Дождя","Пепла","Стекла","Маяка","Штиля"}
        };

        public static World Found(int seed=70419)
        {
            var w=new World { random=seed==0 ? 1 : seed, seed=seed };
            for (int a=0; a<Atlas.Nations; a++)
            {
                w.bank[a]=3500000;
                for (int b=a+1; b<Atlas.Nations; b++)
                {
                    int value=a==0 && b==1 ? -19 : a==3 && b==4 ? -33 : b==5 ? 26+w.Roll(15) : w.Roll(44)-9;
                    w.treaties.Add(new Treaty {a=a,b=b,value=value,reason="Договоры до начала рейса"});
                }
            }
            w.bank[Player]=85000;
            for (int s=0; s<Atlas.Count; s++)
            {
                w.danger[s]=IsCapital(s) ? 9+w.Roll(10) : Atlas.OnRing(s) ? 15+w.Roll(17) : 32+w.Roll(23);
                w.OpenSite(s,Districts[s][0],Atlas.Rulers[s],Atlas.Port[s],Atlas.Ports[s]);
            }
            for (int s=0; s<Atlas.Count; s++)
            {
                var kinds=Districts[s];
                for (int i=1; i<kinds.Length; i++)
                {
                    int faction=Atlas.Rulers[s];
                    if (i==kinds.Length-1 && s!=5 && kinds[i]!=Site.City) faction=Atlas.Rulers[Atlas.Links[s][0]];
                    string title=(kinds[i]==Site.City?"Город":Plans.For(kinds[i]).name)+" «"+Atlas.Harbors[s]+"»";
                    w.OpenSite(s,kinds[i],faction,Atlas.Orbit(s,i-1),title);
                }
                int ore=s switch
                {
                    3 or 6 or 8 or 10 or 14 or 17 or 20 or 22 or 24=>Ice,
                    2 or 7 or 11 or 13 or 16 or 19 or 23=>Crystal, _=>Ore
                };
                w.Seam(s,ore,Atlas.Belt[s]);
                w.Seam(s,ore==Ice ? (s%2==0 && s>6 ? Ore : Crystal) :
                    ore==Crystal || s%4==0 && s!=0 ? Ice : Crystal,
                    new Place(Atlas.Belt[s].z*.9f,820,-Atlas.Belt[s].x*.9f));
                w.Seam(s,Gas,new Place(-Atlas.Belt[s].x*.69f,-950,-Atlas.Belt[s].z*.85f));
                if(Petroleum(s))w.Seam(s,Oil,new Place(Atlas.Belt[s].z*-.72f,1320,Atlas.Belt[s].x*.76f));
                int slot=kinds.Length-1;
                void FuelSite(Site kind)
                {
                    w.OpenSite(s,kind,Atlas.Rulers[s],Atlas.Orbit(s,slot++),Plans.For(kind).name+" «"+Atlas.Harbors[s]+"»");
                }
                if(s is 0 or 1 or 3 or 5 or 6 or 7 or 11 or 13 or 16 or 19 or 21 or 24)FuelSite(Site.Refinery);
                if(s is 0 or 2 or 4 or 5 or 7 or 8 or 10 or 12 or 14 or 17 or 18 or 20 or 22 or 23 or 25)FuelSite(Site.FuelWorks);
                if(s is 6 or 9 or 13 or 15 or 21 or 24)FuelSite(Site.Depot);
            }

            // The one-time founding endowment. Nothing commissioned after this point receives free stock.
            foreach (var s in w.sites)
            {
                w.SetTargets(s);
                for (int g=0; g<Count; g++)
                {
                    if (s.target[g]==0) continue;
                    int fill=Produces(s,g) ? 58+w.Roll(39) : 26+w.Roll(38);
                    if (s.kind==Site.Port) fill=38+w.Roll(32);
                    s.stock[g]=Math.Max(1,s.target[g]*fill/100);
                }
                if (s.sector==0 && s.kind==Site.Metals) s.stock[Ore]=0;
                if (s.id==1) s.stock[Engine]=0;
                if (Pump(s)) s.stock[Fuel]=s.target[Fuel]*(63+w.Roll(26))/100;
                for (int g=0;g<Count;g++) w.ledger.opening[g]+=s.stock[g];
            }
            w.MakeFamilies();
            foreach (var s in w.sites)
            {
                w.Appoint(s);
                for(int i=0;i<2;i++) w.AssignWorker(s,w.Candidate(s.sector,Profession.Technician));
            }
            w.BeginDelegations();
            w.AddShip(0,Hull.Fighter,Player,-1);
            w.Flagship.dock=-1;
            w.Flagship.berth=0;
            w.Flagship.pos=w.Flagship.last=new Place();
            for (int s=0; s<Atlas.Count; s++)
            {
                void Start(Hull hull)
                {
                    int c=w.Candidate(s,Profession.Captain);
                    w.AddShip(s,hull,Atlas.Rulers[s],c);
                }
                int freighters=Districts[s].Length;
                for (int i=0;i<freighters;i++)
                    Start(i==freighters-1 ? Hull.Heavy : i%2==0 ? Hull.Courier : Hull.Freighter);
                for (int i=0;i<(freighters>=7?3:2);i++) Start(Hull.Rock);
                Start(Hull.Gas); Start(Hull.Liner);
                if(Petroleum(s))Start(Hull.Prospector);
                if(freighters>=6) Start(Hull.Builder);
                Start(Hull.Fighter);
                if(freighters>=7) Start(s%3==0 ? Hull.Corvette : s%3==1 ? Hull.Destroyer : Hull.Carrier);
            }
            w.OpenJourneys();
            w.CountHomes();
            w.ledger.money=w.TotalMoney();
            w.RecordPrices();
            w.Advertise(w.sites[1],Engine,2);
            w.Advertise(w.sites.Find(t=>t.sector==0 && t.kind==Site.Metals),Ore,12);
            w.News("Первая смена. Верфь «Контур» ждёт двигатели из Рубежа.",0,1);
            return w;
        }

        public static bool Petroleum(int s)=>s is 0 or 1 or 4 or 5 or 7 or 9 or 11 or 12 or 14 or 16 or 17 or 18 or 20 or 22 or 24 or 25;
        public static bool IsCapital(int sector)=>Atlas.Capitals[Atlas.Rulers[sector]]==sector;

        void MakeFamilies()
        {
            var used=new HashSet<string>();
            for (int s=0;s<Atlas.Count;s++)
            {
                int home=HomeCity(s);
                int groups=IsCapital(s)?20:Districts[s].Length>=7?16:12;
                for (int f=0;f<groups;f++)
                {
                    int faction=f<groups*3/4 ? Atlas.Rulers[s] : Roll(Atlas.Nations);
                    int race=faction==5 ? (f<4?f:Roll(4)) : Math.Max(0,faction-1);
                    // Each capital admits exchange students from all four peoples.
                    if(IsCapital(s) && f<4)
                    {
                        race=f;
                        if(faction!=5 && Math.Max(0,faction-1)!=race)faction=Pilot.NativeAcademy(race);
                    }
                    string surname=Family[race][Roll(Family[race].Length)];
                    int first=people.Count;
                    for (int n=0;n<4;n++)
                    {
                        string given=Given[race][Roll(Given[race].Length)];
                        bool father=f==0 && n==0 && race==0 && IsCapital(s);
                        if(father)given=Given[race][new[]{1,4,5,6,10,19}[Atlas.Rulers[s]]];
                        int initial=Array.IndexOf(Given[race],given);
                        for(int attempt=1;!father && attempt<Given[race].Length && used.Contains(given+" "+surname);attempt++)
                            given=Given[race][(initial+attempt)%Given[race].Length];
                        string name=given+" "+surname;
                        string unique=name;
                        for (int serial=2; !used.Add(unique); serial++) unique=name+" · "+serial;
                        var p=new Person {id=people.Count,race=race,faction=faction,name=unique,home=home,station=home,origin=s,
                            age=(n<2 ? 44 : 19)+Roll(19),family=first/4,kin=first+(n^1),friend=first+(n+2)%4,
                            skill=14+Roll(68), courage=Roll(101), ambition=Roll(101), empathy=Roll(101), fatigue=Roll(34),
                            wealth=150+Roll(800),influence=10+Roll(45), trust=20+Roll(50), nextChoice=10+Roll(90),
                            memory="Дом в секторе "+Atlas.Names[s]+".", previous=""};
                        int row=race+1;
                        if(race==0)
                        {
                            row=given switch
                            {
                                "Ада" or "Инга" or "Рина" or "Амира" or "Ника" or "Мира" or "Зоя" or "Лея" or
                                "Вера" or "Анна" or "Майя" or "Эмма" or "Дана" or "Юна" => 1,
                                "Саша" or "Ким" or "Алекс" => p.id%2,
                                _=>0
                            };
                        }
                        int variant=(p.id*3+p.family+p.origin)%5;
                        if(race==0) variant=Clamp((p.age-16+variant*3)/11,0,4);
                        p.portrait=row*5+variant;
                        people.Add(p);
                    }
                }
            }
        }

        Station OpenSite(int sector,Site kind,int owner,Place pos,string name)
        {
            var s=new Station {id=sites.Count,sector=sector,kind=kind,owner=owner,pos=pos,name=name,created=tick};
            sites.Add(s);
            return s;
        }

        void Seam(int sector,int good,Place p)
        {
            int amount=8000+Roll(8000);
            fields.Add(new Deposit {id=fields.Count,sector=sector,good=good,pos=p,capacity=amount,reserve=amount});
        }

        Vessel AddShip(int origin,Hull hull,int owner,int captain)
        {
            var yard=sites[origin];
            var v=new Vessel {id=ships.Count,owner=owner,hull=hull,sector=yard.sector,home=origin,
                dock=origin,pos=yard.pos,last=yard.pos,facing=new Place(0,0,1),built=tick,wait=Roll(10)};
            v.pos=v.last=ChooseBerth(v,yard.id+1,yard.pos,ships);
            foreach (var p in v.Plan.parts)
            {
                if(p.good==Fuel)
                {
                    v.fuel=tick==0 ? v.Plan.tank : p.count;
                    if(tick==0)ledger.opening[Fuel]+=v.fuel;
                    continue;
                }
                if (!Hardware(p.good)) continue;
                v.fittings[p.good]=p.count;
                if (tick==0) ledger.opening[p.good]+=p.count;
            }
            if(owner!=Player)
                v.retireAt=tick==0 ? Day*(5+(v.id*71+origin*13)%25) : tick+Day*(18+Roll(15));
            ships.Add(v);
            if(captain>=0) SignOn(v,people[captain]);
            return v;
        }
    }
}
