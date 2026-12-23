using System;
using System.IO;
using System.Linq;
using Gex.Universe;

// A row is the frozen prediction-time input followed by the future label,
// observer, two baselines, the frozen network and the adaptive network estimate.
static class Collect
{
    public static void Run(int days,int seed,string path)
    {
        Directory.CreateDirectory(path);
        using var sample=new FileStream(Path.Combine(path,seed+".bin"),FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        using var tape=new BufferedStream(sample,262144);
        var w=World.Graduate("Алекс Вега","Орбита",0,0,0,seed);
        int examples=0,hits=0;
        var a=new byte[TradeForecast.Inputs+10];
        w.observed=(f,hit)=>
        {
            for(int i=0;i<f.x.Length;i++)a[i]=(byte)f.x[i];
            int offset=f.x.Length;
            a[offset++]=hit?(byte)1:(byte)0;
            a[offset++]=(byte)f.observer;
            void Short(int n){a[offset++]=(byte)n;a[offset++]=(byte)(n>>8);}
            Short(f.baseRate);Short(f.recentRate);Short(f.raw);Short(f.predicted);
            tape.Write(a);
            examples++;if(hit)hits++;
        };
        for(int i=0;i<days;i++)
        {
            w.Advance(World.Day);
            w.Validate();
            if(i%5==4 || i+1==days)
            {
                tape.Flush();
                Console.WriteLine($"seed {seed} D{i+1} {examples} observations {hits} positive / {w.channels.Count} lanes, {w.wars.Count} wars, {w.ledger.civilians} civilian, {w.ledger.ruins} ruined, {w.ledger.rebuilt} rebuilt");
            }
        }
        Console.WriteLine($"OK {seed} {days} days · {examples} traffic cases");
    }
}
