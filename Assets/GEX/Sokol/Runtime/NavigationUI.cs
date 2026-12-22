using UnityEngine;
using UnityEngine.InputSystem;
using static Gex.SectorNetwork;

namespace Gex
{
    // One screen transform for picking, cursor-anchored zoom and the rendered route.
    public sealed class NavigationUI
    {
        readonly SokolDemo game;
        FlightModel ship=>game.flight;
        readonly Color ink=new Color32(7,15,28,246), cyan=new Color32(81,222,247,255),
            dim=new Color32(151,177,200,255), amber=new Color32(255,189,86,255), white=new Color32(233,244,251,255);
        readonly Texture2D tile;
        readonly GUIStyle[] faces=new GUIStyle[48];
        float w,h,scale,zoom=1;
        const float Side=320;
        Vector2 pan,mouse,down,startPan;
        bool drag;
        float unit=>Mathf.Min((w-Side-74)/5,(h-170)/3.47f)*zoom;
        Vector2 origin=>new Vector2((w+Side)/2,h/2+6);
        Vector2 Project(Vector2 p)=>origin+pan+new Vector2(p.x,-p.y)*unit;
        Vector2 Inverse(Vector2 p)=>Vector2.Scale((p-origin-pan)/unit,new Vector2(1,-1));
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
        public void Dispose()=>Object.Destroy(tile);
        public void Home(){pan=Vector2.zero;zoom=1;drag=false;}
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
        void Text(float x,float y,string value,int size,Color c,TextAnchor anchor=TextAnchor.MiddleLeft,float width=450)
        {
            if(faces[size]==null)
                faces[size]=new GUIStyle(GUI.skin.label){fontSize=size,clipping=TextClipping.Clip,padding=new RectOffset(),
                    fontStyle=size>=18?FontStyle.Bold:FontStyle.Normal};
            var style=faces[size];
            style.alignment=anchor; style.normal.textColor=c;
            if(anchor==TextAnchor.MiddleCenter)x-=width/2;
            if(anchor==TextAnchor.MiddleRight)x-=width;
            GUI.color=Color.white;
            GUI.Label(new Rect(x,y-size*.8f,width,size*1.6f),value,style);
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
        static string Code(int i)=>"0"+(i+1);
        string Mode()=>ship.mode switch {
            Guidance.Highway=>"МАГИСТРАЛЬ",Guidance.Joining=>"ВХОЖДЕНИЕ",Guidance.Pilot=>"АВТОПИЛОТ",
            _=>ship.assist?"СТАБИЛИЗАЦИЯ":"ДРЕЙФ"};
        void Pick(Destination choice,bool go)
        {
            ship.target=choice;
            if(ship.mode==Guidance.Pilot)ship.Cancel();
            if(go)game.Pilot();
        }
        void Choose(bool go)
        {
            if(mouse.y<70 && mouse.x>w-226){game.Map(false);return;}
            if(mouse.y<72 || mouse.y>h-50)return;
            if(mouse.x<Side)
            {
                if(mouse.y>=124 && mouse.y<324)
                {
                    int s=(int)((mouse.y-124)/50);
                    Pick(new Destination(s,Landmark.Port),go);
                    if(zoom>1.3f){pan=Vector2.zero;pan=origin-Project(Hex[s]);}
                }
                else if(mouse.y>=396 && mouse.y<556)
                    Pick(new Destination(ship.target.sector,(Landmark)((int)((mouse.y-396)/40))),go);
                else if(mouse.y>h-130 && mouse.y<h-76)game.Pilot();
                return;
            }
            for(int s=0;s<Size;s++)
            {
                for(int k=0;k<4;k++)
                {
                    var dest=new Destination(s,(Landmark)k);
                    if(Vector2.Distance(mouse,World(s,dest.Position))<17){Pick(dest,go);return;}
                }
            }
            for(int s=0;s<Size;s++)
            {
                var off=Inverse(mouse)-Hex[s];
                if(Mathf.Abs(off.y)>.866f || Mathf.Abs(off.x)+Mathf.Abs(off.y)*.57735f>1)continue;
                if(zoom<1.38f && !go)Pick(new Destination(s,Landmark.Port),false);
                else Pick(new Destination(s,Landmark.Point,Vector3.ClampMagnitude(new Vector3(off.x,0,off.y)*Radius/.83f,Radius*.93f)),go);
                return;
            }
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
        public bool QuickMap()
        {
            Dimensions();
            return mouse.x>=w-472 && mouse.x<=w-346 && mouse.y>=18 && mouse.y<=65;
        }
        public void InputMap()
        {
            Dimensions();
            var m=Mouse.current;if(m==null)return;
            if(mouse.x>Side && m.scroll.ReadValue().y!=0)
            {
                float was=zoom;
                zoom=Mathf.Clamp(zoom*Mathf.Pow(1.23f,Mathf.Sign(m.scroll.ReadValue().y)),.65f,10);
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
            if(game.mapOpen)Map();else Hud();
            if(game.settingsOpen)Options();
            GUI.color=c;GUI.matrix=old;
        }
        void Marker(Destination d)
        {
            var p=World(d.sector,d.Position);
            var tone=d.IsGate?cyan:d.kind==Landmark.Port?white:dim;
            bool hover=Vector2.Distance(p,mouse)<17;
            if(hover || (d.sector==ship.target.sector && d.kind==ship.target.kind))Circle(p,14,amber,16,2);
            if(d.IsGate)Circle(p,6,tone,12,2.5f);
            else if(d.kind==Landmark.Port)
            {
                Circle(p,8,tone,6);Box(p.x-2,p.y-2,4,4,tone);
            }
            else
            {
                Circle(p+Vector2.left*4,4,tone,5);Circle(p+new Vector2(5,-3),3,tone,5);Circle(p+new Vector2(3,5),2,tone,5);
            }
            if(zoom>2.65f || hover)
            {
                Box(p.x+14,p.y-12,178,24,ink);
                Text(p.x+20,p.y,d.Title,14,white);
            }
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
        void Map()
        {
            Box(0,0,w,h,new Color32(5,12,24,248));
            float step=unit/3;
            while(step>99)step*=.5f;
            for(float x=(origin.x+pan.x)%step;x<w;x+=step)Box(x,0,1,h,Fade(dim,.078f));
            for(float y=(origin.y+pan.y)%step;y<h;y+=step)Box(0,y,w,1,Fade(dim,.078f));
            for(int s=0;s<Size;s++)
            {
                var center=Project(Hex[s]);
                var tint=Colors[s];
                GUI.color=Fade(tint,s==ship.sector?.24f:.12f);
                GUI.DrawTexture(new Rect(center.x-unit,center.y-unit,unit*2,unit*2),tile);
                for(int i=0;i<6;i++)Line(center+Vertex(i)*unit,center+Vertex(i+1)*unit,Fade(tint,.6f),2);
                for(int i=0;i<34;i++)
                {
                    var p=World(s,Lane(s,i/34f));var b=World(s,Lane(s,(i+1)/34f));
                    Line(p,b,Fade(cyan,.69f),2.3f);
                    if(i==9 || i==25) Arrow((p+b)*.5f,b-p,5,cyan);
                }
                Line(World(s,Gate(s,Next(s))),World(Next(s),Gate(Next(s),s)),cyan,2.4f);
                var title=center+Vector2.down*unit*.65f;
                Text(title.x,title.y,Names[s].ToUpperInvariant(),20,white,TextAnchor.MiddleCenter);
            }
            DrawRoute();
            for(int s=0;s<Size;s++)for(int k=0;k<4;k++)Marker(new Destination(s,(Landmark)k));
            var me=World(ship.sector,ship.position);
            Circle(me,16,Fade(cyan,.73f)); Arrow(me,new Vector2(ship.Forward.x,-ship.Forward.z),10,cyan);
            Box(0,0,Side,h,ink);Box(Side,0,1,h,Fade(cyan,.29f));
            Box(0,0,w,70,ink);Box(0,69,w,1,Fade(dim,.3f));
            Text(24,35,"GEX    /    ПЕРЕСЕЧЕНИЕ",22,white);
            Text(Side+26,35,"НАВИГАЦИЯ     /     "+Names[ship.sector].ToUpperInvariant(),17,cyan);
            Text(w-25,35,$"×{zoom:0.0}       ПАУЗА       M  /  ESC    ЗАКРЫТЬ",16,dim,TextAnchor.MiddleRight);
            Text(24,101,"СЕКТОРЫ     /     04",15,dim);
            for(int i=0;i<Size;i++)
            {
                float y=124+i*50;
                if(ship.target.sector==i || (mouse.x<Side && mouse.y>=y && mouse.y<y+50)) Box(12,y,Side-24,47,Fade(Colors[i],.13f));
                Box(12,y,3,47,Colors[i]);
                Text(28,y+23,Code(i),15,Colors[i]); Text(65,y+23,Names[i],19,white);
                if(i==ship.sector) Text(Side-24,y+23,"СОКОЛ",13,cyan,TextAnchor.MiddleRight);
                else if((ship.visited&(1<<i))!=0)Text(Side-24,y+23,"✓",15,dim,TextAnchor.MiddleRight);
            }
            Text(24,363,"ОБЪЕКТЫ    /    "+Names[ship.target.sector].ToUpperInvariant(),15,dim);
            for(int i=0;i<4;i++)
            {
                float y=396+i*40;
                var d=new Destination(ship.target.sector,(Landmark)i);
                bool selected=d.kind==ship.target.kind;
                if(selected || (mouse.x<Side && mouse.y>=y && mouse.y<y+40))Box(14,y,Side-28,38,Fade(white,.07f));
                Circle(new Vector2(32,y+19),5,selected?amber:dim,d.IsGate?12:6);
                Text(49,y+19,d.Title,16,selected?amber:white);
            }
            Text(24,h-220,"ЦЕЛЬ",14,dim);
            Text(24,h-188,ship.target.Title,20,amber);
            int hops=ship.sector==ship.target.sector?0:Step(ship.sector,ship.target.sector)==ship.target.sector?1:2;
            Text(24,h-155,hops==0?Distance((ship.position-ship.target.Position).magnitude):"Переходов до сектора   "+hops,16,white);
            Box(16,h-130,Side-32,54,cyan);
            Text(Side/2,h-103,ship.mode==Guidance.Pilot?"G    ОТКЛЮЧИТЬ":"G    АВТОПИЛОТ",18,ink,TextAnchor.MiddleCenter);
            Box(0,h-50,w,50,ink);
            Text(22,h-25,"ЛКМ   Выбрать / двигать       ПКМ   Лететь       Колесо   Масштаб       Home   Обзор",16,dim,TextAnchor.MiddleLeft,750);
            Box(w-429,h-26,32,3,cyan);Text(w-386,h-25,"Магистраль",15,white);
            Box(w-227,h-26,32,3,amber);Text(w-183,h-25,"Маршрут",15,white);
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
            var point=ship.mode==Guidance.Highway?Gate(ship.sector,Next(ship.sector)):ship.Waypoint;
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
            var wp=ship.mode==Guidance.Highway?"Выход • "+Names[Next(ship.sector)]:ship.mode==Guidance.Joining?"Магистраль":
                ship.sector==ship.target.sector?ship.target.Title:"Врата • "+Names[Step(ship.sector,ship.target.sector)];
            Box(spot.x-122,spot.y+20,244,27,Fade(ink,.8f));
            Text(spot.x,spot.y+33,wp+"    "+Distance(rel.magnitude),15,amber,TextAnchor.MiddleCenter,244);
            if(Vector3.Dot(camera.transform.forward,ship.Forward)>.5f)FlightSight(ScreenPoint(nose));
            Box(25,23,290,74,Fade(ink,.86f));Box(25,23,4,74,Colors[ship.sector]);
            Text(44,45,"ПЕРЕСЕЧЕНИЕ    /    "+Code(ship.sector),14,dim);
            Text(44,75,Names[ship.sector].ToUpperInvariant(),24,white);
            Box(w-472,20,126,42,QuickMap()?Fade(cyan,.25f):Fade(ink,.9f));
            Text(w-409,42,"M    КАРТА",16,cyan,TextAnchor.MiddleCenter);
            Box(w-340,20,132,42,QuickCamera()?Fade(cyan,.25f):Fade(ink,.9f));
            Text(w-274,42,"V    КАМЕРА",16,white,TextAnchor.MiddleCenter);
            Box(w-202,20,177,42,QuickSettings()?Fade(cyan,.25f):Fade(ink,.9f));
            Text(w-114,42,"F2    НАСТРОЙКИ",16,white,TextAnchor.MiddleCenter);
            Text(w-29,81,"F   МАГИСТРАЛЬ       G   АВТОПИЛОТ       H   ПОМОЩЬ",15,cyan,TextAnchor.MiddleRight);
            Box(25,h-130,319,105,Fade(ink,.9f));
            Text(42,h-104,Mode(),15,cyan);
            Text(42,h-67,$"{game.speed:0} м/с",32,white);
            Text(321,h-68,ship.mode==Guidance.Manual?$"тяга   {ship.throttle:0}":"ОТЗ   /   S",15,dim,TextAnchor.MiddleRight);
            Box(42,h-43,280,4,Fade(dim,.23f));Box(42,h-43,280*ship.boost,4,cyan);
            Box(w-288,h-102,263,77,Fade(ink,.9f));
            Text(w-269,h-79,game.Steering?"ПОЛЁТ ЗА КУРСОРОМ":"СОКОЛ   /   S",15,white);
            Text(w-269,h-50,$"Пушки {game.Count(game.gun)}    Тяга {game.Count(game.engine)}    Щит {game.Count(game.shield)}",16,dim);
            string msg=ship.AtBoundary?"Граница сектора   /   выбери врата":
                game.Count(game.engine)==0?"2    Установить двигатели":game.clock<game.until?game.notice:
                ship.mode==Guidance.Highway?"F    Выход с магистрали":game.clock<9?"ЛКМ   Поворот     Shift + Пробел   Следование":"";
            if(msg.Length>0){Box(w/2-210,34,420,39,Fade(ink,.83f));Text(w/2,53,msg,17,white,TextAnchor.MiddleCenter);}
            if(game.help)
            {
                Box(w/2-319,h/2-213,638,426,ink);
                Text(w/2-290,h/2-179,"СОКОЛ    /    УПРАВЛЕНИЕ",22,cyan);
                string[] rows={"W / S     Тяга и реверс       X     Тормоз       Tab     Форсаж",
                    "A / D     Влево и вправо       Shift     Вверх       C     Вниз",
                    "Q / E     Крен       Стрелки     Поворот       Z     Стабилизация",
                    "ЛКМ     Держать курсор       Shift + Пробел     Следование",
                    "М     Карта       T     Следующая цель       G     Автопилот",
                    "F     Вход и выход с магистрали       Врата     Пролети сквозь",
                    "Пробел     Огонь       V     Камера       СКМ     Обзор       F2     Настройки",
                    "1 / 2 / 3     Модули       R     В Рубеж       H     Закрыть"};
                for(int i=0;i<rows.Length;i++)Text(w/2-290,h/2-126+i*42,rows[i],17,white,TextAnchor.MiddleLeft,600);
            }
        }
    }
}
