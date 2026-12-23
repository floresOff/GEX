using System;
using System.Collections.Generic;

namespace Gex.Universe
{
    // Stable save IDs. Cargo counts are whole units; volume and credits are integers.
    public static class Goods
    {
        public const int Cell=0, Ore=1, Ice=2, Crystal=3, Gas=4, Metal=5, Water=6, Polymer=7,
            Chip=8, Food=9, Medicine=10, Frame=11, Logic=12, Kit=13, Engine=14, Shield=15,
            Gun=16, Turret=17, Launcher=18, Missile=19, Drill=20, Intake=21, Probe=22,
            Oil=23, Distillate=24, Fuel=25, Survey=26, Battery=27, Count=28;
        public static readonly string[] Name = { "Энергоячейки", "Руда", "Лёд", "Кристаллы", "Газ",
            "Сплавы", "Вода", "Полимеры", "Микросхемы", "Провизия", "Медикаменты", "Секции корпуса",
            "Автоматика", "Стройкомплекты", "Двигатели", "Генераторы щита", "Курсовые пушки",
            "Турели", "Пусковые блоки", "Ракеты", "Буры", "Газосборники", "Термозонды",
            "Астероидная нефть", "Дистиллят", "Топливо", "Ресурсные зонды", "Аккумуляторы" };
        public static readonly int[] Price = { 12,25,18,37,29, 82,35,85,110,62,165, 365,410,590,1150,1440,1080,1780,1360,135,890,930,1120,28,54,8,90,365 };
        public static readonly int[] Size = { 1,1,1,1,1, 1,1,1,1,1,1, 3,2,4,4,3,3,5,4,1,3,3,3,1,1,1,1,3 };
        public static readonly int[] Reserve = { 110,64,48,48,64, 48,50,45,36,45,24, 21,18,12,10,8,8,5,5,22,4,4,5,84,76,290,15,12 };
        public static bool Raw(int g) => Solid(g) || g==Gas || g==Oil;
        public static bool Solid(int g) => g>=Ore && g<=Crystal;
        public static bool Hardware(int g)=>g>=Engine && g<=Probe || g==Battery;
        public static bool Vital(int g) => g==Food || g==Water || g==Medicine;
        public static int Space(int[] cargo)
        {
            int used=0;
            for (int i=0; i<Count; i++) used+=Size[i]*cargo[i];
            return used;
        }
    }

    public enum Site { Port, City, Yard, Solar, Metals, Water, Polymer, Chips, Farm, Clinic,
        Hulls, Controls, Fabricator, Engines, Shields, Weapons, Rigs, Refinery, FuelWorks, Depot }
    public enum Hull { Fighter, Rock, Gas, Courier, Freighter, Heavy, Liner, Builder, Corvette, Destroyer, Carrier, Prospector }
    public enum Duty { Trade, Ore, Gas, Transport, Build, Escort, Oil }

    public readonly struct Amount
    {
        public readonly int good, count;
        public Amount(int good, int count) { this.good=good; this.count=count; }
        public int Value => Goods.Price[good]*count;
    }

    public sealed class Recipe
    {
        public readonly int product, batch, seconds;
        public readonly Amount[] inputs;
        public Recipe(int product, int batch, int seconds, params Amount[] inputs)
        {
            this.product=product; this.batch=batch; this.seconds=seconds; this.inputs=inputs;
        }
    }

    public sealed class FacilityPlan
    {
        public readonly string name;
        public readonly Recipe[] lines;
        public readonly Amount[] build;
        public readonly int fee, seconds;
        public FacilityPlan(string name, int size, params Recipe[] lines)
        {
            this.name=name; this.lines=lines; fee=2600*size; seconds=12+9*size;
            build=new[] { new Amount(Goods.Kit, 2+2*size), new Amount(Goods.Frame, 2+size),
                new Amount(Goods.Logic, size), new Amount(Goods.Cell, 8*size) };
        }
    }

