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
        public const int Count = 8, Core = 4, Nations = 6, Player = 6;
        public const float GateDistance = 2400f;
        public static readonly string[] States = { "ОТЗ", "LEM", "EIR", "U9", "ORM", "CAS", "Вы" };
        public static readonly string[] NationsLong = { "Объединённые Территории Земли", "Республика Лемнос",
            "Содружество Эйран", "Союз Девяти", "Миры Орум", "Вольные системы Каскада", "Ваше предприятие" };
        public static readonly string[] Species = { "Человек", "Эйран", "Тарх", "Орум" };
        public static readonly string[] Names = { "Рубеж", "Веретено", "Маяк", "Каскад",
            "Тихая Грань", "Девять Лун", "Хор", "Янтарный Шов" };
        public static readonly string[] Ports = { "Терминал «Восход»", "Верфь «Контур»", "Обсерватория «Око»",
            "Док «Дельта»", "Город «Истоки»", "Верфь «Девятый свод»", "Город «Полутон»", "Порт «Соты»" };
        public static readonly string[] Belts = { "Каменный пояс", "Отвалы верфи", "Пылевое кольцо", "Ледяное поле",
            "Осколки прилива", "Рифы Севера", "Звонкие льды", "Стеклянный шрам" };
        public static readonly string[] History = {
            "Первый земной терминал на старой границе. Караваны везут металл к верфям Веретена.",
            "Здесь ремонтировали первые корабли независимого Лемноса. За новый стапель спорят три общины.",
            "Обсерватория следит за магнитными бурями. Семьи эйранов возвращаются сюда между перелётами.",
            "Общий причал четырёх народов. Переселенцы меняют здесь капитанов и ищут работу.",
            "Обломки двух галактик перемешались в одном потоке. Станции выросли вокруг ледяных жил.",
            "Девять тархских советов делят один орбитальный док. Караваны идут в обход кольца.",
            "Плавучее поселение у газового гиганта. Песни здешних караванов слышны на частотах маяков.",
            "Орумы проложили жилые галереи внутри старых плавилен. Сюда везут память ушедших колоний."
        };
        public static readonly int[] Rulers = { 0,1,2,5,0,3,2,4 };
        public static readonly Place[] Hex = { new(-1.5f,0,0), new(0,0,.8660254f), new(1.5f,0,0),
            new(0,0,-.8660254f), new(-3,0,.8660254f), new(-1.5f,0,1.7320508f),
            new(3,0,-.8660254f), new(1.5f,0,-1.7320508f) };
        public static readonly Place[] Port = { new(-350,48,575), new(680,-60,300), new(-615,105,-570),
            new(590,100,-410), new(720,-150,790), new(-790,190,430), new(-630,120,-625), new(700,75,-480) };
        public static readonly Place[] Belt = { new(1200,-130,-1050), new(-1500,125,800), new(1470,-90,720),
            new(-1120,85,-1220), new(-1320,125,-975), new(1460,-175,810), new(1200,-125,-1030), new(-950,215,-1480) };

        // First edge is the forward lane, second edge the inlet. Outer routes feed the ring.
        public static readonly int[][] Links = {
            new[] {1,3,4}, new[] {2,0,5}, new[] {3,1,6}, new[] {0,2,7},
            new[] {5,0}, new[] {1,4}, new[] {7,2}, new[] {3,6}
        };
        static readonly int[,] Hops = new int[Count,Count];
        static readonly int[,] First = new int[Count,Count];
        static Atlas()
        {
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
