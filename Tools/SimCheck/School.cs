using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;
using Gex.Universe;

// Training has no access to a player save or the OS clock. The observer copies
// frozen inputs only after their outcomes are known. Sampling uses a private PRNG.
static class School
{
    internal sealed class Records : IDisposable
    {
        readonly Stream[] files=new Stream[6];
        readonly byte[] row=new byte[TradeForecast.Inputs+10];
        public int[] counts=new int[6],positive=new int[6];
        readonly int[] stride={27,33,7,1,1,1};
        uint nonce;
        public Records(int seed,string output)
        {
            nonce=(uint)seed;
            for(int i=0;i<files.Length;i++)
            {
                string name=seed+(i==0?"":"-"+(Forecast)i)+".bin";
                files[i]=new BufferedStream(new FileStream(Path.Combine(output,name),FileMode.CreateNew,
                    FileAccess.Write,FileShare.Read),65536);
            }
        }
        public void Add(Forecast model,int[] x,bool y,int faction,int reference,int recent,int raw,int prediction)
        {
            int k=(int)model;
            nonce=unchecked(nonce*1664525u+1013904223u);
            if((nonce>>5)%stride[k]!=0)return;
            for(int j=0;j<x.Length;j++)
            {
                if((uint)x[j]>128)throw new Exception("Feature out of range: "+model+" "+j);
                row[j]=(byte)x[j];
            }
            int offset=x.Length;
            row[offset++]=y?(byte)1:(byte)0;
            row[offset++]=(byte)faction;
            void Short(int n){row[offset++]=(byte)n;row[offset++]=(byte)(n>>8);}
            Short(reference);Short(recent);Short(raw);Short(prediction);
            files[k].Write(row);counts[k]++;if(y)positive[k]++;
        }
        public void Dispose(){foreach(var f in files)f.Dispose();}
    }

    public static void Run(int first,int count,int days,string path,int rotateUntil)
    {
        Directory.CreateDirectory(path);
        for(int i=first;i<first+count;i++)
        {
            int seed=130003+i*4129;
            string marker=Path.Combine(path,seed+".json");
            if(File.Exists(marker))continue;
            bool alternate=i<rotateUntil && (i&1)!=0;
            var w=World.Enroll("Алекс Вега","Орбита",0,0,0,seed,true,alternate?World.RotateBorders:null);
            var borders=(int[])w.rulers.Clone();
            if(!alternate && !borders.SequenceEqual(Atlas.Rulers))throw new Exception("Opening map drift");
            int pop=w.people.Count;long money=w.TotalMoney();
            var history=new List<StrategicEvent>();
            var l=w.ledger;
            var available=Enumerable.Range(0,Atlas.Nations).Select(f=>new {
                sectors=w.rulers.Count(r=>r==f),fleet=w.ActiveShips.Count(v=>v.owner==f),cash=w.bank[f],
                yards=w.sites.Count(s=>s.owner==f && s.kind==Site.Yard)
            }).ToArray();
            var accords=w.treaties.Select(t=>t.value).ToArray();
            var start=w.nations.Select(n=>new {n.id,n.readiness,n.resolve,n.expansion,n.caution,n.commerce}).ToArray();
            var stock=Enumerable.Range(0,Goods.Count).Select(w.Inventory).ToArray();
            string json;
            using(var output=new Records(seed,path))
            {
                w.observed=(f,y)=>output.Add(Forecast.Traffic,f.x,y,f.observer,f.baseRate,f.recentRate,f.raw,f.predicted);
                w.labelled=(m,e,y)=>output.Add(m,e.x,y,e.actor,e.reference,e.baseline,e.raw,e.predicted);
                w.recorded=e=>{if(e.kind==LandmarkEvent.War || e.kind==LandmarkEvent.Ceasefire ||
                    e.kind==LandmarkEvent.Border || e.kind==LandmarkEvent.Industry || e.kind==LandmarkEvent.Outage ||
                    e.kind==LandmarkEvent.Rebuilt)history.Add(e);};
                w.Validate();
                for(int d=1;d<=days;d++)
                {
                    w.Advance(World.Day);
                    w.Validate();
                    if(w.TotalMoney()!=money || w.Cash!=Pilot.StartingCash || w.people.Count!=pop || w.dock!=w.pilot.graduationCity)
                        throw new Exception("Intervention or balance drift");
                    if(d%30==0)Console.WriteLine($"{seed} D{d} wars {l.offensives} voyages {l.voyages} events {history.Count}");
                }
                json=JsonSerializer.Serialize(new{seed,index=i,alternate,days,pop,money,w.opening,start,stock,available,accords,borders,w.sunlight,
                    suits=w.wars.Select(x=>new{x.start,x.end,x.attacker,x.defender,x.sector,cause=x.claim.ToString(),result=x.result.ToString()}),
                    w.rulers,w.bank,history,output.counts,output.positive,l.civilians,l.ruins,l.rebuilt,l.wrecks,
                    l.voyages,l.commissions,l.launches,l.annexations,l.licensedOre,
                    l.spectrometers,l.deactivated,l.renewals,l.newSamples,l.relaysPlaced,l.relaysExpired,l.relaysDiscovered,
                    l.minefields,l.swept,l.disarmed,l.detonations,l.mineLosses,l.covert,l.raids,l.bombardments,l.reliefLoads,
                    l.borrowedYards,l.reliefMines,l.cargoLost,l.lostAssets,l.plantLost,
                    nets=w.networks,aux=w.advisers},HistoryStudy.Fields);
                Console.WriteLine($"OK {i} {seed} D{days} wars {l.offensives}, raids {l.raids}, bombs {l.bombardments}, plants {l.ruins}, civilians {l.civilians}, rows "+string.Join("/",output.counts));
            }
            File.WriteAllText(marker,json,new UTF8Encoding(false));
        }
    }
}

namespace Gex.Universe
{
    // Deliberately absent from the Unity assembly. There is only one canonical
    // political map in game. Alternate geographies are offline exercises.
    public sealed partial class World
    {
        internal static void RotateBorders(World w)=>w.RotateBorders();
        void RotateBorders()
        {
            int moves=3+Roll(8);
            for(int attempt=0;attempt<200 && opening.changed<moves;attempt++)
            {
                int s=Roll(Atlas.Count);
                if(IsCapital(s) || rulers[s]!=Atlas.Rulers[s])continue;
                int actor=rulers[s],neighbor=Atlas.Links[s][Roll(Atlas.Links[s].Length)];
                if(rulers[neighbor]==actor)continue;
                int count=0,ring=0,yards=0;
                for(int k=0;k<Atlas.Count;k++)if(rulers[k]==actor){count++;if(Atlas.OnRing(k))ring++;if(Array.IndexOf(Districts[k],Site.Yard)>=0)yards++;}
                if(yards<2 && Array.IndexOf(Districts[s],Site.Yard)>=0)continue;
                if(count<=2 || Atlas.OnRing(s) && ring<=1)continue;
                int next=rulers[neighbor];
                rulers[s]=next;opening.changed++;
                foreach(var post in sites)if(post.sector==s && post.owner==actor)post.owner=next;
            }
        }
    }
}