    public sealed class ShipPlan
    {
        public readonly string name, size;
        public readonly Duty duty;
        public readonly int space, speed, seconds, price, tank, rangePerUnit, energy, packs;
        public bool Electric=>energy==Goods.Cell;
        public readonly Amount[] parts;
        public ShipPlan(string name, string size, Duty duty, int space, int speed, int frames, int engines,
            int shields, params Amount[] tools)
        {
            this.name=name; this.size=size; this.duty=duty; this.space=space; this.speed=speed;
            energy=duty==Duty.Transport || duty==Duty.Trade && size=="S"?Goods.Cell:Goods.Fuel;
            packs=Electric?(size=="S"?1:2):0;
            tank=Electric?(size=="S"?34:48):size switch { "S"=>48, "M"=>76, "L"=>118, _=>176 };
            rangePerUnit=Electric?(size=="S"?3000:2650):size switch { "S"=>2100, "M"=>1650, "L"=>1200, _=>940 };
            seconds=12+frames*3;
            var partsList=new List<Amount> { new Amount(Goods.Frame, frames), new Amount(Goods.Logic, 1+frames/4),
                new Amount(Goods.Cell, 5+frames*2+(Electric?tank/2:0)), new Amount(Goods.Engine, engines), new Amount(Goods.Shield, shields) };
            partsList.AddRange(tools);
            if(Electric)partsList.Add(new Amount(Goods.Battery,packs));
            else partsList.Add(new Amount(Goods.Fuel,tank/2));
            parts=partsList.ToArray();
            int cost=0;
            foreach (var p in parts) cost+=p.Value;
            price=cost*14/10;
        }
    }

    public static class Plans
    {
        static Amount A(int g,int n=1) => new Amount(g,n);
        public static readonly FacilityPlan[] Sites = {
            new("Грузовой порт", 2),
            new("Орбитальный город", 3),
            new("Верфь", 4),
            new("Солнечная ферма", 1, new Recipe(Goods.Cell, 24, 12)),
            new("Плавильня", 1, new Recipe(Goods.Metal, 6, 12, A(Goods.Ore,12), A(Goods.Cell,3))),
            new("Ледоплавильня", 1, new Recipe(Goods.Water, 7, 12, A(Goods.Ice,9), A(Goods.Cell,2))),
            new("Газовый крекинг", 1, new Recipe(Goods.Polymer, 6, 13, A(Goods.Gas,12), A(Goods.Cell,4))),
            new("Литография", 2, new Recipe(Goods.Chip, 5, 14, A(Goods.Crystal,8), A(Goods.Cell,4))),
            new("Гидропоника", 1, new Recipe(Goods.Food, 8, 14, A(Goods.Water,6), A(Goods.Cell,4))),
            new("Биолаборатория", 2, new Recipe(Goods.Medicine, 4, 18, A(Goods.Water,3), A(Goods.Food,2), A(Goods.Polymer,2), A(Goods.Cell,3))),
            new("Корпусной цех", 2, new Recipe(Goods.Frame, 4, 16, A(Goods.Metal,8), A(Goods.Polymer,4), A(Goods.Cell,4))),
            new("Сборка автоматики", 2, new Recipe(Goods.Logic, 4, 15, A(Goods.Chip,8), A(Goods.Polymer,3), A(Goods.Cell,3))),
            new("Строительный завод", 2, new Recipe(Goods.Kit, 3, 18, A(Goods.Metal,8), A(Goods.Logic), A(Goods.Polymer,4), A(Goods.Cell,5))),
            new("Моторный завод", 2,
                new Recipe(Goods.Engine, 2, 20, A(Goods.Metal,8), A(Goods.Logic,2), A(Goods.Polymer,2), A(Goods.Cell,6)),
                new Recipe(Goods.Battery, 2, 18, A(Goods.Metal,2), A(Goods.Polymer), A(Goods.Chip,2), A(Goods.Cell,4))),
            new("Экранирующие системы", 2, new Recipe(Goods.Shield, 2, 21, A(Goods.Logic,3), A(Goods.Chip,5), A(Goods.Metal,4), A(Goods.Cell,8))),
            new("Оружейный завод", 3,
                new Recipe(Goods.Gun, 2, 21, A(Goods.Metal,6), A(Goods.Logic,2), A(Goods.Cell,6)),
                new Recipe(Goods.Turret, 1, 24, A(Goods.Gun), A(Goods.Chip,3), A(Goods.Cell,4)),
                new Recipe(Goods.Launcher, 1, 22, A(Goods.Metal,6), A(Goods.Logic), A(Goods.Cell,3)),
                new Recipe(Goods.Missile, 8, 18, A(Goods.Metal,4), A(Goods.Chip,3), A(Goods.Polymer,3))),
            new("Горное оборудование", 2,
                new Recipe(Goods.Drill, 2, 22, A(Goods.Metal,8), A(Goods.Logic), A(Goods.Cell,4)),
                new Recipe(Goods.Intake, 2, 22, A(Goods.Polymer,7), A(Goods.Metal,3), A(Goods.Logic), A(Goods.Cell,4)),
                new Recipe(Goods.Probe, 2, 23, A(Goods.Metal,6), A(Goods.Polymer,4), A(Goods.Logic), A(Goods.Cell,6)),
                new Recipe(Goods.Survey, 4, 16, A(Goods.Metal), A(Goods.Chip), A(Goods.Cell,3))),
            new("Перегонный завод", 2,
                new Recipe(Goods.Distillate, 5, 11, A(Goods.Oil,6), A(Goods.Cell,2))),
            new("Топливный синтез", 2,
                new Recipe(Goods.Fuel, 40, 12, A(Goods.Distillate,4), A(Goods.Cell,2))),
            new("Заправочная станция", 1)
        };

