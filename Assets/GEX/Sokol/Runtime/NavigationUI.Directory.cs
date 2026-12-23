using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Gex.Universe;
using static Gex.SectorNetwork;
using Sim = Gex.Universe.World;

namespace Gex
{
    public sealed partial class NavigationUI
    {
        readonly Texture2D portraits=Resources.Load<Texture2D>("Citizens");
        string lookup="";
        Keyboard textKeyboard;
        public bool Typing=>textKeyboard!=null;
        static readonly string[] filters={"Все","Местные","Нанять","Связи"};

        void BeginLookup()
        {
            EndLookup();
            textKeyboard=Keyboard.current;
            if(textKeyboard!=null)textKeyboard.onTextInput+=AddLetter;
        }
        public void EndLookup()
        {
            if(textKeyboard!=null)textKeyboard.onTextInput-=AddLetter;
            textKeyboard=null;
        }
        void ResetLookup() { EndLookup();lookup=""; }
        void AddLetter(char c)
        {
            if(!Typing || lookup.Length>=25 || !(char.IsLetterOrDigit(c) || c==' ' || c=='-'))return;
            lookup+=c;scroll[0]=0;
        }
        public void EraseLetter()
        {
            if(lookup.Length>0)lookup=lookup.Substring(0,lookup.Length-1);
            scroll[0]=0;
        }
        void Portrait(Person p,float x,float y,float side)
        {
            Headshot(p.portrait,x,y,side,p.followed?amber:Factions[p.faction]);
        }
        void Headshot(int portrait,float x,float y,float side,Color accent)
        {
            if(!portraits)return;
            int index=Mathf.Clamp(portrait,0,24);
            float u=(index%5)*.2f,v=(4-index/5)*.2f;
            GUI.color=Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(x,y,side,side),portraits,new Rect(u+.004f,v+.004f,.192f,.192f));
            Box(x,y+side-2,side,2,accent);
        }
        static string Years(int age)
        {
            int n=age%10;
            return age+(age%100>=11 && age%100<=14?" лет":n==1?" год":n>1 && n<5?" года":" лет");
        }
        bool Directory(bool hiring)
        {
            Head(40,181,"Жители",278,sim.people.Count.ToString());
            for(int i=0;i<filters.Length;i++)
            {
                int mode=i;
                Btn(33+76*i,215,73,filters[i],()=>
                {
                    if(!hiring)sector=ship.sector;
                    personMode=mode;scroll[0]=0;
                    if(mode!=2)crewSite=crewShip=-1;
                },personMode==i,34,cyan,14);
            }
            bool hover=Hit(34,259,253,37,BeginLookup);
            Box(34,259,253,37,tint);
            if(Typing || hover)Box(34,294,253,2,cyan);
            Text(44,277,Typing?lookup+"▏":lookup.Length==0?"Имя или номер":lookup,16,Typing?white:dim,Left,235);
            Btn(292,259,34,"×",lookup.Length==0?null:()=>{ResetLookup();scroll[0]=0;},false,37,dim,18);
            string term=lookup.Trim();
            bool number=int.TryParse(term,out int id);
            roster.Clear();
            foreach(var resident in sim.people)
            {
                if((personMode==1 || personMode==2) && sim.Location(resident)!=sector)continue;
                if(personMode==2 && (resident.ship>=0 || resident.preferred>=0 || resident.job!=Profession.Local))continue;
                if(personMode==3 && !resident.followed && resident.relation==0)continue;
                if(term.Length>0 && (number?resident.id+1!=id:resident.name.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0))continue;
                roster.Add(resident);
            }
            if(personMode==2)
                roster.Sort((a,d)=>d.skill==a.skill?a.id-d.id:d.skill.CompareTo(a.skill));
            if(personMode==3)
                roster.Sort((a,d)=>d.followed==a.followed?d.relation.CompareTo(a.relation):d.followed.CompareTo(a.followed));
            if(roster.Count>0 && ((uint)person>=sim.people.Count || !roster.Contains(sim.people[person]))) {person=roster[0].id;scroll[0]=0;}
            ListArea(0,30,308,298,End-323,55,roster.Count,(i,y)=>
            {
                var who=roster[i];
                Row(30,y,298,55,person==who.id,()=>person=who.id);
                Portrait(who,37,y+5,43);
                Text(89,y+16,who.name,16,who.followed?amber:white,Left,172);
                Text(316,y+16,Atlas.States[who.faction],14,dim,RightAlign,54);
                Text(89,y+38,personMode==2?$"Навык {who.skill}  ·  {Money(sim.Wage(who,crewShip>=0?Profession.Captain:crewSite>=0?Profession.Director:Profession.Recruit,Mathf.Max(crewShip,crewSite)))+"/сут."}":
                    Sim.Jobs[(int)who.job]+"   ·   "+Names[sim.Location(who)],14,dim,Left,229);
            });
            return roster.Count>0;
        }
    }
}
