using System;

namespace Gex.Universe
{
    // Hidden layer and logits use exact integers: x/128, fixed weights/256,
    // residual readout /8192. The lookup covers [-8,8] with a step of 1/32.
    // Weights are fitted offline. Only the small per-faction readout is mutable.
    internal static class TradeForecast
    {
        public const int Inputs=24,Hidden=16;
        static int HiddenUnit(int[] x,short[] w,int neuron)
        {
            int k=neuron*(Inputs+1);
            int sum=w[k+Inputs]*128;
            for(int i=0;i<Inputs;i++)sum+=x[i]*w[k+i];
            return World.Clamp((sum+128)>>8,0,512);
        }
        static int Curve(int logit)=>Weights.Curve[World.Clamp(256+((logit+512)>>10),0,512)];

        internal static int Score(int[] x,short[] w,Network net,out int frozen)
        {
            const int output=Hidden*(Inputs+1);
            int adapted=net==null?0:net.weights[Hidden]*128;
            int logit=w[output+Hidden]*128;
            for(int i=0;i<Hidden;i++)
            {
                int unit=HiddenUnit(x,w,i);
                logit+=w[output+i]*unit;
                if(net!=null)adapted+=net.weights[i]*unit;
            }
            frozen=Curve(logit);
            return Curve(logit+(adapted>>5));
        }

        // Bounded SGD on the final layer. Residuals keep sub-unit updates on disk.
        // Regularisation keeps an isolated post from erasing general prior knowledge.
        internal static void Train(int[] x,short[] w,Network net,int err,int rate=1)
        {
            for(int i=0;i<=Hidden;i++)
            {
                int unit=i==Hidden?128:HiddenUnit(x,w,i);
                int gradient=err*unit*rate+net.residual[i]-net.weights[i]*5;
                int update=gradient/64000;
                net.residual[i]=gradient-update*64000;
                net.weights[i]=World.Clamp(net.weights[i]+update,-1536,1536);
            }
            net.learned++;
        }

        public static int Estimate(Flow f,Network net)=>Score(f.x,Weights.Traffic,net,out f.raw);
        public static void Learn(Flow f,Network net,bool hit)=>Train(f.x,Weights.Traffic,net,(hit?1000:0)-f.predicted);
    }
}
