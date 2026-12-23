using System;

namespace Gex.Universe
{
    // One world-space spline for visible lanes, steering, the pilot, fleet traffic and distance pricing.
    public static class GreatRing
    {
        public const int Segments=112;
        public const float Offset=42f, Speed=850f;
        static readonly Path[,] Roads=new Path[Atlas.Count,3];
        sealed class Path
        {
            public readonly Place[] points=new Place[Segments+1];
            public readonly float[] distances=new float[Segments+1];
            public float Length=>distances[Segments];
            public void Put(int i,Place p)
            {
                points[i]=p;
                if(i>0)distances[i]=distances[i-1]+(p-points[i-1]).Length;
            }
        }
        static GreatRing()
        {
            foreach(int sector in Atlas.Ring)
            {
                Place a=Atlas.Gate(sector,Atlas.Links[sector][1]),b=Atlas.Gate(sector,Atlas.Links[sector][0]);
                for(int d=0;d<3;d++)Roads[sector,d]=new Path();
                for(int i=0;i<=Segments;i++)
                {
                    float t=(float)i/Segments;
                    Place center=(a*(1-t)-b*t)*(1-2*t);
                    var forward=(a*(4*t-3)+b*(4*t-1)).Unit;
                    // Align each pair of lanes with its own side of the gate aperture.
                    if(i==0)forward=a.Unit*-1;
                    if(i==Segments)forward=b.Unit;
                    var right=new Place(forward.z,0,-forward.x);
                    for(int d=-1;d<=1;d++)Roads[sector,d+1].Put(i,center+right*(d*Offset));
                }
            }
        }
        public static int Exit(int sector,int direction)=>Atlas.Links[sector][direction>0?0:1];
        public static int Direction(int sector,int to)=>!Atlas.RingEdge(sector,to)?0:Atlas.Links[sector][0]==to?1:-1;
        public static float Length(int sector,int direction)=>Roads[sector,direction+1].Length;
        public static Place Point(int sector,float t,int direction=0)
        {
            var path=Roads[sector,direction+1];
            float index=Math.Max(0,Math.Min(1,t))*Segments;
            if(t>=1)return path.points[Segments];
            int k=Math.Min(Segments-1,(int)index);
            return path.points[k]+(path.points[k+1]-path.points[k])*(index-k);
        }
        public static Place Heading(int sector,float t,int direction=1)
        {
            var a=Point(sector,t-1f/Segments,direction);
            var b=Point(sector,t+1f/Segments,direction);
            return (b-a).Unit*(direction<0?-1:1);
        }
        public static float Nearest(int sector,Place position)
        {
            var path=Roads[sector,1].points;
            float best=float.MaxValue,where=0;
            for(int i=0;i<Segments;i++)
            {
                var off=position-path[i];var span=path[i+1]-path[i];
                float t=Math.Min(1,Math.Max(0,Place.Dot(off,span)/Place.Dot(span,span)));
                var delta=off-span*t;
                float sq=Place.Dot(delta,delta);
                if(sq>=best)continue;
                best=sq;where=(i+t)/Segments;
            }
            return where;
        }
        public static float Along(int sector,float t,int direction)
        {
            var path=Roads[sector,direction+1];
            float index=Math.Max(0,Math.Min(1,t))*Segments;
            int k=Math.Min(Segments-1,(int)index);
            return path.distances[k]+(path.distances[k+1]-path.distances[k])*(index-k);
        }
        // Meter-based integration also keeps the inside lane smooth around the tightest bend.
        public static float Parameter(int sector,float meters,int direction)
        {
            var path=Roads[sector,direction+1];
            if(meters<=0)return 0;
            if(meters>=path.Length)return 1;
            var d=path.distances;
            int lo=0,hi=Segments;
            while(hi-lo>1)
            {
                int middle=(hi+lo)>>1;
                if(meters>=d[middle])lo=middle;
                else hi=middle;
            }
            return (lo+(meters-d[lo])/(d[hi]-d[lo]))/Segments;
        }
    }
}
