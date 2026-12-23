using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        void Recruit(int shipId,int siteId)
        {
            Go(Page.Citizens);
            crewShip=shipId;crewSite=siteId;
            sector=crewSite>=0 ? sim.sites[crewSite].sector : sim.ships[crewShip].sector;
            personMode=2;
            person=-1;
        }
        void Citizens()
        {
            float x=X+20,b=Mid-40,r=Right+20;
            bool hire=crewShip>=0 || crewSite>=0;
            if(!Directory(hire))
            {
                Head(x,181,"Справочник",b);
                Copy(x,244,b,lookup.Trim().Length>0?"Совпадений нет. Попробуй ввести часть фамилии или номер без знака №.":
                    personMode==3?"Здесь появятся отмеченные жители и те, кому ты помог. Нажми «Отметить» в карточке.":"Свободных кандидатов в этом секторе сейчас нет. Попробуй после прибытия следующего рейса.",17,4,white);
                Btn(x,366,b,"Показать всех",()=>{personMode=0;ResetLookup();crewShip=crewSite=-1;scroll[0]=0;});
                return;
            }
            var p=sim.people[person];
            Head(x,181,p.name,b,"№ "+(p.id+1).ToString("0000"),mint);
            Portrait(p,x,220,174);
            float info=x+193, length=b-193;
            Text(info,235,Atlas.Species[p.race]+"    /    "+Years(p.age)+"    /    "+Atlas.States[p.faction],17,white,Left,length);
            PairLine(info,273,length,"Занятие",Sim.Jobs[(int)p.job]);
            PairLine(info,304,length,"Сектор",Names[sim.Location(p)],Civic(sim.Location(p)));
            PairLine(info,335,length,"Сбережения",Money(p.wealth));
            Text(info,376,"Дом  ·  "+sim.sites[p.home].name,15,dim,Left,length);
            Text(x,421,"СЕЙЧАС",14,dim);
            Btn(x+b-158,412,158,p.followed?"В избранном":"Отметить",()=>p.followed=!p.followed,p.followed,34,amber,15);
            Text(x,454,Sim.Motives[(int)p.plan],20,cyan,Left,b-152);
            Text(x,485,sim.Description(p),16,white,Left,b);
            if(sim.LookingForPassage(p) || sim.charter==p.id+1)
                Btn(x,510,b,"Пассажирский рейс",()=>OpenCharters(p.id),true);
            else if(p.ship>=0)Btn(x,510,b,"Показать корабль",()=>VesselPage(p.ship));
            else Btn(x,510,b,"Открыть станцию",()=>Inspect(p.station));
            Head(x,587,"Память",b);
            Copy(x,638,b,p.memory,16,2,white);
            Copy(x,End-49,b,p.previous,15,2);
            Head(r,181,"Характер",317);
            void Stat(string label,int value,int index)
            {
                float y=233+index*39;
                Text(r,y,label,15,dim,Left,159);
                Gauge(r+151,y-3,118,value/100f,index==4?amber:mint);
                Text(r+315,y,value.ToString(),16,white,RightAlign,44);
            }
            Stat("Навык",p.skill,0); Stat("Смелость",p.courage,1); Stat("Эмпатия",p.empathy,2);
            Stat("Амбиции",p.ambition,3); Stat("Усталость",p.fatigue,4);
            PairLine(r,428,317,"Отношение к вам",Sign(p.relation),Tone(p.relation));
            Head(r,476,"Связи",317);
            Btn(r,514,317,"Семья   /   "+sim.people[p.kin].name,()=>Profile(p.kin),false,35);
            if(p.friend>=0)Btn(r,556,317,"Знакомство   /   "+sim.people[p.friend].name,()=>Profile(p.friend),false,35);
            if(hire)
            {
                Text(r,627,crewSite>=0?"Вакансия управляющего":"Вакансия капитана",16,dim,Left,314);
                bool ok=p.ship<0 && p.preferred<0 && p.job==Profession.Local && sim.Location(p)==sector;
                int pay=sim.Wage(p,crewShip>=0?Profession.Captain:Profession.Director,Mathf.Max(crewShip,crewSite));
                Btn(r,End-60,317,"Нанять   ·   "+Money(pay)+"/сут.",!ok?null:()=>
                {
                    int target=crewShip,place=crewSite;
                    bool success=sim.Hire(p.id,target,place);
                    Check(success);
                    if(!success)return;
                    if(target>=0)VesselPage(target);
                    else Inspect(place);
                },true);
            }
            else if(p.employee>0)
            {
                PairLine(r,635,317,"Зарплата в сутки",Money(sim.Salary(p)),mint);
                Btn(r,End-60,317,"Управлять сотрудником",()=>StaffPage(p.id),true);
            }
            else if(sim.Applicant(p))
            {
                PairLine(r,635,317,"Ставка в резерве",Money(sim.Salary(p))+"/сут.",mint);
                Btn(r,End-60,317,"Предложить должность",()=>StaffPage(p.id),true);
            }
            else Copy(r,635,313,"Этот житель уже занят. Свободных специалистов можно найти в разделе «Компания».",15,4);
        }

        int budgetNation=-1;
        void Council()
        {
            float x=X+20,b=Mid-40,r=Right+20;
            Head(40,181,"Отношения",278,"Договоры");
            ListArea(0,30,215,299,End-230,45,sim.treaties.Count,(i,y)=>
            {
                var t=sim.treaties[i];
                Row(30,y,299,45,pair==i,()=>{pair=i;budgetNation=-1;},Tone(t.value));
                Text(43,y+21,Atlas.States[t.a]+"   /   "+Atlas.States[t.b],15,white,Left,113);
                Text(151,y+21,sim.Relation(t),14,Tone(t.value),Left,111);
                Text(314,y+21,Sign(t.value),15,dim,RightAlign,50);
            });
            var relation=sim.treaties[pair];
            if(budgetNation>=0) { Budget(budgetNation,x,b,r); return; }
            Head(x,181,Atlas.States[relation.a]+"     /     "+Atlas.States[relation.b],b,sim.Relation(relation),Tone(relation.value));
            Text(x,233,Atlas.NationsLong[relation.a],18,white,Left,b);
            Text(x,266,Atlas.NationsLong[relation.b],18,white,Left,b);
            float center=x+b*.5f;
            Box(x,308,b,5,faint); Box(center,303,2,15,dim);
            Box(center+Mathf.Min(0,b*relation.value/200),308,b*Mathf.Abs(relation.value)/200,5,Tone(relation.value));
            PairLine(x,347,b,"Отношения",Sign(relation.value),Tone(relation.value));
            PairLine(x,380,b,"Тариф",sim.Tariff(relation.a,relation.b)+"%");
            PairLine(x,413,b,"Оборот с последнего совета",Money(relation.flow));
            if(relation.war>0)
                Btn(x,431,b,"Открыть фронт    /    "+Atlas.Names[sim.wars[relation.war-1].sector],()=>OpenWar(relation.war),false,35,bad);
            else if(relation.truce>sim.tick)
                PairLine(x,446,b,"Перемирие до",DayTime(relation.truce),mint);
            else PairLine(x,446,b,"Напряжённость сторон",relation.strainA+"   /   "+relation.strainB,amber);
            Head(x,491,"Последний совет",b,relation.lastDecision==0?"—":relation.support+" из 6");
            Copy(x,544,b,relation.reason,16,2,white);
            PairLine(x,595,b,"Следующий совет",DayTime(sim.tick/300*300+300));
            Btn(x,622,b*.49f,"Бюджет  "+Atlas.States[relation.a]+"   ·   "+Money(sim.Available(relation.a)),()=>{budgetNation=relation.a;},false,35);
            Btn(x+b*.51f,622,b*.49f,"Бюджет  "+Atlas.States[relation.b]+"   ·   "+Money(sim.Available(relation.b)),()=>{budgetNation=relation.b;},false,35);
            Btn(x,End-57,b,sim.tick<sim.aidTime?"Новые переговоры через "+(sim.aidTime-sim.tick)+" с":"Профинансировать переговоры   −1 600 кр.",
                sim.tick<sim.aidTime?null:()=>Check(sim.Mediate(pair)),true);
            Head(r,181,"Представители",317);
            for(int seat=0;seat<6;seat++)
            {
                int faction=seat<3?relation.a:relation.b;
                var member=sim.people[sim.delegation[faction*3+seat%3]];
                int vote=relation.positions[seat];
                float y=219+seat*47;
                Row(r,y,317,47,false,()=>Profile(member.id));
                Text(r+7,y+22,Atlas.States[faction],14,dim,Left,48);
                Text(r+61,y+22,member.name,15,white,Left,190);
                Text(r+312,y+22,vote==0?"—":vote>0?"За":"Против",14,vote==0?dim:vote>0?mint:bad,RightAlign,62);
            }
            Head(r,533,"Ваша репутация",317);
            for(int n=0;n<Atlas.Nations;n++)
            {
                float dx=r+n%2*165,dy=590+n/2*40;
                Text(dx,dy,Atlas.States[n],15,dim);
                Text(dx+132,dy,Sign(sim.standing[n]),16,Tone(sim.standing[n]),RightAlign,80);
            }
        }
    }
}
