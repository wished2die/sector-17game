using System;

namespace Sector17
{
    // One instance per live capture. A causal, 64-phase Blackman-windowed sinc filter
    // removes ultrasonic/downsample aliases without changing the level that NPCs hear.
    // 48 taps cost ~1.15 M multiply-adds/s at 24 kHz. No Unity audio-thread callbacks,
    // resampling allocations, level normalizer or disk I/O. Reset at every capture gap.
    internal sealed partial class VoiceResampler
    {
        const int Taps=48,Phases=64,Prefix=Taps+2,InputLimit=96000/50+1;
        readonly float[] mono=new float[Prefix+InputLimit];
        readonly float[] coeff=new float[Phases*Taps];
        int srcRate,dstRate,layout;
        double carry;
        bool primed;

        internal void Reset()
        {
            Array.Clear(mono,0,mono.Length);carry=0;primed=false;
            // Keep the coefficient table: it contains no samples.
        }

        static float ValidSample(float x)
        {
            if(float.IsNaN(x)||float.IsInfinity(x))return 0;
            return x>1?1:x< -1?-1:x;
        }

        void Prepare(int inputRate,int outputRate,int channels)
        {
            if(srcRate==inputRate&&dstRate==outputRate&&layout==channels)return;
            bool rebuild=srcRate!=inputRate||dstRate!=outputRate;
            Reset();srcRate=inputRate;dstRate=outputRate;layout=channels;
            if(!rebuild||srcRate==dstRate)return;
            double fc=.45*Math.Min(1.0,(double)dstRate/srcRate);
            for(int p=0;p<Phases;p++){
                int start=p*Taps;double sum=0;
                for(int k=0;k<Taps;k++){
                    double x=k-(Taps-1)*.5-(double)p/Phases;
                    double w=.42+.5*Math.Cos(Math.PI*x/(Taps*.5))+.08*Math.Cos(2*Math.PI*x/(Taps*.5));
                    double s=Math.Abs(x)<1e-10?2*fc:Math.Sin(2*Math.PI*fc*x)/(Math.PI*x);
                    double h=w*s;coeff[start+k]=(float)h;sum+=h;
                }
                // Unit DC gain independently for each sub-sample phase.
                for(int k=0;k<Taps;k++)coeff[start+k]=(float)(coeff[start+k]/sum);
            }
        }

        internal void Convert(float[] input,int sampleFrames,int channels,int inputRate,float[] dst,int outputRate)
        {
            if(dst==null)return;
            if(input==null||channels<1||channels>8||inputRate<8000||inputRate>96000||
                outputRate<8000||outputRate>48000||outputRate%50!=0||dst.Length!=outputRate/50||
                sampleFrames<inputRate/50||sampleFrames>(inputRate+49)/50||sampleFrames>input.Length/channels)
            { Array.Clear(dst,0,dst.Length);Reset();return; }
            Prepare(inputRate,outputRate,channels);
            int next=0;
            for(int n=0;n<sampleFrames;n++){
                float sum=0;for(int c=0;c<channels;c++)sum+=ValidSample(input[next++]);
                mono[Prefix+n]=sum/channels;
            }
            if(srcRate==dstRate){
                Array.Copy(mono,Prefix,dst,0,dst.Length);return;
            }
            if(!primed){
                // Extend the initial sample backwards, not silence. A stuck/DC input
                // therefore stays DC and cannot manufacture a voice or damage impulse.
                float first=mono[Prefix];for(int i=0;i<Prefix;i++)mono[i]=first;
                primed=true;
            }
            double step=(double)srcRate/dstRate;
            for(int i=0;i<dst.Length;i++){
                double pos=carry+i*step;int index=(int)Math.Floor(pos);
                int phase=(int)((pos-index)*Phases),tap=phase*Taps;
                // The latest required sample is at index-1, so a rounded 20 ms block
                // never needs samples from the future. Delay is about half a millisecond at 48 kHz.
                int start=Prefix+index-Taps;float y=0;
                for(int k=0;k<Taps;k++)y+=mono[start+k]*coeff[tap+k];
                dst[i]=ValidSample(y);
            }
            carry+=dst.Length*step-sampleFrames;
            if(carry>1.00001||carry< -1.00001)carry=0; // discontinuous caller clock
            Array.Copy(mono,sampleFrames,mono,0,Prefix);
        }
    }
}
