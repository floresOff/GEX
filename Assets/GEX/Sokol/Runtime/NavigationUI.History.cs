using System;
using System.Collections.Generic;
using UnityEngine;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim=Gex.Universe.World;
using Record=Gex.Universe.Snapshot;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        int chronicleTab, chartNation, chartWindow, chartMetric, chartGood=Goods.Fuel, chosenWar, eventFilter, selectedEntry=-1;
        readonly List<int> records=new();
        static readonly string[] chronicleTabs={"Графики","Войны","События","Итоги"};
        static readonly string[] measures={"Казна","Корабли","Города","Сектора","Цены"};
        static readonly string[] eventFilters={"Все","Политика","Границы","Экономика","Налёты и потери","Разведка"};
        static readonly string[] spans={"30 суток","Год","Всё время"};
        void ResetChronicle()
        {
            chronicleTab=chartNation=chartMetric=chosenWar=eventFilter=0;
            chartWindow=1;selectedEntry=-1;chartGood=Goods.Fuel;
        }
        void ReadHistory(int tab)
        {
            chronicleTab=tab;
            scroll[0]=scroll[1]=0;
            selectedEntry=-1;
            if(tab==1)chosenWar=sim.wars.Count;
            if(tab==3 && chartMetric>3)chartMetric=0;
        }
        public void OpenWar(int id)
        {
            Go(Page.History); ReadHistory(1);chosenWar=id;
            scroll[0]=Mathf.Max(0,sim.wars.Count-id-1);
        }
        public void OpenHistory(int tab=0)
        {
            Go(Page.History); ReadHistory(tab);
        }
        void ChroniclePage()
        {
            Head(40,181,"Хроника",278,"№ "+sim.seed);
            for(int i=0;i<chronicleTabs.Length;i++)
            {
                int id=i;
                Btn(36+i*72,218,69,chronicleTabs[i],()=>ReadHistory(id),chronicleTab==id,35,cyan,14);
            }
            float x=X+20,b=Mid-40,r=Right+20;
            if(chronicleTab==0)WorldCharts(x,b,r);
            else if(chronicleTab==1)Campaigns(x,b,r);
            else if(chronicleTab==2)Decisions(x,b,r);
            else WorldCharts(x,b,r);
        }
        long Value(Record s,int f)=>chartMetric switch
        {
            0=>s.bank[f],1=>s.fleet[f],2=>s.service[f],3=>s.districts[f],_=>s.Hundredths(chartGood)
        };
        string Unit(long amount,bool scaled=false)
        {
            if(chartMetric==4)return (amount/100.0).ToString("0.00").Replace('.',',')+(scaled?"":" кр.");
            if(scaled && chartMetric==0 && Math.Abs(amount)>=1000000)
                return (amount/1e6).ToString("0.##")+" млн";
            if(scaled && chartMetric==0 && Math.Abs(amount)>9999)return (amount/1e3).ToString("0.#")+" тыс.";
            return amount.ToString("N0")+(chartMetric==2?"%":!scaled && (chartMetric==0 || chartMetric==4)?" кр.":"");
        }
        Color FactionInk(int f)=>Color.Lerp(Factions[f],white,.28f);

        void WorldCharts(float x,float b,float r)
        {
            bool compare=chronicleTab==3;
            bool market=chartMetric==4;
            int n=chartNation;
            var rows=sim.almanac;
            int last=rows.Count-1,first=0;
            int cutoff=chartWindow==2?0:Mathf.Max(0,sim.tick-(chartWindow==0?Sim.Day*30:Sim.Year));
            while(first<last && rows[first].tick<cutoff)first++;
            Record end=rows[last],start=rows[first];
            float left=x+92, right=x+b-6, top=compare?334:376, bottom=End-206;
            float XPos(int time)=>left+(right-left)*Mathf.Clamp01((time-start.tick)/(float)Math.Max(1,end.tick-start.tick));
            int hover=last;
            if(new Rect(left,top,right-left,bottom-top).Contains(mouse))
                for(int i=first;i<last;i++)
                    if(Mathf.Abs(XPos(rows[i].tick)-mouse.x)<Mathf.Abs(XPos(rows[hover].tick)-mouse.x))hover=i;
            var detail=rows[hover];
            if(!market)
            {
                Text(41,286,compare?Sim.Calendar(detail.tick,false):"ФРАКЦИЯ",14,dim);
                Text(317,286,measures[chartMetric].ToUpperInvariant(),14,dim,RightAlign);
                for(int i=0;i<Atlas.Nations;i++)
                {
                    int id=i;
                    float y=306+i*52;
                    var c=FactionInk(i);
                    Row(32,y,296,52,id==n,()=>chartNation=id,c);
                    Box(46,y+22,9,9,c);
                    Text(68,y+25,Atlas.States[i],17,white,Left,70);
                    Text(315,y+25,Unit(Value(compare?detail:end,i)),17,id==n?white:dim,RightAlign,172);
                }
                if(game.archiveFiles.Length>0)Btn(40,End-110,278,"Архив миров",ShowArchive,false,39,amber);
                Btn(40,End-59,278,"Открыть бюджет фракции",()=>{Go(Page.Council);budgetNation=chartNation;},false,39,FactionInk(n));
            }
            else
            {
                ListArea(0,32,271,296,End-286,43,Goods.Count,(i,y)=>
                {
                    Row(32,y,296,43,i==chartGood,()=>chartGood=i);
                    Text(45,y+22,Goods.Name[i],15,white,Left,201);
                    Text(312,y+22,Unit(end.Hundredths(i),true),15,mint,RightAlign,76);
                });
            }

            var color=market?mint:FactionInk(n);
            Head(x,181,compare?"Сравнение фракций":market?Goods.Name[chartGood]:Atlas.NationsLong[n],
                b,Sim.Calendar(compare?detail.tick:end.tick,false),color);
            int options=compare?4:measures.Length;
            for(int i=0;i<options;i++)
            {
                int id=i;
                Btn(x+b/options*i,218,b/options-4,measures[i],()=>{chartMetric=id;scroll[0]=id==4?Mathf.Max(0,chartGood-3):0;},
                    chartMetric==i,35,cyan,16);
            }
            string metric=chartMetric switch
            {
                0=>"Кредиты на счетах",1=>"Корабли в строю",2=>"Снабжение городов",
                3=>"Секторы под контролем",_=>"Цена за единицу"
            };
            Text(x,287,metric,16,dim);
            if(market)
            {
                Box(x+b-256,286,23,2,mint);Text(x+b-225,287,"Сделки",14,mint);
                Box(x+b-135,286,23,2,amber);Text(x+b-104,287,"Ориентир",14,amber,Left,104);
            }
            long now=Value(end,n),diff=now-Value(start,n);
            if(compare)
            {
                Text(x+b,285,Atlas.States[n]+"   "+(diff>0?"+":"")+Unit(diff),17,color,RightAlign,b*.52f);
            }
            else
            {
                Text(x,327,Unit(now),29,white,Left,b*.6f);
                Text(x+b,327,(diff>0?"+":"")+Unit(diff),20,diff<0?amber:diff==0?dim:mint,RightAlign,b*.43f);
            }
            long min=long.MaxValue,max=long.MinValue;
            for(int f=compare?0:n;f<(compare?Atlas.Nations:n+1);f++)
            for(int i=first;i<=last;i++)
            {
                var value=Value(rows[i],f);
                min=Math.Min(min,value);max=Math.Max(max,value);
            }
            long padding=Math.Max(1,(max-min)/10);
            min=Math.Max(0,min-padding);max+=padding;
            if(chartMetric==2)max=Math.Min(100,max);
            if(max<=min)max=min+1;
            float YPos(long v)=>bottom-(bottom-top)*(v-min)/(max-min);
            for(int i=0;i<=3;i++)
            {
                long v=min+(max-min)*i/3;
                if(i!=0 && v==min+(max-min)*(i-1)/3)continue;
                float y=YPos(v);
                Text(left-12,y,Unit(v,true),14,dim,RightAlign,82);
                Box(left,y,right-left,1,faint);
            }
            foreach(var war in sim.wars)
            {
                if(!market && war.attacker!=n && war.defender!=n)continue;
                int until=war.Active?end.tick:war.end;
                if(until<start.tick || war.start>end.tick)continue;
                float a=XPos(war.start);
                float length=XPos(until)-a;
                Box(length<3?a-3:a,top,Mathf.Max(3,length),bottom-top,Fade(bad,length<3?.68f:.2f));
            }
            void Trace(int f,bool highlight)
            {
                Vector2 previous=default;
                Color ink=highlight?color:Fade(FactionInk(f),.82f);
                for(int i=first;i<=last;i++)
                {
                    var s=rows[i];
                    var point=new Vector2(XPos(s.tick),YPos(Value(s,f)));
                    if(i>first)
                    {
                        bool ask=market && (s.volume[chartGood]==0 || rows[i-1].volume[chartGood]==0);
                        if(chartMetric==3 && point.y!=previous.y)
                        {
                            var turn=new Vector2(point.x,previous.y);
                            Line(previous,turn,ink,highlight?2.8f:1.6f);
                            previous=turn;
                        }
                        Line(previous,point,ask?amber:ink,highlight?2.4f:1.5f);
                    }
                    previous=point;
                }
                if(compare && !highlight)
                {
                    var at=new Vector2(XPos(detail.tick),YPos(Value(detail,f)));
                    Box(at.x-2,at.y-2,5,5,ink);
                }
            }
            if(compare)for(int f=0;f<Atlas.Nations;f++)if(f!=n)Trace(f,false);
            Trace(n,true);
            var mark=new Vector2(XPos(detail.tick),YPos(Value(detail,n)));
            Box(mark.x,top,1,bottom-top,Fade(color,.55f));
            Circle(mark,5,color,10,3);
            Text(left,bottom+24,Sim.Calendar(start.tick,false),14,dim);
            if(last>first)Text(right,bottom+24,Sim.Calendar(end.tick,false),14,dim,RightAlign);
            Text(x,bottom+61,first==last?"Ежедневные замеры появятся с полуночи":
                (compare?Atlas.States[n]+"   /   ":"")+Sim.Calendar(detail.tick,false)+"    /    "+Unit(Value(detail,n)),16,color,Left,b-190);
            Box(x+b-160,bottom+55,12,12,Fade(bad,.72f));
            Text(x+b-137,bottom+61,market?"Все войны":"Войны "+Atlas.States[n],15,dim,Left,137);
            Text(x,bottom+96,market?(detail.volume[chartGood]>0?"По сделкам за сутки · продано "+detail.volume[chartGood].ToString("N0")+" ед.":
                "Нет сделок за сутки · ориентир по рынку"):compare?"Выбери фракцию слева. Наведи курсор на график, чтобы сравнить в эту дату.":"Замер в полночь. Наведи курсор на линию, чтобы выбрать дату.",15,dim,Left,b);
            for(int i=0;i<spans.Length;i++)
            {
                int id=i;
                Btn(x+i*b/3,End-59,b/3-5,spans[i],()=>chartWindow=id,chartWindow==i,39);
            }
            if(compare)FleetTotals(r);
            else WorldTotals(r);
        }

        void FleetTotals(float r)
        {
            var l=sim.ledger;
            Head(r,181,"Служба флота",317,"С начала");
            PairLine(r,238,317,"Построено судов",l.launches.ToString("N0"),mint);
            PairLine(r,273,317,"Списано", (l.retirements-l.wrecks).ToString("N0"));
            PairLine(r,308,317,"Уничтожено",l.wrecks.ToString("N0"),l.wrecks>0?amber:dim);
            PairLine(r,343,317,"Всего в строю",sim.ActiveShips.Count.ToString("N0"));
            Head(r,400,"Ремонтные доки",317);
            PairLine(r,456,317,"Заменено модулей",l.overhauls.ToString("N0"),cyan);
            PairLine(r,488,317,"Ремонты корпуса",l.repairs.ToString("N0"));
            PairLine(r,520,317,"Возврат модулей",l.reclaimed.ToString("N0"));
            PairLine(r,552,317,"Платежи за детали",Money(l.serviceRevenue));
            int due=0,underWay=0;
            foreach(var v in sim.ActiveShips)
            {
                if(v.owner!=Atlas.Player && v.WearPercent>=100)due++;
                if(v.task==Activity.Service || v.task==Activity.Decommission)underWay++;
            }
            PairLine(r,594,317,"Сейчас пора на ТО",due.ToString(),due>0?amber:mint);
            PairLine(r,626,317,"К ремонтным докам",underWay.ToString());
            Btn(r,End-59,317,"Показать корабли",()=>OpenFlights(5),false,39,cyan);
        }

        void WorldTotals(float r)
        {
            var l=sim.ledger;
            int fighting=0;
            foreach(var w in sim.wars)if(w.Active)fighting++;
            Head(r,181,"Состояние мира",317,"День "+sim.Date);
            PairLine(r,238,317,"Станции и стройки",sim.sites.Count.ToString("N0"));
            PairLine(r,273,317,"В строю",sim.ActiveShips.Count.ToString("N0")+" кор.");
            PairLine(r,308,317,"Жители",sim.people.Count.ToString("N0"));
            PairLine(r,343,317,"Активные фронты",fighting.ToString(),fighting>0?bad:mint);
            Head(r,400,"С начала партии",317);
            PairLine(r,456,317,"Перевозки",l.voyages.ToString("N0"));
            PairLine(r,488,317,"Циклы выпуска",l.batches.ToString("N0"));
            PairLine(r,520,317,"Переезды",l.migrations.ToString("N0"));
            PairLine(r,552,317,"Конвои",l.convoys.ToString("N0"));
            PairLine(r,584,317,"Уничтожено",l.wrecks.ToString("N0"),l.wrecks>0?amber:dim);
            PairLine(r,616,317,"Смена границ",l.annexations.ToString("N0"));
            Btn(r,End-59,317,"Кампании   /   "+sim.wars.Count,()=>ReadHistory(1),false,39,amber);
        }

        string TreatyEffect(War w)
        {
            if(w.result!=Settlement.Success)return "";
            return w.claim switch
            {
                Claim.Mining=>"Добыто по лицензии · "+w.unitsMined.ToString("N0")+" ед.",
                Claim.Trade=>"Оборот по договору · "+Money(w.tradeUnderTerms),
                Claim.Security=>"Рейсы через узел · "+w.protectedTransits.ToString("N0"),
                _=>"Сейчас контролирует "+Atlas.States[sim.rulers[w.sector]]
            };
        }
        void Campaigns(float x,float b,float r)
        {
            if(sim.wars.Count==0)
            {
                Head(40,297,"Военные кампании",278,"0");
                Copy(40,348,278,"Со дня выпуска боевых операций не было. Следи за решениями советов и конфликтами на границах.",16,6);
                Head(x,181,"Напряжённость на границах",b);
                Text(x,233,"Отношения",16,dim);
                Text(x+b,233,"Давление сторон   /   100",16,dim,RightAlign);
                ListArea(0,x,260,b,End-271,55,sim.treaties.Count,(i,y)=>
                {
                    var t=sim.treaties[i];
                    Row(x,y,b,55,false,()=>{Go(Page.Council);pair=i;scroll[0]=Mathf.Max(0,i-2);});
                    Text(x+9,y+20,Atlas.States[t.a]+"   /   "+Atlas.States[t.b],16,white);
                    Text(x+b*.5f,y+20,sim.Relation(t),15,Tone(t.value),Center,180);
                    Text(x+b-10,y+20,t.strainA+"    /    "+t.strainB,16,amber,RightAlign,134);
                    Gauge(x+10,y+39,b-20,Math.Max(t.strainA,t.strainB)*.01f,amber,4);
                });
                WorldTotals(r);return;
            }
            chosenWar=Mathf.Clamp(chosenWar,1,sim.wars.Count);
            ListArea(0,30,271,299,End-286,74,sim.wars.Count,(i,y)=>
            {
                var item=sim.wars[sim.wars.Count-i-1];
                Color c=item.Active?bad:item.result==Settlement.Success?amber:dim;
                Row(30,y,299,74,item.id==chosenWar,()=>chosenWar=item.id,c);
                Text(43,y+21,Atlas.Names[item.sector],17,white,Left,161);
                Text(312,y+21,Sim.Calendar(item.start,false),14,dim,RightAlign,103);
                Text(43,y+49,item.Sides,15,c,Left,165);
                Text(312,y+49,item.Active?"Идут бои":"Завершена",14,c,RightAlign,105);
            });
            var w=sim.wars[chosenWar-1];
            int a=w.attacker,d=w.defender;
            string result=w.result switch
            {
                Settlement.Success=>"Успех "+Atlas.States[a],Settlement.Repelled=>"Успех "+Atlas.States[d],
                Settlement.Negotiated=>"Переговоры",Settlement.Stalemate=>"Отвод сил",_=>"Идут бои"
            };
            Head(x,181,w.Name,b,result,w.Active?bad:mint);
            Text(x,241,w.Sides+"    /    "+Atlas.Names[w.sector],23,white,Left,b);
            Text(x,277,Sim.Calendar(w.start)+"    —    "+(w.Active?"по настоящее время":Sim.Calendar(w.end)),17,dim,Left,b);
            Copy(x,315,b,w.motive,17,2,amber);
            float mid=x+b*.5f;
            float fraction=(1000+w.balance)/2000f;
            Text(x,388,Atlas.States[a]+"   наступление",16,FactionInk(a));
            Text(x+b,388,"оборона   "+Atlas.States[d],16,FactionInk(d),RightAlign);
            Text(mid,388,Sign(w.balance),16,white,Center,100);
            Box(x,415,b,8,FactionInk(d));
            Box(x,415,b*fraction,8,FactionInk(a));
            Box(mid-1,409,2,20,white);
            Text(x,448,"Преимущество наступающих при положительной оценке",14,dim,Left,b);
            Head(x,493,w.Active?"Операция":"Условия мира",b,"За   "+w.yes+" из 3");
            Copy(x,546,b,w.Active?"За контроль переходов сражаются корабли, прибывшие со складов снабжения. При преимуществе в 1 000 очков сторона может добиться своих условий.":w.terms,17,4,white);
            Text(x,653,TreatyEffect(w),16,mint,Left,b);
            Btn(x,End-59,b*.49f,"Сектор   /   "+Atlas.Names[w.sector],()=>OpenSector(w.sector),false,39,cyan);
            Btn(x+.51f*b,End-59,b*.49f,"Договор сторон",()=>
            {
                Go(Page.Council);pair=sim.treaties.IndexOf(sim.Pair(a,d));scroll[0]=Mathf.Max(0,pair-2);
            });
            Head(r,181,"Военная сводка",317,"№ "+w.id);
            Text(r+201,235,Atlas.States[a],16,FactionInk(a),Center,90);
            Text(r+279,235,Atlas.States[d],16,FactionInk(d),Center,75);
            void Stat(float y,string label,int one,int two)
            {
                Text(r,y,label,15,dim,Left,161);
                Text(r+201,y,one.ToString("N0"),16,white,Center,77);
                Text(r+279,y,two.ToString("N0"),16,white,Center,77);
            }
            Stat(275,"Боевые вылеты",w.sortiesA,w.sortiesB);
            Stat(314,"Потери кораблей",w.lossesA,w.lossesB);
            Stat(353,"Пик сил",w.peakA,w.peakB);
            Stat(392,"Оценка, кр.",w.costA,w.costB);
            PairLine(r,443,317,"Расход ракет",w.ammunition.ToString("N0"));
            PairLine(r,477,317,"Снабжение",w.supplies.ToString("N0")+" ед.");
            Head(r,529,"Базы снабжения",317);
            void Depot(int faction,float y)
            {
                var site=sim.sites[w.Depot(faction)];
                Btn(r,y,317,Atlas.States[faction]+"    /    "+Atlas.Names[site.sector],()=>Inspect(site.id),false,38,FactionInk(faction));
            }
            Depot(a,572);Depot(d,617);
            Btn(r,End-59,317,"Флот в секторе",()=>{Go(Page.Fleet);sector=w.sector;fleetMode=1;vessel=-1;});
        }

        static string EventName(LandmarkEvent kind)=>kind switch
        {
            LandmarkEvent.Alliance=>"Союз",LandmarkEvent.Border=>"Граница",LandmarkEvent.War=>"Война",
            LandmarkEvent.Industry=>"Вложения",LandmarkEvent.Treasury=>"Финансы",LandmarkEvent.Supply=>"Снабжение",
            LandmarkEvent.Recon=>"Зонд",LandmarkEvent.Mine=>"Мина",LandmarkEvent.Sweep=>"Патруль",
            LandmarkEvent.Ambush=>"Перехват",LandmarkEvent.Warning=>"Угроза",LandmarkEvent.Recovery=>"Помощь",
            LandmarkEvent.Import=>"Поставка",LandmarkEvent.Outage=>"Авария",LandmarkEvent.Raid=>"Налёт",
            LandmarkEvent.Sinking=>"Потеря",LandmarkEvent.Rebuilt=>"Ремонт",LandmarkEvent.Ceasefire=>"Мир",LandmarkEvent.Mandate=>"Выборы",LandmarkEvent.Ultimatum=>"Требование",_=>"Совет"
        };
        bool VisibleRecord(StrategicEvent item)
        {
            if(game.Observing || item.nation==Atlas.Player)return true;
            if(item.kind==LandmarkEvent.Recon)
                return sim.relays.Exists(r=>r.id==item.value && (r.seen&(1<<Atlas.Player))!=0);
            if(item.kind==LandmarkEvent.Mine)
                return sim.hazards.Exists(c=>c.id==item.value && c.Known(Atlas.Player));
            return true;
        }

        bool Matches(LandmarkEvent kind)=>eventFilter switch
        {
            1=>kind==LandmarkEvent.Alliance || kind==LandmarkEvent.Mandate || kind==LandmarkEvent.Ultimatum,
            2=>kind==LandmarkEvent.War || kind==LandmarkEvent.Ceasefire || kind==LandmarkEvent.Border,
            3=>kind==LandmarkEvent.Industry || kind==LandmarkEvent.Treasury || kind==LandmarkEvent.Supply ||
                kind==LandmarkEvent.Import || kind==LandmarkEvent.Recovery,
            4=>kind==LandmarkEvent.Outage || kind==LandmarkEvent.Raid || kind==LandmarkEvent.Sinking ||
                kind==LandmarkEvent.Rebuilt || kind==LandmarkEvent.Ambush,
            5=>kind==LandmarkEvent.Recon || kind==LandmarkEvent.Mine || kind==LandmarkEvent.Warning ||
                kind==LandmarkEvent.Sweep || kind==LandmarkEvent.Ambush,
            _=>true
        };
        void Decisions(float x,float b,float r)
        {
            Head(40,297,"События",278,sim.historyCount.ToString("N0"));
            for(int i=0;i<eventFilters.Length;i++)
            {
                int id=i;
                Btn(39,337+i*51,280,eventFilters[i],()=>{eventFilter=id;scroll[0]=0;selectedEntry=-1;},eventFilter==id,41);
            }
            Copy(40,664,278,"Последние 1024 события. Отчёты о войнах сохраняются за всю игру.",15,5);
            records.Clear();
            for(int i=sim.history.Count-1;i>=0;i--)
                if(Matches(sim.history[i].kind) && VisibleRecord(sim.history[i]))records.Add(i);
            Head(x,181,"События мира",b,records.Count.ToString("N0"));
            if(records.Count==0){Text(x,248,"Для этого фильтра пока нет записей",17,dim);WorldTotals(r);return;}
            if(selectedEntry<0 || selectedEntry>=sim.history.Count || !records.Contains(selectedEntry))selectedEntry=records[0];
            ListArea(0,x,216,b,End-231,87,records.Count,(i,y)=>
            {
                int index=records[i];var entry=sim.history[index];
                var c=entry.kind==LandmarkEvent.War?bad:entry.kind==LandmarkEvent.Ceasefire?mint:entry.kind==LandmarkEvent.Border?amber:cyan;
                Row(x,y,b,87,selectedEntry==index,()=>selectedEntry=index,c);
                Text(x+13,y+19,Sim.Calendar(entry.tick),14,dim);
                Text(x+b-13,y+19,EventName(entry.kind).ToUpperInvariant(),14,c,RightAlign,196);
                Copy(x+13,y+45,b-31,entry.title,16,2,white);
            });
            var e=sim.history[selectedEntry];
            Head(r,181,EventName(e.kind),317,Sim.Calendar(e.tick,false));
            if(e.nation>=0)
            {
                Text(r,237,Atlas.NationsLong[e.nation],17,FactionInk(e.nation),Left,317);
                Text(r,277,Atlas.Names[e.sector],20,white,Left,317);
            }
            Copy(r,325,317,e.title,17,9,white);
            if(e.war>0)Btn(r,End-159,317,"К отчёту о войне",()=>OpenWar(e.war),true);
            else if(e.kind==LandmarkEvent.Mandate)Btn(r,End-159,317,"Профиль делегата",()=>Profile(e.value));
            if((uint)e.nation<Atlas.Nations)Btn(r,End-109,317,"Совет   /   "+Atlas.States[e.nation],()=>{Go(Page.Council);budgetNation=e.nation;});
            if(e.sector>=0)Btn(r,End-59,317,"Сектор   /   "+Atlas.Names[e.sector],()=>OpenSector(e.sector));
        }
    }
}
