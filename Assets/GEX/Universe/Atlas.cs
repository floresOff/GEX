using System;

namespace Gex.Universe
{
    [Serializable]
    public struct Place
    {
        public float x, y, z;
        public Place(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Place operator +(Place a, Place b) => new Place(a.x+b.x, a.y+b.y, a.z+b.z);
        public static Place operator -(Place a, Place b) => new Place(a.x-b.x, a.y-b.y, a.z-b.z);
        public static Place operator *(Place a, float k) => new Place(a.x*k, a.y*k, a.z*k);
        public static float Dot(Place a,Place b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public float Length => (float)Math.Sqrt(x*x + y*y + z*z);
        public Place Unit => this * (1f / Math.Max(.0001f, Length));
    }

    // Shared by navigation, real-time vessels, the chart and deterministic headless runs.
    public static class Atlas
    {
        public const int Count = 26, Nations = 6, Player = 6;
        public const float GateDistance = 2400f;
        public static readonly string[] States = { "ОТЗ", "LEM", "EIR", "U9", "ORM", "CAS", "Вы" };
        public static readonly string[] NationsLong = { "Объединённые Территории Земли", "Республика Лемнос",
            "Содружество Эйран", "Союз Девяти", "Миры Орум", "Вольные системы Каскада", "Ваше предприятие" };
        public static readonly string[] Species = { "Человек", "Эйран", "Тарх", "Орум" };
        public static readonly string[] Names = {
            "Рубеж", "Веретено", "Маяк", "Каскад", "Тихая Грань", "Девять Лун",
            "Хор", "Янтарный Шов", "Лемнос", "Лазурь", "Ток", "Отзвук",
            "Слияние", "Перекат", "Отмель", "Солнце", "Предел", "Затон",
            "Триада", "Седловина", "Глубина", "Тигель", "Киноварь", "Резонанс",
            "Тишина", "Икар"
        };
        public static readonly string[] Harbors = {
            "Север", "Ткач", "Параллакс", "Перевал", "След", "Свод",
            "Волна", "Соты", "Эгида", "Арка", "Спираль", "Лад",
            "Стык", "Траверс", "Створ", "Земля", "Рассвет", "Шквал",
            "Перевязь", "Уступ", "Архив", "Литьё", "Тепло", "Кромка",
            "Эхо", "Перо"
        };
        public static readonly string[] Ports = {
            "Терминал «Восход»", "Верфь «Контур»", "Обсерватория «Око»", "Док «Дельта»",
            "Город «Истоки»", "Верфь «Девятый свод»", "Город «Полутон»", "Порт «Соты»",
            "Город «Эгида»", "Порт «Пелаг»", "Верфь «Гребень»", "Связной узел «Окно»",
            "Верфь «Встреча»", "Док «Порог»", "Город «Створ»", "Город «Земля»",
            "Верфь «Зенит»", "Порт «Лоцман»", "Бастион «Триада»", "Город «Уступ»",
            "Хранилище «Кора»", "Верфь «Керамика»", "Город «Тепло»", "Порт «Линия»",
            "Город «Эхо»", "Форпост «Перо»"
        };
        public static readonly string[] Belts = {
            "Каменный пояс", "Отвалы верфи", "Пылевое кольцо", "Ледяное поле", "Осколки прилива", "Рифы Севера",
            "Звонкие льды", "Стеклянный шрам", "Мраморная гряда", "Синие ленты", "Ломаная дуга", "Шлейфы",
            "Клинья", "Слои переката", "Солёный лёд", "Пояс Цереры", "Чёрный трос", "Подкова",
            "Поле тралов", "Рудная тень", "Жилы памяти", "Теснина", "Красная пыль", "Рваный край",
            "Безмолвный пояс", "Старый след"
        };
        public static readonly string[] History = {
            "Первый земной терминал на старой границе. Караваны везут металл к верфям Веретена.",
            "Здесь ремонтировали первые корабли независимого Лемноса. За новый стапель спорят три общины.",
            "Обсерватория следит за магнитными бурями. Семьи эйранов возвращаются в город Параллакс на время общего совета.",
            "У общего причала четырёх народов выросла столица вольных систем. В ангаре академии говорят на шести языках.",
            "Обломки двух галактик перемешались в одном потоке. Станции выросли вокруг ледяных жил.",
            "Собрания девяти тархских советов проходят по очереди на каждой луне. Корабли делят один орбитальный док.",
            "Плавучее поселение у газового гиганта. Песни здешних караванов слышны на частотах маяков.",
            "Орумы проложили жилые галереи внутри старых плавилен. Сюда везут память ушедших колоний.",
            "Старые шлюзы первой человеческой колонии Андромеды ведут к университетскому острову. В Эгиде заседает сенат республики.",
            "В медных фермах на краю Лазури ещё видны пробоины времён независимости. Курьеры срезают здесь путь к Маяку.",
            "Линии поля близкой звезды изгибают плазму над верфью. Эйраны определяют время по цвету этих дуг.",
            "Узел улавливает запоздавшие сигналы древних кораблей. По ним до сих пор ищут пропавшие поселения.",
            "На пересечении двух потоков пыли строили первую общую верфь четырёх рас. Сюда приходят за подержанными деталями.",
            "В этом изгибе Кольца выпускники Каскада проходят экзамен на ручную стыковку. За воротами начинается дальний ход.",
            "Осколки планеты разлетелись тонким диском. Старатели цепляются к ним тросами и живут в старых цистернах.",
            "Орбитальная столица Земли стоит над Тихим океаном. Здесь первые экипажи учились выходить в Пересечение.",
            "Последняя земная верфь перед длинным переходом. Список пропавших рейсов выгравирован вдоль наружной стены.",
            "Пристань возникла на месте стихийного рынка. Караваны уходят сразу к Земле или держатся спокойной кромки Отмели.",
            "Три общины тархов живут в разных гравитационных режимах. Грузовые лифты между ними не останавливаются даже на пересменку.",
            "Врата пробили сквозь хвост холодной туманности. Это короткий путь от советов Союза к Солнцу в обход магистрали.",
            "В слоях пористой породы орумы хранят родовые воспоминания. Рудокопам открывают лишь внешнюю часть пояса.",
            "Каждая секция верфи всплывает из горячей тени по своему расписанию. Узкие пролёты любят пилоты малых машин.",
            "Орумы растят здесь новые оболочки. От караванов с водой зависят целые выводки будущих колоний.",
            "Старые эйранские причалы вросли в галереи орумов. В часы прилива между ними проходят смешанные караваны.",
            "Дальняя бухта в тени погасшей звезды. Вторых ворот нет. Обратный груз выгоднее подобрать до вылета.",
            "Край республики. Отсюда когда-то пытались пройти к внешнему рукаву Андромеды. Дальше остались лишь обломки."
        };
        public static readonly int[] Rulers = {0,1,2,5,0,3,2,4,1,1,2,2,5,5,5,0,0,5,3,3,4,4,4,4,2,1};
        public static readonly int[] Capitals = {15,8,2,5,7,3};
        static Place Cell(int column,int row)=>new Place(column*1.5f,0,row*.8660254f);
        public static readonly Place[] Hex = {
            Cell(-1,0),Cell(0,1),Cell(1,0),Cell(0,-1),Cell(-2,1),Cell(-1,2),
            Cell(2,-1),Cell(1,-2),Cell(0,3),Cell(1,2),Cell(2,1),Cell(3,2),
            Cell(0,-3),Cell(-1,-2),Cell(-2,-3),Cell(-4,1),Cell(-5,0),Cell(-4,-3),
            Cell(-2,3),Cell(-3,4),Cell(2,-3),Cell(3,-2),Cell(4,-1),Cell(4,1),
            Cell(4,3),Cell(0,5)
        };
        public static readonly Place[] Port = { new(-350,48,575), new(680,-60,300), new(-615,105,-570),
            new(590,100,-410), new(720,-150,790), new(-790,190,430), new(-630,120,-625), new(700,75,-480),
            new(870,-224,241), new(-863,213,451), new(275,-224,-783), new(362,213,825),
            new(-893,-224,-384), new(779,213,-281), new(-410,-224,800), new(-266,213,-933),
            new(708,-224,425), new(-877,213,188), new(553,-224,-794), new(118,213,816),
            new(-698,-224,-560), new(963,213,-73), new(-557,-224,605), new(-7,213,-893),
            new(664,-224,699), new(-819,213,-49) };
        public static readonly Place[] Belt = { new(1200,-130,-1050), new(-1500,125,800), new(1470,-90,720),
            new(-1120,85,-1220), new(-1320,125,-975), new(1460,-175,810), new(1200,-125,-1030), new(-950,215,-1480),
            new(-1463,128,407), new(849,-115,-1390), new(307,128,1489), new(-1332,-115,-942),
            new(1508,128,-206), new(-1031,-115,1266), new(-104,128,-1520), new(1195,-115,1116),
            new(-1526,128,1), new(1195,-115,-1119), new(-102,128,1525), new(-1037,-115,-1270),
            new(1516,128,205), new(-1338,-115,950), new(308,128,-1501), new(858,-115,1401),
            new(-1479,128,-409), new(1458,-115,-762) };


        // The Great Ring is one pair of opposing lanes. Every pair of gates also permits normal flight both ways.
        public static readonly int[] Ring = {0,4,5,8,9,10,6,7,12,13};
        public static readonly int[][] Links = new int[Count][];
        static readonly int[] Index = new int[Count];
        public static bool OnRing(int sector)=>Index[sector]>0;
        public static bool RingEdge(int from,int to)=>OnRing(from) && (Links[from][0]==to || Links[from][1]==to);
        public static int NearestRing(int s)
        {
            int best=Ring[0];
            foreach(int target in Ring)
                if(Distance(s,target)<Distance(s,best))best=target;
            return best;
        }
        static void BuildRoutes()
        {
            var adjacent=new System.Collections.Generic.List<int>[Count];
            for(int s=0;s<Count;s++)adjacent[s]=new System.Collections.Generic.List<int>();
            for(int i=0;i<Ring.Length;i++)
            {
                int s=Ring[i];
                if(OnRing(s))throw new InvalidOperationException("Duplicate expressway sector");
                Index[s]=i+1;
                adjacent[s].Add(Ring[(i+1)%Ring.Length]);
                adjacent[s].Add(Ring[(i+Ring.Length-1)%Ring.Length]);
            }
            void Connect(int a,int b)
            {
                if(a==b || adjacent[a].Contains(b))throw new InvalidOperationException("Duplicate gate");
                adjacent[a].Add(b);
                adjacent[b].Add(a);
            }
            Connect(0,1); Connect(1,2); Connect(2,3); Connect(3,0); Connect(1,5);
            Connect(2,6); Connect(3,7); Connect(1,8); Connect(9,2); Connect(3,12);
            Connect(4,15); Connect(15,16); Connect(15,19); Connect(19,18); Connect(18,5);
            Connect(8,25); Connect(13,14); Connect(14,17); Connect(16,17); Connect(10,11);
            Connect(11,24); Connect(11,23); Connect(23,22); Connect(22,21); Connect(21,6);
            Connect(21,20); Connect(20,7); Connect(7,2);
            for(int s=0;s<Count;s++) Links[s]=adjacent[s].ToArray();
        }
        static readonly int[,] Hops = new int[Count,Count];
        static readonly int[,] First = new int[Count,Count];
        static Atlas()
        {
            BuildRoutes();
            for (int origin=0; origin<Count; origin++)
            {
                var queue=new int[Count];
                int head=0, tail=0;
                queue[tail++]=origin;
                First[origin,origin]=origin;
                while (head<tail)
                {
                    int s=queue[head++];
                    foreach (int d in Links[s])
                    {
                        if (d==origin || Hops[origin,d]>0) continue;
                        First[origin,d]=s==origin ? d : First[origin,s];
                        Hops[origin,d]=Hops[origin,s]+1;
                        queue[tail++]=d;
                    }
                }
                if (tail!=Count) throw new InvalidOperationException("Disconnected sector chart");
            }
        }
        public static int Step(int from, int to) => First[from,to];
        public static int Distance(int from, int to) => Hops[from,to];
        public static Place Gate(int from, int to) => (Hex[to]-Hex[from]).Unit * GateDistance;
        public static Place Orbit(int sector, int slot)
        {
            // Alternating high and low industrial orbits keep the central flight lanes clear.
            double angle = (slot*36 + sector*73 + 12)*Math.PI/180;
            float radius = slot%2==0 ? 1320 : 1870;
            return new Place((float)Math.Cos(angle)*radius, slot%2==0 ? 540 : -530, (float)Math.Sin(angle)*radius);
        }
        public static Place Plot(int sector, int index)
        {
            double angle = (index*60 + sector*71 + 25)*Math.PI/180;
            return new Place((float)Math.Cos(angle)*2150, index%2==0 ? 975 : -985, (float)Math.Sin(angle)*2150);
        }
    }
}
