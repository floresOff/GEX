using System;
using System.Collections.Generic;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    [Serializable]
    public sealed class Beginnings
    {
        public int[] district, theme, endowment, imports, traffic, procurement, defense;
        public int changed, moved, borderA=-1, borderB=-1, climate;
        public int[] bloc, consent, pace;
        public bool Variable=>district!=null && district.Length==Atlas.Count;
    }

    public sealed partial class World
    {
        public Beginnings opening=new Beginnings();
        public static readonly string[] Climates={"Открытые порты","Хрупкое перемирие","Торговые блоки","Старая граница","Гонка за сырьём","Разрыв договоров"};
        public static readonly string[] Tendencies={"Экспансия","Консолидация","Свободный рынок","Сдерживание","Восстановление","Соперничество"};

        void VaryStart(Action<World> school)
        {
            opening=new Beginnings {
                theme=new int[Atlas.Nations],endowment=new int[Atlas.Nations],imports=new int[Atlas.Nations],
                traffic=new int[Atlas.Nations],procurement=new int[Atlas.Nations],defense=new int[Atlas.Nations]
            };
            var contexts=new List<int>{0,1,2,3,4,5};
            for(int i=0;i<Atlas.Nations;i++)
            {
                int index=Roll(contexts.Count);
                opening.theme[i]=contexts[index];contexts.RemoveAt(index);
                int[] stress={Fuel,Engine,Metal,Logic,Food,Cell,Ice,Gas,Frame,Ore,Polymer,Chip,Battery};
                opening.imports[i]=stress[Roll(stress.Length)];
                opening.traffic[i]=Roll(3)-1;
                opening.procurement[i]=60+Roll(65);
                opening.defense[i]=Roll(3);
            }
            // Move, rather than mint, opening capital between the six treasuries.
            for(int i=0;i<18;i++)
            {
                int from=Roll(Atlas.Nations),to=Roll(Atlas.Nations),sum=120000+Roll(570000);
                if(bank[from]-sum>1450000 && bank[to]+sum<6000000)Transfer(from,to,sum);
            }
            for(int i=0;i<Atlas.Nations;i++)opening.endowment[i]=(int)bank[i];
            // The game always starts under Atlas.Rulers. Only the offline school
            // provides a callback for exercises with counterfactual borders.
            school?.Invoke(this);
            opening.district=(int[])rulers.Clone();
            // The six capitals, main gates, orbital geometry and the ring are canonical.
            // New histories redistribute local companies and production capacity.
            var factories=new List<Station>();
            foreach(var s in sites)if(s.id>=Atlas.Count && s.kind!=Site.Solar && s.Plan.lines.Length>0)factories.Add(s);
            int pairs=15+Roll(24);
            for(int i=0;i<pairs;i++)
            {
                var a=factories[Roll(factories.Count)];var b=factories[Roll(factories.Count)];
                if(a.kind==b.kind || a.sector==b.sector)continue;
                bool conflict=false;
                foreach(var s in sites)
                    if(s.sector==a.sector && s.kind==b.kind || s.sector==b.sector && s.kind==a.kind){conflict=true;break;}
                if(conflict)continue;
                var kind=a.kind;a.kind=b.kind;b.kind=kind;
                a.name=a.Plan.name+" «"+Atlas.Harbors[a.sector]+"»";
                b.name=b.Plan.name+" «"+Atlas.Harbors[b.sector]+"»";
                opening.moved+=2;
            }
            DiplomacyAtFounding();
        }

        // Old treaties, trading blocs and unresolved claims shape different first
        // sessions. No date, enemy, decision or outcome is scheduled in advance.
        void DiplomacyAtFounding()
        {
            int n=Atlas.Nations;
            int mode=opening.climate=Roll(Climates.Length);
            opening.bloc=new int[n];opening.consent=new int[n];opening.pace=new int[n];
            var shuffled=new List<int>{0,0,1,1,2,2};
            for(int i=0;i<n;i++)
            {
                int slot=Roll(shuffled.Count);
                opening.bloc[i]=shuffled[slot];shuffled.RemoveAt(slot);
                int theme=opening.theme[i];
                opening.pace[i]=382+Roll(493)+(theme==4?121:theme==5?-61:0);
                opening.consent[i]=84+Roll(23)+(theme==1 || theme==4?10:theme==5?-5:0);
            }
            int worst=100;
            foreach(var t in treaties)
            {
                bool close=false;
                for(int s=0;s<Atlas.Count;s++)if((rulers[s]==t.b && Adjacent(t.a,s)) ||
                    (rulers[s]==t.a && Adjacent(t.b,s))){close=true;break;}
                bool partner=opening.bloc[t.a]==opening.bloc[t.b];
                int value=Roll(91)-39;
                if(mode==0)value+=23;
                if(mode==1)value-=7;
                if(mode==2)value+=partner?54:-13;
                if(mode==3 && close)value-=11;
                if(mode==4 && opening.imports[t.a]==opening.imports[t.b])value-=33;
                if(mode==5)value-=22;
                if(partner && mode!=2)value+=20;
                t.value=Clamp(value,-78,79);
                t.legacy=t.value;
                if(mode==1 && t.value<12 && Roll(100)<76)
                {
                    t.truce=Day*(12+Roll(58));t.reason="Соглашение о прекращении огня";
                }
                else if(t.value>=24 && (mode==0 || mode==2 && partner || Roll(4)==0))
                {
                    t.freeUntil=Day*(24+Roll(79));t.reason="Льготный транзит";
                }
                if(!close || t.value>=-13 || t.truce>tick)continue;
                int tension=Math.Max(0,-t.value-10);
                t.strainA=Roll(tension+1);t.strainB=Roll(tension+1);
                t.reason="Нерешённый пограничный спор";
                if(t.value>=worst)continue;
                worst=t.value;opening.borderA=t.a;opening.borderB=t.b;
            }
        }

        void SetAgenda(Government cabinet)
        {
            if(!opening.Variable)return;
            int flavour=opening.theme[cabinet.id];
            int turn=25/Math.Max(1,cabinet.mandate);
            int Tilt(int n,int a)=>Clamp(n+a,8,98);
            switch(flavour)
            {
                case 0:cabinet.expansion=Tilt(cabinet.expansion,turn);cabinet.caution=Tilt(cabinet.caution,-turn/2);break;
                case 1:cabinet.expansion=Tilt(cabinet.expansion,-turn);cabinet.caution=Tilt(cabinet.caution,turn);break;
                case 2:cabinet.commerce=Tilt(cabinet.commerce,turn);cabinet.resolve=Tilt(cabinet.resolve,-turn/2);break;
                case 3:cabinet.resolve=Tilt(cabinet.resolve,turn);cabinet.caution=Tilt(cabinet.caution,turn/2);break;
                case 4:cabinet.commerce=Tilt(cabinet.commerce,turn/2);cabinet.expansion=Tilt(cabinet.expansion,-turn/2);break;
                case 5:cabinet.caution=Tilt(cabinet.caution,-turn);cabinet.resolve=Tilt(cabinet.resolve,turn/2);break;
            }
        }
        void SeedStocks(Station s)
        {
            int stress=opening.imports[s.owner];
            for(int g=0;g<Count;g++)
            {
                if(s.stock[g]<=0)continue;
                int cover=g==stress?20+Roll(20):opening.procurement[s.owner]+Roll(21)-10;
                s.stock[g]=Math.Min(s.target[g],s.stock[g]*cover/100);
            }
        }
    }
}
