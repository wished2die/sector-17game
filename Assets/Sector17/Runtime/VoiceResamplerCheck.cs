using System;

namespace Sector17
{
    internal sealed partial class VoiceResampler
    {
        // Synthetic only: verifies the same stateful converter used before packetization.
        internal static bool Check()
        {
            var r=new VoiceResampler();const int dstRate=24000;var dst=new float[dstRate/50];
            foreach(int rate in new[]{44100,48000,96000}){
                foreach(int hz in new[]{900,6300,16500}){
                    var src=new float[rate/50*2];r.Reset();double energy=0,err=0;int samples=0;
                    for(int j=0;j<5;j++){
                        for(int i=0;i<src.Length/2;i++){
                            float v=(float)Math.Sin(2*Math.PI*hz*(j*src.Length/2+i)/rate);
                            src[2*i]=.66f*v;src[2*i+1]=.34f*v;
                        }
                        r.Convert(src,src.Length/2,2,rate,dst,dstRate);
                        if(j==0)continue;
                        for(int i=0;i<dst.Length;i++){
                            double time=(j*dst.Length+i)/(double)dstRate-(Taps+1)*.5/rate;
                            double clean=.5*Math.Sin(2*Math.PI*hz*time);
                            energy+=dst[i]*dst[i];double e=dst[i]-clean;err+=e*e;samples++;
                        }
                    }
                    double rms=Math.Sqrt(energy/samples);
                    if(hz<10000){if(rms<.335||rms>.370||Math.Sqrt(err/samples)>.019)return false;}
                    else if(rms>.012)return false; // no strong 7.5 kHz alias from 16.5 kHz
                }
            }

            // Alternate 220/221-sample blocks from an 11.025 kHz device across packet boundaries.
            const int odd=11025;int offset=0;r.Reset();
            for(int j=0;j<10;j++){
                int count=(j+1)*odd/50-j*odd/50;var src=new float[count];
                for(int i=0;i<count;i++)src[i]=(float)(.6*Math.Sin(2*Math.PI*650*(i+offset)/odd));
                r.Convert(src,count,1,odd,dst,dstRate);offset+=count;
                if(j>0)for(int i=0;i<dst.Length;i++){
                    double t=(j*dst.Length+i)/(double)dstRate-(Taps+1)*.5/odd;
                    if(Math.Abs(dst[i]-.6*Math.Sin(2*Math.PI*650*t))>.012)return false;
                }
            }

            // Constant, silence and reset must not generate false RMS, a tail or a gain change.
            var dc=new float[960];for(int i=0;i<dc.Length;i++)dc[i]=.375f;
            r.Convert(dc,dc.Length,1,48000,dst,dstRate);
            foreach(float x in dst)if(Math.Abs(x-.375f)>.00002f)return false;
            r.Reset();Array.Clear(dc,0,dc.Length);r.Convert(dc,dc.Length,1,48000,dst,dstRate);
            foreach(float x in dst)if(x!=0)return false;
            var exact=new float[dst.Length];for(int i=0;i<exact.Length;i++)exact[i]=(i%7)*.092f;
            r.Convert(exact,exact.Length,1,dstRate,dst,dstRate);
            for(int i=0;i<dst.Length;i++)if(dst[i]!=exact[i])return false;
            r.Convert(dc,10,1,48000,dst,dstRate);
            foreach(float x in dst)if(x!=0)return false;
            return true;
        }
    }
}