        // Size and fitting drafts. Only the player's Sokol has a finished set of named hardpoints.
        public static readonly ShipPlan[] Ships = {
            new("Истребитель", "S", Duty.Escort, 32, 330, 4, 2, 1, A(Goods.Gun,2)),
            new("Рудный шахтёр", "S", Duty.Ore, 34, 178, 5, 1, 1, A(Goods.Drill)),
            new("Газовый шахтёр", "S", Duty.Gas, 36, 178, 5, 1, 1, A(Goods.Intake)),
            new("Курьер", "S", Duty.Trade, 42, 275, 4, 1, 1),
            new("Грузовой корабль", "M", Duty.Trade, 84, 212, 9, 2, 2, A(Goods.Turret)),
            new("Тяжёлый транспорт", "L", Duty.Trade, 156, 162, 18, 3, 3, A(Goods.Turret,2)),
            new("Пассажирский лайнер", "M", Duty.Transport, 48, 260, 8, 2, 2, A(Goods.Kit,2)),
            new("Строитель", "L", Duty.Build, 140, 180, 17, 3, 3, A(Goods.Kit,4), A(Goods.Drill)),
            new("Корвет", "M", Duty.Escort, 42, 240, 9, 2, 2, A(Goods.Gun,2), A(Goods.Launcher), A(Goods.Missile,8)),
            new("Эсминец", "L", Duty.Escort, 70, 190, 18, 4, 4, A(Goods.Gun,4), A(Goods.Turret,3), A(Goods.Launcher,2), A(Goods.Missile,16)),
            new("Корабль-носитель", "XL", Duty.Escort, 240, 130, 32, 6, 6, A(Goods.Turret,6), A(Goods.Launcher,2), A(Goods.Missile,24), A(Goods.Kit,5)),
            new("Нефтяной шахтёр", "S", Duty.Oil, 40, 169, 5, 1, 1, A(Goods.Probe))
        };
        public static FacilityPlan For(Site kind) => Sites[(int)kind];
        public static ShipPlan For(Hull hull) => Ships[(int)hull];
        public static int Source(int good)
        {
            for (int k=0; k<Sites.Length; k++)
                foreach (var line in Sites[k].lines)
                    if (line.product==good) return k;
            return -1;
        }
    }
}
