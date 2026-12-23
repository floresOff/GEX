using System;
using static Gex.Universe.Goods;

namespace Gex.Universe
{
    public enum BandType { Asteroids, Nebula, Shale }

    [Serializable]
    public sealed class ResourceBand
    {
        public int id,sector,span,width;
        public BandType kind;
        public Place center,axis,radial;
        // A curved volume around the star. Mineral bodies are separate, finite
        // pockets inside it. A cloud can overlap a rocky belt in the chart projection.
        public Place At(float along,float depth=0,float height=0)=>
            center+axis*(along*span)+radial*(depth*width-along*along*span*.31f)+new Place(0,height*width*.76f,0);
        public string Name=>kind==BandType.Nebula?"Газовая туманность":kind==BandType.Shale?"Нефтяной пояс":"Пояс астероидов";
    }

    [Serializable]
    public sealed class Beacon
    {
        public int id,sector,placed;
        public Place pos;
    }

    public sealed partial class World
    {
        // Field coordinates are generated from the galaxy seed, pocket and cycle.
        // Discovering an area or opening the map never rolls the economy's generator.
        struct SurveyRandom
        {
            uint state;
            public SurveyRandom(int seed)
            {
                state=unchecked((uint)seed*1664525u+1013904223u);
                if(state==0)state=17;
                Next(1);Next(1);
            }
            public int Next(int maximum)
            {
                uint x=state;
                x^=x<<13;x^=x>>17;x^=x<<5;state=x;
                return (int)(x%(uint)maximum);
            }
            public float Signed()=>Next(20001)*.0001f-1;
            public int[] Permutation()
            {
                var a=new int[Atlas.Count];
                for(int i=0;i<a.Length;i++)
                {
                    int j=Next(i+1);
                    a[i]=a[j];a[j]=i;
                }
                return a;
            }
        }

        public int EffectiveLight(int sector)=>sunlight[sector]*(storm==sector?23:100)/100;
        public bool HasBand(int sector,BandType kind)
        {
            foreach(var b in bands)if(b.sector==sector && b.kind==kind)return true;
            return false;
        }
        void FormBelts()
        {
            var rng=new SurveyRandom(seed);
            var light=rng.Permutation();
            var rock=rng.Permutation();
            var gas=rng.Permutation();
            var shale=rng.Permutation();
            int clouds=13+rng.Next(7),oilFields=11+rng.Next(6);
            int primary=Ore;
            for(int s=0;s<Atlas.Count;s++)
            {
                sunlight[s]=36+light[s]*7+rng.Next(8);
                // Only the academy's demonstration ore and the early smelter contract
                // are fixed. Every other deposit varies with the campaign.
                bool guaranteed=s==0 || IsCapital(s);
                int type=rng.Next(10);
                primary=s switch { 0 or 5 or 15=>Ore,2 or 7=>Crystal,3 or 8=>Ice,
                    _=>type<4?Ore:type<7?Ice:Crystal };
                if(guaranteed || rock[s]<19)
                    FormBand(s,BandType.Asteroids,primary,2+rng.Next(3),ref rng);
                if(gas[s]<clouds)FormBand(s,BandType.Nebula,Gas,1+rng.Next(3),ref rng);
                if(shale[s]<oilFields)FormBand(s,BandType.Shale,Oil,1+rng.Next(2),ref rng);
            }
        }

        void FormBand(int sector,BandType kind,int primary,int count,ref SurveyRandom rng)
        {
            double angle=rng.Signed()*Math.PI;
            var radial=new Place((float)Math.Cos(angle),0,(float)Math.Sin(angle));
            var axis=new Place(-radial.z,rng.Signed()*.22f,radial.x).Unit;
            int y=kind switch {BandType.Asteroids=>rng.Next(400)-200,BandType.Nebula=>-760-rng.Next(470),_=>750+rng.Next(460)};
            var band=new ResourceBand {id=bands.Count,sector=sector,kind=kind,axis=axis,radial=radial,
                center=radial*(1160+rng.Next(490))+new Place(0,y,0),span=1040+rng.Next(420),width=260+rng.Next(131)};
            bands.Add(band);
            for(int i=0;i<count;i++)
            {
                int item=primary;
                if(kind==BandType.Asteroids && i>0)
                {
                    int type=rng.Next(10);
                    item=type<4?Ore:type<7?Ice:Crystal;
                    if(i==1 && item==primary)item=item==Crystal?Ore:item+1;
                }
                int grade=1+rng.Next(5);
                int capacity=(390+rng.Next(710))*grade;
                if(kind==BandType.Shale)capacity+=650;
                var field=new Deposit {id=fields.Count,sector=sector,band=band.id,good=item,
                    capacity=capacity,radius=180+grade*25,grade=grade};
                fields.Add(field);
                Populate(field);
                // Local authorities have prospected one body in each of their own bands.
                if(i==0)field.spotted|=1<<Atlas.Rulers[sector];
            }
        }

