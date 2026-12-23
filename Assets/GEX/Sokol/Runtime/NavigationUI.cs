using UnityEngine;
using UnityEngine.InputSystem;
using Gex.Universe;
using static Gex.SectorNetwork;

namespace Gex
{
    // One screen transform for picking, cursor-anchored zoom and the rendered route.
    public sealed partial class NavigationUI
    {
        readonly SokolDemo game;
        FlightModel ship=>game.flight;
        readonly Color ink=new Color32(7,15,28,246), cyan=new Color32(81,222,247,255),
            dim=new Color32(178,203,222,255), amber=new Color32(255,189,86,255), white=new Color32(233,244,251,255);
        readonly Texture2D tile;
        readonly GUIStyle[] faces=new GUIStyle[256];
        readonly GUIContent glyphs=new GUIContent();
        string overflowHint;
        float w,h,scale,zoom=1;
        const float Side=320;
        Vector2 pan,mouse,down,startPan;
        bool drag;
        static readonly Vector2 chartCenter=new(-.75f,.8660254f);
        float unit=>Mathf.Min((w-Side-60)/15.5f,(h-170)/8.67f)*zoom;
        Vector2 origin=>new Vector2((w+Side)/2,h/2+6);
        Vector2 Project(Vector2 p)=>origin+pan+Vector2.Scale(p-chartCenter,new Vector2(1,-1))*unit;
        Vector2 Inverse(Vector2 p)=>chartCenter+Vector2.Scale((p-origin-pan)/unit,new Vector2(1,-1));
        Vector2 World(int s,Vector3 p)=>Project(Hex[s]+new Vector2(p.x,p.z)*(.83f/Radius));
        Vector2 Vertex(int i)=>new Vector2(Mathf.Cos(i*Mathf.PI/3),Mathf.Sin(i*Mathf.PI/3));
        static Color Fade(Color c,float a){c.a=a;return c;}
        public NavigationUI(SokolDemo game)
        {
            this.game=game;
            tile=new Texture2D(256,256,TextureFormat.RGBA32,false);
            var pixels=new Color32[256*256];
            for(int y=0;y<256;y++)for(int x=0;x<256;x++)
            {
                float dx=Mathf.Abs(x-127.5f)/128,dy=Mathf.Abs(y-127.5f)/128;
                float r=Mathf.Max(dy/.8660254f,dx+dy*.57735f);
                pixels[y*256+x]=new Color(1,1,1,Mathf.Clamp01((1-r)*128)*(.46f+r*r*.5f));
            }
            tile.SetPixels32(pixels);tile.Apply();
        }
        public void Dispose(){EndLookup(); glass?.Dispose(); Object.Destroy(tile);}
        public void Home(){pan=Vector2.zero;zoom=1;drag=false;FocusList(ship.target.sector);}
        void Dimensions()
        {
            scale=Mathf.Min(Screen.width/1440f,Screen.height/810f);
            w=Screen.width/scale;h=Screen.height/scale;
            var m=Mouse.current;
            if(m!=null){var p=m.position.ReadValue();mouse=new Vector2(p.x,Screen.height-p.y)/scale;}
        }
        void Box(float x,float y,float a,float b,Color c)
        {
            GUI.color=c;GUI.DrawTexture(new Rect(x,y,a,b),Texture2D.whiteTexture);
        }
        // Keep geometry and hit boxes in design units. Render glyphs at whole physical pixels
        // so the font atlas is sampled once, including at the default 1152 × 648 window.
        GUIStyle Face(int size)
        {
            int pixels=Mathf.Clamp(Mathf.RoundToInt(size*scale),scale>=.78f?13:11,127);
            int index=2*pixels+(size>=18?1:0);
            return faces[index]??=new GUIStyle(GUI.skin.label)
            {
                fontSize=pixels, wordWrap=false, richText=false,
                clipping=TextClipping.Clip,padding=new RectOffset(),margin=new RectOffset(),
                fontStyle=size>=18?FontStyle.Bold:FontStyle.Normal
            };
        }
        float Measure(string s,int size)
        {
            glyphs.text=s;
            return Face(size).CalcSize(glyphs).x/scale;
        }
        void Text(float x,float y,string value,int size,Color c,TextAnchor anchor=TextAnchor.MiddleLeft,float width=450)
        {
            if(string.IsNullOrEmpty(value) || width<1)return;
            var style=Face(size);
            style.alignment=anchor; style.normal.textColor=c;
            if(anchor==TextAnchor.MiddleCenter)x-=width/2;
            if(anchor==TextAnchor.MiddleRight)x-=width;
            if(value.Length*style.fontSize>width*scale && Measure(value,size)>width-1)
            {
                if(game.deskOpen && new Rect(x,y-size*.72f,width,size*1.44f).Contains(mouse))overflowHint=value;
                int lo=0,hi=value.Length;
                while(hi-lo>1)
                {
                    int n=(lo+hi)/2;
                    if(Measure(value.Substring(0,n)+"…",size)<=width-1)lo=n;else hi=n;
                }
                value=value.Substring(0,lo)+"…";
            }
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            GUI.color=Color.white;
            int half=style.fontSize;
            glyphs.text=value;
            GUI.Label(new Rect(Mathf.Round(x*scale),Mathf.Round(y*scale)-half,Mathf.Round(width*scale),2*half),glyphs,style);
            GUI.matrix=matrix;
        }
        void Line(Vector2 a,Vector2 b,Color color,float width=1.5f)
        {
            var v=b-a;
            if(v.sqrMagnitude<.01f)return;
            var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg,a);
            Box(a.x,a.y-width*.5f,v.magnitude,width,color);
            GUI.matrix=old;
        }
        void Circle(Vector2 center,float size,Color color,int n=16,float thickness=2)
        {
            Vector2 a=center+Vector2.right*size;
            for(int i=1;i<=n;i++)
            {
                float t=i*2*Mathf.PI/n;
                var b=center+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*size;
                Line(a,b,color,thickness);a=b;
            }
        }
        void Arrow(Vector2 p,Vector2 f,float size,Color c)
        {
            if(f.sqrMagnitude<.001f)f=Vector2.up;
            f=f.normalized*size;
            Vector2 left=Vector2.Perpendicular(f)*.62f;
            Line(p+f,p-f+left,c,2.7f);Line(p+f,p-f-left,c,2.7f);
            Line(p-f+left,p-f*.52f,c);Line(p-f-left,p-f*.52f,c);
        }
        static string Distance(float d)=>d>=1000?$"{d*.001f:0.00} км":$"{d:0} м";
        static string Code(int i)=>(i+1).ToString("00");
        string Mode()=>ship.mode switch {
            Guidance.Highway=>"ВЕЛИКОЕ КОЛЬЦО",Guidance.Joining=>"ВХОЖДЕНИЕ",Guidance.Pilot=>"АВТОПИЛОТ",
            _=>ship.assist?"СТАБИЛИЗАЦИЯ":"ДРЕЙФ"};
        void Pick(Destination choice,bool go)
        {
            EndRoutePreview();
            game.autoDock=-1; if(choice.sector!=ship.target.sector){offset=0;FocusList(choice.sector);} ship.target=choice;
            if(ship.mode==Guidance.Pilot)ship.Cancel();
            if(go)game.SetCourse(choice);
        }
        int slider=-1;
        public void ResetSlider(){slider=-1;drag=false;}
        public bool QuickSettings(){Dimensions();return new Rect(w-202,20,177,42).Contains(mouse);}
        public bool QuickCamera(){Dimensions();return new Rect(w-340,20,132,42).Contains(mouse);}
        Vector2 OptionsOrigin=>new Vector2((w-720)/2,(h-486)/2);
        public void InputSettings()
        {
            Dimensions();
            var m=Mouse.current;if(m==null)return;
            var p=mouse-OptionsOrigin;
            var helm=ship.helm;
            if(m.leftButton.wasPressedThisFrame)
            {
                if(new Rect(235,413,241,46).Contains(p)){game.Configure();return;}
                if(new Rect(494,413,194,46).Contains(p)){game.Settings(false);return;}
                if(new Rect(32,413,186,46).Contains(p))
                {
                    var defaults=new MouseHelm();
                    helm.sensitivity=defaults.sensitivity;helm.deadZone=defaults.deadZone;
                    helm.response=defaults.response;helm.invertY=false;
                }
                if(new Rect(500,332,188,43).Contains(p))helm.invertY=!helm.invertY;
                for(int i=0;i<3;i++)
                    if(new Rect(282,105+i*77,307,45).Contains(p))slider=i;
            }
            if(slider>=0)
            {
                float t=Mathf.Clamp01((p.x-292)/286);
                if(slider==0)helm.sensitivity=Mathf.Round(Mathf.Lerp(.2f,3,t)*100)/100;
                if(slider==1)helm.deadZone=Mathf.Round(t*50)/200;
                if(slider==2)helm.response=Mathf.Round(Mathf.Lerp(45,280,t))*.001f;
            }
            if(!m.leftButton.isPressed)slider=-1;
        }
        void Options()
        {
            Box(0,0,w,h,new Color(0,.01f,.03f,.74f));
            var o=OptionsOrigin;
            float x=o.x,y=o.y;
            Box(x,y,720,486,ink);Box(x,y,720,3,cyan);
            Text(x+32,y+40,"УПРАВЛЕНИЕ ПОЛЁТОМ",25,white);
            Text(x+686,y+40,"F2   /   ESC",15,dim,TextAnchor.MiddleRight);
            Box(x+32,y+78,656,1,Fade(dim,.28f));
            var helm=ship.helm;
            void Row(int index,string title,string hint,float f,string value)
            {
                float yy=y+127+index*77;
                bool hot=slider==index || new Rect(x+282,yy-22,307,45).Contains(mouse);
                Text(x+32,yy-8,title,18,white);Text(x+32,yy+15,hint,14,dim);
                float left=x+292;
                Box(left,yy-2,286,4,Fade(dim,.32f));
                Box(left,yy-2,286*f,4,cyan);
                Box(left+286*f-4,yy-10,8,20,hot?white:cyan);
                Text(x+684,yy,value,17,hot?cyan:white,TextAnchor.MiddleRight);
            }
            Row(0,"Чувствительность","Ход курсора",Mathf.InverseLerp(.2f,3,helm.sensitivity),$"{helm.sensitivity:0.00}×");
            Row(1,"Мёртвая зона","Область покоя в центре",helm.deadZone/.25f,$"{helm.deadZone*100:0.#} %");
            Row(2,"Плавность поворота","Больше — мягче отклик",Mathf.InverseLerp(.045f,.28f,helm.response),$"{helm.response*1000:0} мс");
            Text(x+32,y+352,"Инверсия по вертикали",18,white);
            void Button(float dx,float dy,float width,string label,bool primary)
            {
                bool hover=new Rect(x+dx,y+dy,width,45).Contains(mouse);
                Box(x+dx,y+dy,width,45,primary?(hover?white:cyan):Fade(cyan,hover?.25f:.11f));
                Text(x+dx+width/2,y+dy+22,label,16,primary?ink:white,TextAnchor.MiddleCenter);
            }
            Button(500,332,188,helm.invertY?"ВКЛЮЧЕНА":"ВЫКЛЮЧЕНА",false);
            Button(32,413,186,"ПО УМОЛЧАНИЮ",false);
            Button(235,413,241,"F3    ЭКРАНЫ КАБИНЫ",false);
            Button(494,413,194,"ПРИМЕНИТЬ",true);
        }
        void FlightSight(Vector2 aim)
        {
            // Fixed boresight, steering cue and true velocity are independent.
            var helm=ship.helm;
            float reach=h*MouseHelm.Radius;
            if(game.Steering)
            {
                var cursor=aim+new Vector2(helm.Stick.x,-helm.Stick.y)*reach;
                var v=cursor-aim;
                float r=v.magnitude;
                if(helm.deadZone*reach>10) Circle(aim,helm.deadZone*reach,Fade(white,.38f),30,1);
                var tone=r>reach*helm.deadZone?cyan:dim;
                if(r>29)
                {
                    var a=aim+v.normalized*19; var b=cursor-v.normalized*10;
                    Line(a,b,Fade(ink,.88f),3.7f);
                    Line(a,b,Fade(tone,.92f),1.6f);
                    for(float k=34;k<r-14;k+=21)
                    {
                        var tick=aim+v.normalized*k;
                        Box(tick.x-1.6f,tick.y-1.6f,3.2f,3.2f,tone);
                    }
                }
                Circle(cursor,8,Fade(ink,.86f),16,4);
                Circle(cursor,8,tone,16,2);
                Box(cursor.x-1.5f,cursor.y-1.5f,3,3,white);
            }
            for(int i=0;i<4;i++)
            {
                Vector2 d=i%2==0?Vector2.right:Vector2.up;
                if(i>1)d=-d;
                Line(aim+d*10,aim+d*20,Fade(ink,.9f),4);
                Line(aim+d*10,aim+d*20,white,2);
            }
            Box(aim.x-1.5f,aim.y-1.5f,3,3,white);
        }
        Rect PhotoArea=>game.atAcademy?new Rect(w-77,24,46,42):game.panelsOpen?new Rect(20,16,46,42):new Rect(game.mapOpen?w-508:game.deskOpen?305:322,game.mapOpen?14:20,46,42);
        public bool QuickPhoto(){Dimensions();return !game.settingsOpen && PhotoArea.Contains(mouse);}
        void PhotoButton()
        {
            if(game.settingsOpen || game.capturing)return;
            var hit=PhotoArea;
            bool hover=hit.Contains(mouse);
            Box(hit.x,hit.y,hit.width,hit.height,hover?tint:Fade(ink,.9f));
            var c=hit.center;
            Color color=hover?cyan:dim;
            Box(c.x-12,c.y-7,24,16,color);
            Box(c.x-6,c.y-10,11,4,color);
            Box(c.x-10,c.y-5,20,12,ink);
            Circle(c+Vector2.up,4,color,15,1.8f);
            if(hover && game.deskOpen)overflowHint="F12   Сохранить снимок";
        }
        public bool QuickMap()
        {
            Dimensions();
            return mouse.x>=w-472 && mouse.x<=w-346 && mouse.y>=18 && mouse.y<=65;
        }
        public void InputMap()
        {
            Dimensions();
            var m=Mouse.current;if(m==null)return;
            if(mouse.x<Side && m.scroll.ReadValue().y!=0)
            {
                int jump=-(int)Mathf.Sign(m.scroll.ReadValue().y)*2;
                if(mouse.y<366)ScrollSectors(jump);
                else offset=Mathf.Clamp(offset+jump,0,Mathf.Max(0,Local(ship.target.sector).Count-Rows));
            }
            if(mouse.x>Side && m.scroll.ReadValue().y!=0)
            {
                float was=zoom;
                zoom=Mathf.Clamp(zoom*Mathf.Pow(1.23f,Mathf.Sign(m.scroll.ReadValue().y)),.8f,19);
                pan=mouse-origin-(mouse-origin-pan)*(zoom/was);
            }
            if(m.leftButton.wasPressedThisFrame){down=mouse;startPan=pan;drag=true;}
            if(m.leftButton.isPressed && drag && down.x>Side && (down-mouse).magnitude>5)
                pan=startPan+mouse-down;
            if(m.leftButton.wasReleasedThisFrame && drag)
            {
                drag=false;
                if((down-mouse).magnitude<=5)Choose(m.clickCount.ReadValue()>1);
            }
            if(m.rightButton.wasPressedThisFrame)Choose(true);
        }
        public void Draw()
        {
            if(Event.current.type!=EventType.Repaint || !game.ship)return;
            Dimensions();
            var old=GUI.matrix;var c=GUI.color;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            overflowHint=null;
            if(game.atAcademy)Academy();else if(game.panelsOpen)PanelEditor();else if(game.deskOpen)Desk();else if(game.mapOpen)Map();else Hud();
            if(ArchiveVisible)Archive();else PhotoButton();
            if(game.settingsOpen)Options();
            GUI.color=c;GUI.matrix=old;
        }
        void DrawRoute()
        {
            int s=ship.sector;
            var pos=World(s,ship.position);
            for(int i=0;s!=ship.target.sector && i<Size;i++)
            {
                int next=Step(s,ship.target.sector);
                var exit=World(s,Gate(s,next));var enter=World(next,Gate(next,s));
                Line(pos,exit,amber,2.5f);Line(exit,enter,amber,3);
                Arrow((exit+enter)*.5f,enter-exit,6,amber);
                pos=enter;s=next;
            }
            var end=World(s,ship.target.Position);
            Line(pos,end,amber,2);Circle(end,14,amber,12);
        }
        void Hud()
        {
            var center=new Vector2(w*.5f,h*.5f);
            var camera=game.View;
            Vector2 ScreenPoint(Vector3 world)
            {
                var v=camera.WorldToViewportPoint(world);
                return new Vector2(v.x*w,(1-v.y)*h);
            }
            Vector3 nose=ship.position+ship.Forward*1700;
            if(Vector3.Dot(camera.transform.forward,ship.Forward)>.5f)
            {
                var aim=ScreenPoint(nose);
                if(game.speed>12 && Vector3.Dot(camera.transform.forward,ship.velocity.normalized)>.7f)
                {
                    var motion=ScreenPoint(ship.position+ship.velocity.normalized*1500);
                    if((motion-aim).magnitude>12)
                    {
                        var glide=new Color32(137,244,165,255);
                        Circle(motion,6,glide,16,1.8f);
                        Line(motion+Vector2.left*6,motion+Vector2.left*13,glide);
                        Line(motion+Vector2.right*6,motion+Vector2.right*13,glide);
                    }
                }
            }
            if(!game.focused)
            {
                var point=ship.mode==Guidance.Highway?Gate(ship.sector,ship.RingExit):ship.Waypoint;
                var rel=point-ship.position;
                Vector2 spot=ScreenPoint(point);
                bool behind=Vector3.Dot(point-camera.transform.position,camera.transform.forward)<=0;
                var dv=spot-center;
                if(behind)dv=-dv;
                float limit=Mathf.Max(Mathf.Abs(dv.x)/(w*.5f-153),Mathf.Abs(dv.y)/(h*.5f-161));
                if(limit>1 || behind)
                {
                    if(limit<.001f){limit=1;dv=Vector2.right*(w*.5f-153);}
                    spot=center+dv/limit;
                    Arrow(spot,dv,10,amber);
                }
                else Circle(spot,12,amber,4);
                var wp=ship.mode==Guidance.Highway?"Выход • "+Names[ship.RingExit]:ship.mode==Guidance.Joining?"Поток · "+Names[ship.RingExit]:
                    ship.sector==ship.target.sector?ship.target.Title:"Врата • "+Names[Step(ship.sector,ship.target.sector)];
                var label=wp+"    "+Distance(rel.magnitude);
                float bar=Mathf.Clamp(Measure(label,16)+34,170,490);
                float labelX=Mathf.Clamp(spot.x,bar/2+18,w-bar/2-18);
                if(spot.y>h-230 && (labelX<369 || labelX>w-310))spot.y-=80;
                Box(labelX-bar/2,spot.y+20,bar,32,Fade(ink,.9f));
                Text(labelX,spot.y+36,label,16,amber,TextAnchor.MiddleCenter,bar-12);
                if(Vector3.Dot(camera.transform.forward,ship.Forward)>.5f)FlightSight(ScreenPoint(nose));
            }
            Box(25,23,290,74,Fade(ink,.86f));Box(25,23,4,74,Civic(ship.sector));
            Text(44,45,"ПЕРЕСЕЧЕНИЕ    /    "+Code(ship.sector),14,dim);
            Text(44,75,Names[ship.sector].ToUpperInvariant(),24,white);
            WorldHud();
            FuelHud();
            InstrumentTips();
            Box(w-472,20,126,42,QuickMap()?Fade(cyan,.25f):Fade(ink,.9f));
            Text(w-409,42,"M    КАРТА",16,cyan,TextAnchor.MiddleCenter);
            Box(w-340,20,132,42,QuickCamera()?Fade(cyan,.25f):Fade(ink,.9f));
            Text(w-274,42,"V    КАМЕРА",16,white,TextAnchor.MiddleCenter);
            Box(w-202,20,177,42,QuickSettings()?Fade(cyan,.25f):Fade(ink,.9f));
            Text(w-114,42,"F2    НАСТРОЙКИ",16,white,TextAnchor.MiddleCenter);
            Box(w-472,68,447,32,Fade(ink,.78f));
            bool riding=ship.mode==Guidance.Joining || ship.mode==Guidance.Highway;
            int flow=Atlas.OnRing(ship.sector) ? riding?ship.direction:
                ship.FlowFor(camera.transform.forward,Nearest(ship.sector,ship.position)) : 0;
            string entry=riding?"ВЫХОД":flow==0?"К КОЛЬЦУ":Names[GreatRing.Exit(ship.sector,flow)].ToUpperInvariant();
            Text(w-458,84,"F   "+entry,15,flow<0?mint:cyan,Left,173);
            Text(w-35,84,"G   АВТОПИЛОТ       H   ПОМОЩЬ",15,cyan,RightAlign,252);
            if(!game.cockpit || (!game.focused && !game.instruments.hideRepeaters && w/h>=1.55f))
            {
                Box(25,h-130,319,105,Fade(ink,.9f));
                Text(42,h-104,Mode(),15,cyan);
                Text(42,h-67,$"{game.speed:0} м/с",32,white);
                Text(321,h-68,ship.mode==Guidance.Manual?$"тяга   {ship.throttle:0}":game.world.Flagship.Plan.size,15,dim,TextAnchor.MiddleRight);
                Box(42,h-43,280,4,Fade(dim,.23f));Box(42,h-43,280*ship.boost,4,cyan);
                Box(w-288,h-102,263,77,Fade(ink,.9f));
                Text(w-269,h-79,game.Steering?"ПОЛЁТ ЗА КУРСОРОМ":game.CraftName.ToUpperInvariant()+"   /   "+game.world.Flagship.Plan.size,15,white);
                Text(w-269,h-50,$"Пушки {game.Count(game.gun)}    Тяга {game.Count(game.engine)}    Щит {game.Count(game.shield)}",16,dim);
            }
            string msg=ship.AtBoundary?"Граница сектора   /   выбери врата":
                game.Count(game.engine)==0?"Проверь двигатели в доке или нажми 2":game.clock<game.until?game.notice:
                ship.mode==Guidance.Highway?"F  /  X    Выход с Кольца":game.clock<9?"ЛКМ   Поворот     Shift + Пробел   Следование":"";
            if(msg.Length>0){Box(w/2-262,34,480,39,Fade(ink,.83f));Text(w/2-22,53,msg,16,white,TextAnchor.MiddleCenter,469);}
            if(game.help)
            {
                Box(w/2-319,h/2-235,638,515,ink);
                Text(w/2-290,h/2-203,game.CraftName.ToUpperInvariant()+"    /    УПРАВЛЕНИЕ",22,cyan);
                string[] rows={"W / S     Тяга и реверс       X     Тормоз       Tab     Форсаж",
                    "A / D     Влево и вправо       Shift     Вверх       C     Вниз",
                    "Q / E     Крен       Стрелки     Поворот       Z     Стабилизация",
                    "ЛКМ     Держать курсор       Shift + Пробел     Следование",
                    "М     Карта       T     Следующая цель       G     Автопилот",
                    "F     Вход по взгляду / выход       Врата     Пролети сквозь",
                    "Пробел     Огонь       V     Камера       СКМ     Обзор       F2     Настройки",
                    "1 / 2 / 3    Модули     R    Центр сектора      F5 / F9    Запись / загрузка",
                    "B   Мир    E   Док    K   К доку    J   Добыча    F12   Снимок",
                    "F3    Экраны    F4    Приблизить    Home    Взгляд вперёд",
                    "N    Сканер    P    Зонд / подбор    Y    Заправка и зарядка"};
                for(int i=0;i<rows.Length;i++)Text(w/2-290,h/2-156+i*39,rows[i],17,white,TextAnchor.MiddleLeft,600);
            }
        }
    }
}
