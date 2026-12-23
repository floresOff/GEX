using System.IO;
using UnityEngine;
using Sim=Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        public bool ArchiveVisible {get; private set;}
        int archiveSelection=-1;
        public void CloseArchive()=>ArchiveVisible=false;
        void ShowArchive()
        {
            game.FindArchives();
            archiveSelection=-1;scroll[2]=0;
            ArchiveVisible=true;
        }
        void Archive()
        {
            clicks.Clear();wheels.Clear();
            float x=(w-847)/2,y=(h-633)/2;
            Box(0,0,w,h,new Color32(2,7,16,226));
            Box(x,y,847,633,paper);Box(x,y,4,633,cyan);
            x+=30;
            Head(x,y+42,"Архив миров",786,game.archiveFiles.Length+" записей");
            Copy(x,y+98,780,"Открывается отдельная партия на паузе. Снимок останется без изменений. Для своей версии этого мира используй F5 и F9. Автосохранение основной игры останется отдельно.",16,2,white);
            Text(x+12,y+168,"МИР",14,dim);
            Text(x+157,y+168,"ИГРОВАЯ ДАТА",14,dim);
            Text(x+383,y+168,"МОМЕНТ",14,dim);
            ListArea(2,x,y+190,786,323,55,game.archiveFiles.Length,(i,top)=>
            {
                string name=Path.GetFileNameWithoutExtension(game.archiveFiles[i]);
                string[] parts=name.Split('-');
                if(parts.Length!=3 || !int.TryParse(parts[1],out int time) || time<0)return;
                string title=parts[2] switch
                {
                    "convoy"=>"Конвой в пути","battle"=>"Первый бой","report"=>"Состояние мира",_=>"Снимок"
                };
                Row(x,top,786,55,archiveSelection==i,()=>archiveSelection=i);
                Text(x+12,top+27,parts[0],17,cyan,Left,132);
                Text(x+157,top+27,Sim.Calendar(time),17,white,Left,215);
                Text(x+383,top+27,title,16,parts[2]=="battle"?amber:dim,Left,223);
                Btn(x+627,top+8,151,"Открыть",()=>game.InspectArchive(i),archiveSelection==i,37,cyan);
            });
            if(Time.unscaledTime<game.feedbackUntil)Text(x,y+527,game.feedback,15,amber,Left,786);
            Btn(x,y+560,225,"Esc   Закрыть",CloseArchive);
            if(game.Observing)Btn(x+446,y+560,340,"Вернуться в основную игру",game.ReturnToCampaign,false,39,amber);
        }
    }
}