        void Populate(Deposit d)
        {
            var band=bands[d.band];
            var rng=new SurveyRandom(unchecked(seed+104729*(d.id+1)+15485863*d.cycle));
            var best=d.pos;
            float bestClearance=float.MinValue;
            for(int i=0;i<96;i++)
            {
                var p=band.At(rng.Signed(),rng.Signed(),rng.Signed());
                float clearance=2370-p.Length;
                if(d.cycle>0)clearance=Math.Min(clearance,(p-d.pos).Length-540);
                foreach(var other in fields)
                {
                    if(other.sector!=d.sector || other==d || other.reserve==0)continue;
                    clearance=Math.Min(clearance,(other.pos-p).Length-other.radius-d.radius-45);
                }
                foreach(var station in LocalStations(d.sector))
                    clearance=Math.Min(clearance,(station.pos-p).Length-512);
                for(int plot=0;plot<6;plot++)
                    clearance=Math.Min(clearance,(Atlas.Plot(d.sector,plot)-p).Length-435);
                foreach(int next in Atlas.Links[d.sector])
                    clearance=Math.Min(clearance,(p-Atlas.Gate(d.sector,next)).Length-455);
                if(Atlas.OnRing(d.sector))
                {
                    float t=GreatRing.Nearest(d.sector,p);
                    clearance=Math.Min(clearance,(p-GreatRing.Point(d.sector,t)).Length-355);
                }
                if(clearance>bestClearance){best=p;bestClearance=clearance;}
                if(clearance>=0)break;
            }
            d.pos=best;
            d.reserve=d.capacity;
            d.respawnAt=d.spotted=0;
        }

        void Deplete(Deposit d,int amount)
        {
            d.reserve-=amount;
            ledger.extracted[d.good]+=amount;
            if(d.reserve>0)return;
            if(d.reserve<0 || d.claimed!=0)throw new InvalidOperationException("Reserved ore was taken");
            d.respawnAt=tick+115+d.grade*35+(d.id*31+d.cycle*13)%100;
            ledger.exhausted++;
            chartRevision++;
            if((d.spotted&(1<<Player))!=0)
                News(Atlas.Names[d.sector]+" · участок исчерпан · "+Name[d.good],d.sector,-1,-1,1);
        }

        void ValidateBelts()
        {
            Require(sunlight.Length==Atlas.Count && bands.Count>0 && fields.Count>=bands.Count,"resource geography");
            foreach(var lux in sunlight)Require(lux>=15 && lux<=300,"stellar irradiance");
            foreach(var b in bands)
                Require((uint)b.id<bands.Count && bands[b.id]==b && (uint)b.sector<Atlas.Count &&
                    b.span>0 && b.width>0 && b.center.Length<2600,"resource region");
            foreach(var d in fields)
            {
                Require((uint)d.band<bands.Count && bands[d.band].sector==d.sector && d.pos.Length<2650 &&
                    d.radius>=150 && d.grade>=1 && d.grade<=5 && d.capacity>0 && d.cycle>=0 &&
                    (d.reserve==0?d.respawnAt>tick:d.respawnAt==0),"resource area");
                Require(bands[d.band].kind==(d.good==Gas?BandType.Nebula:d.good==Oil?BandType.Shale:BandType.Asteroids),"resource type");
            }
            Require(surveyRack==0 || surveyRack==1,"probe rack");
            foreach(var b in beacons)Require((uint)b.sector<Atlas.Count && b.placed<=tick && b.id<nextBeacon,"resource probe");
        }
    }
}
