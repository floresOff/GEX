using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        public bool ArchiveVisible {get; private set;}
        int archiveSelection=-1,archiveSeed,archiveKind;
        readonly List<string> worlds=new();
        readonly List<(int id,string seed,int time,string kind)> moments=new();
        readonly List<int> visibleMoments=new();
        static readonly string[] archiveTabs={"Последние","По годам","События","Все записи"};
        public void CloseArchive()=>ArchiveVisible=false;

        void ShowArchive()
        {
            game.FindArchives();
            archiveSeed=archiveKind=0;
            worlds.Clear();worlds.Add("Все миры");
            moments.Clear();
            for(int i=0;i<game.archiveFiles.Length;i++)
            {
                string name=Path.GetFileNameWithoutExtension(game.archiveFiles[i]);
                string[] parts=name.Split('-');
                if(parts.Length!=3 || !int.TryParse(parts[1],out int time) || time<0)continue;
                moments.Add((i,parts[0],time,parts[2]));
                if(!worlds.Contains(parts[0]))worlds.Add(parts[0]);
            }
            FilterArchive(0,0);
            ArchiveVisible=true;
        }

        void FilterArchive(int direction,int kind)
        {
            archiveSeed=(archiveSeed+worlds.Count+direction)%worlds.Count;
            archiveKind=kind;
            archiveSelection=-1;scroll[2]=0;
            visibleMoments.Clear();
            for(int source=1;source<worlds.Count;source++)
            {
                if(archiveSeed>0 && source!=archiveSeed)continue;
                var seed=worlds[source];
                int recent=-1;
                for(int i=0;i<moments.Count;i++)
                {
                    var item=moments[i];
                    if(item.seed!=seed)continue;
                    if(kind==0)
                    {
                        if(recent<0 || item.time>moments[recent].time)recent=i;
                    }
                    else if(kind==3 || (item.kind=="report")==(kind==1))visibleMoments.Add(i);
                }
                if(recent>=0)visibleMoments.Add(recent);
            }
        }

        void Archive()
        {
            clicks.Clear();wheels.Clear();
            float x=(w-882)/2,y=(h-680)/2;
            Box(0,0,w,h,new Color32(2,7,16,226));
            Box(x,y,882,680,paper);Box(x,y,4,680,cyan);
            x+=30;
            Head(x,y+42,"Архив миров",822,visibleMoments.Count+" / "+moments.Count);
            Copy(x,y+93,820,"Выбери мир и дату. Партия откроется на паузе. Её можно продолжить и сохранить отдельно. Личный слот пилота и исходный снимок останутся без изменений.",16,2,white);
            Btn(x,y+144,46,"‹",()=>FilterArchive(-1,archiveKind),false,37,cyan,21);
            Btn(x+51,y+144,181,archiveSeed==0?worlds[0]:"Мир "+worlds[archiveSeed],()=>FilterArchive(1,archiveKind),false,37,white);
            Btn(x+237,y+144,46,"›",()=>FilterArchive(1,archiveKind),false,37,cyan,21);
            for(int i=0;i<archiveTabs.Length;i++)
            {
                int id=i;
                Btn(x+300+132*i,y+144,126,archiveTabs[i],()=>FilterArchive(0,id),archiveKind==i,37,cyan,16);
            }
            Text(x+12,y+212,"МИР",14,dim);
            Text(x+157,y+212,"ИГРОВАЯ ДАТА",14,dim);
            Text(x+383,y+212,"МОМЕНТ",14,dim);
            ListArea(2,x,y+232,822,336,55,visibleMoments.Count,(i,top)=>
            {
                var item=moments[visibleMoments[i]];
                string title=item.kind switch
                {
                    "convoy"=>"Конвой в пути","battle"=>"Первый бой","border"=>"Новая граница",
                    "workshop"=>"Разборка корабля","rights"=>"Добыча по договору",
                    "raid"=>"Обстрел станции","cargo"=>"Потеря груза","ruins"=>"Разрушение","rebuilt"=>"Восстановление",
                    "signals"=>"Прогноз грузопотока","miss"=>"Ошибка прогноза","warning"=>"Скрытая мина",
                    "intercept"=>"Атака у перехода","ambush"=>"Налёт по данным зонда","company"=>"Компания и флот",
                    "report"=>item.time>0 && item.time%Sim.Year==0?"Итоги года "+item.time/Sim.Year:"Состояние мира",
                    _=>"Снимок"
                };
                int entry=item.id;
                Row(x,top,822,55,archiveSelection==entry,()=>archiveSelection=entry);
                Text(x+12,top+27,item.seed,17,cyan,Left,132);
                Text(x+157,top+27,Sim.Calendar(item.time),17,white,Left,215);
                Text(x+383,top+27,title,16,item.kind=="battle"||item.kind=="border"?amber:dim,Left,252);
                Btn(x+655,top+8,151,"Открыть",()=>game.InspectArchive(entry),archiveSelection==entry,37,cyan);
            });
            if(Time.unscaledTime<game.feedbackUntil)Text(x,y+586,game.feedback,15,amber,Left,817);
            Btn(x,y+610,225,"Esc   Закрыть",CloseArchive);
            if(game.Observing)Btn(x+482,y+610,340,"Вернуться в основную игру",game.ReturnToCampaign,false,39,amber);
        }
    }
}
