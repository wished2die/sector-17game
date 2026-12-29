using System;

namespace Sector17
{
    // One deterministic, local, non-gameplay RNG per reveal. No frame allocations,
    // reseeding or UnityEngine.Random consumption while a world/role is announced.
    internal static class NightmareRevealLayout
    {
        internal const int EyeCount=16;
        internal const float TitleSettle=1.05f, EyesBegin=1.22f, ClassAt=4.18f, Finished=5.0f;
        internal struct Eye
        {
            internal float X,Y,Width,Angle,OpenAt,Duration,RestOpacity,BlinkPeriod,BlinkPhase;
        }
        static float R(Random rng,float lo,float hi)=>(float)(lo+(hi-lo)*rng.NextDouble());
        internal static float Ease(float value)
        {
            float q=Math.Max(0f,Math.Min(1f,value));return q*q*(3f-2f*q);
        }
        internal static Eye[] Create(int seed)
        {
            var rng=new Random(seed);var result=new Eye[EyeCount];
            for(int i=0;i<result.Length;i++){
                bool right=(i&1)!=0;float w=R(rng,66f,137f),x=0,y=0;
                bool placed=false;
                // Irregular Poisson-like side clusters; account for the rotated
                // sprite's full diagonal and leave the entire center free.
                for(int trial=0;trial<1024;trial++){
                    float r=w*.56f+9;
                    float left=R(rng,28+r,405-r);
                    x=right?1280-left:left;
                    y=R(rng,18+r,702-r);
                    placed=true;
                    for(int j=0;j<i;j++){
                        float dx=x-result[j].X*1280f,dy=y-result[j].Y*720f;
                        float spacing=r+result[j].Width*.56f+9;
                        if(dx*dx+dy*dy<spacing*spacing){placed=false;break;}
                    }
                    if(placed)break;
                    if(trial%128==127)w=Math.Max(50f,w*.86f);
                }
                // The side bands have ample space. A deterministic safe layout
                // is used if an exceptionally unlucky seed exhausts rejection.
                if(!placed)return Fallback(seed);
                result[i]=Build(rng,x/1280f,y/720f,w,i);
            }
            return result;
        }
        static Eye Build(Random rng,float x,float y,float width,int i)
        {
            return new Eye{X=x,Y=y,Width=width,Angle=R(rng,-31,31),OpenAt=EyesBegin+i*.135f+R(rng,0,.14f),
                Duration=R(rng,.42f,.66f),RestOpacity=R(rng,.78f,1f),BlinkPeriod=R(rng,5.1f,9.3f),BlinkPhase=R(rng,0,4)};
        }
        static Eye[] Fallback(int seed)
        {
            var rng=new Random(seed);var result=new Eye[EyeCount];
            for(int i=0;i<EyeCount;i++){
                bool right=(i&1)!=0;int slot=i/2,col=slot&1,row=slot/2;
                float px=88+col*164+R(rng,-14,14),py=82+row*180+R(rng,-13,13);
                result[i]=Build(rng,(right?1280-px:px)/1280f,py/720f,R(rng,64f,105f),i);
            }
            return result;
        }
        internal static float Aperture(Eye eye,float elapsed)
        {
            float q=Ease((elapsed-eye.OpenAt)/eye.Duration);
            if(q<1f)return q;
            // Occasional individual natural eyelid blink, never a global flicker.
            float rest=elapsed-ClassAt-1.6f;
            if(rest<=0)return 1f;
            float b=(rest+eye.BlinkPhase)%eye.BlinkPeriod;
            if(b>.24f)return 1f;
            float close=Ease(1f-Math.Abs((b-.12f)/.12f));
            return 1f-.93f*close;
        }
        internal static double PresentedDelta(double lastPaint,double now)
            =>lastPaint<0?0:Math.Min(.15,Math.Max(0,now-lastPaint));
        internal static float RevealAlpha(float elapsed)=>Ease((elapsed-ClassAt)/.68f);
        internal static float TitleAlpha(float elapsed)=>Ease(elapsed/.63f);
        internal static float TitleLift(float elapsed)=>Ease((elapsed-TitleSettle)/.75f);
    }
}
