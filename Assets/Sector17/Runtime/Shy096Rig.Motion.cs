using UnityEngine;

namespace Sector17
{
    internal sealed partial class Shy096Rig
    {
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Pulse(float t,float width)=>Mathf.Exp(-t*t/(width*width));
        static float Cycle(float t,float length)=>Mathf.Repeat(t,length);
        static float Wave(float t)=>Mathf.Sin(t*2*Mathf.PI);
        internal const float WalkStride=.82f;
        internal const float ChaseCadence=2.35f;

        // Phase in seconds except for the short, one-shot gestures, whose intensity
        // is the normalized progress. Actual walked distance drives the shuffling feet.
        internal void Pose(Motion mode,float phase,float intensity=1f,float stepCycles=-1){
            float t=phase,w=Mathf.Clamp01(intensity);
            bool walking=mode==Motion.Pace, panicking=mode==Motion.Distress||mode==Motion.Wail;
            bool chasing=mode==Motion.Pursuit||mode==Motion.Lunge;
            float crouch=mode==Motion.Seated?1:mode==Motion.Sink?Ease(0,1,w):mode==Motion.Stand?1-Ease(.12f,.92f,w):0;
            float attack=mode==Motion.Lunge?Ease(0,1,w):mode==Motion.Sink?1-Ease(0,.27f,w):0;
            float start=mode==Motion.Startle?w:1;
            float cover=panicking||mode==Motion.Seated?1:mode==Motion.Startle?Ease(.15f,.90f,w):
                        mode==Motion.Launch?1-Ease(.10f,.92f,w):mode==Motion.Sink?Ease(.33f,.98f,w):
                        mode==Motion.Stand?1-Ease(.08f,.60f,w):0;
            float alarm=panicking?1:mode==Motion.Startle?Ease(.1f,1,w):mode==Motion.Launch?1-w:0;
            float flinch=mode==Motion.Startle?Pulse(start-.32f,.21f):0;
            float run=chasing?1:mode==Motion.Launch?Ease(.06f,.93f,w):mode==Motion.Sink?1-Ease(0,.57f,w):0;
            float shift=walking?w:0;
            float shout=mode==Motion.Wail?w:0;
            float breath=Mathf.Sin(2.07f*t+.29f*Mathf.Sin(1.37f*t));
            float sobTime=Cycle(t+.094f*Mathf.Sin(t*4.04f),1.85f);
            float hiccup=Pulse(sobTime-.24f,.105f)+.70f*Pulse(sobTime-.51f,.076f)+.44f*Pulse(sobTime-.83f,.14f);
            float shake=alarm*(Mathf.Sin(27*t)+.47f*Mathf.Sin(40.9f*t))*(.5f+.67f*hiccup);
            float heave=(alarm+crouch*.48f)*hiccup;
            float grief=alarm*(.5f+.5f*Mathf.Sin(2.69f*t+.8f*Mathf.Sin(1.35f*t)));
            float rise=mode==Motion.Stand?Mathf.Sin(Mathf.PI*w):0;
            float collapse=mode==Motion.Sink?Mathf.Sin(Mathf.PI*w):0;
            float rocking=crouch*Mathf.Sin(t*2.15f+.32f*Mathf.Sin(t*3));
            float breathe=breath*.91f+heave*.9f;
            float gait=stepCycles<0?t*(chasing?ChaseCadence:.61f):stepCycles;
            if(mode==Motion.Launch)gait=(w-1)*.52f;
            float stride=Wave(gait+.22f);
            float stepWeight=shift+run;
            float support=Wave(gait-.045f);
            float bob=.5f-.5f*Wave(2*gait-.08f);
            float quiet=Mathf.Clamp01(1-alarm-crouch-run);
            float look=Pulse(Cycle(t,8.35f)-3.36f,.59f)-.78f*Pulse(Cycle(t,8.35f)-6.19f,.89f);
            float reach=attack*(1-collapse);

            float lift=1.124f+.004f*breathe-shift*(.026f+.022f*bob)-run*(.105f+.096f*bob)
                -.13f*attack-alarm*(.13f+.10f*grief+.025f*heave)+.08f*shout-.086f*flinch;
            float lean=9+2.35f*breath+4*shift+run*18+15*attack+alarm*(20+9*grief)+6*heave-37*shout
                       -17*flinch+collapse*12+rise*18;
            float sway=stepWeight*support+alarm*.68f*Mathf.Sin(2.35f*t)+.18f*breath;
            joints[pelvis].localPosition=V(.038f*sway,Mathf.Lerp(lift,.17f+.01f*rocking,crouch),-.09f*crouch-.052f*flinch);
            joints[pelvis].localRotation=Quaternion.Euler(6*crouch+3*run,(shift*5+run*9)*stride,2*sway);
            joints[chest].localRotation=Quaternion.Euler(Mathf.Lerp(lean,23+5*rocking+4*heave,crouch),
                -stride*(shift*11+run*24)+quiet*(3*look+2*breath)+alarm*6*Mathf.Sin(t*3.1f)+attack*14,
                -4*sway+alarm*(shake+3.1f*Mathf.Sin(1.83f*t))+crouch*4);
            joints[chest].localScale=V(1+.011f*breathe,1,1+.023f*breathe+.032f*shout);
            joints[neck].localRotation=Quaternion.Euler(7+4*breath+alarm*7+6*crouch-26*run-9*shout-12*flinch,-5*quiet*look,0);
            joints[head].localRotation=Quaternion.Euler(-8+alarm*(3+3*heave+shake)+5*crouch-6*run-10*reach-8*shout-10*flinch,
                 quiet*(5*Mathf.Sin(.84f*t)+19*look)+run*stride*13+alarm*(4*Mathf.Sin(t*4.7f)+shake),
                 quiet*(-5+7*look)+alarm*(6*Mathf.Sin(3.1f*t)-shake)+6*crouch+5*reach);
            // Keep the full-size mesh and arm/leg lengths in low B1/B2 galleries.
            // Lower the hips, lean at the spine and let the existing foot and hand IK place the limbs.
            if(Headroom<StandingHeight-.06f){
                float limit=(Headroom-.08f)/WorldScale;
                float Crown()=>transform.InverseTransformPoint(joints[head].TransformPoint(V(0,.31f,-.015f))).y+.025f;
                float dip=Mathf.Max(0,Crown()-limit);
                if(dip>.001f){
                    float bend=Mathf.Min(46f,dip*53f);
                    joints[chest].localRotation*=Quaternion.Euler(bend,0,0);
                    joints[neck].localRotation*=Quaternion.Euler(-bend*.54f,0,0);
                    joints[pelvis].localPosition-=Vector3.up*Mathf.Max(0,Crown()-limit);
                }
            }
            float gape=Mathf.Clamp01(.018f+.018f*breath+.23f*heave+.15f*alarm+.71f*shout+.18f*flinch+
                                     run*(.90f+.061f*Mathf.Sin(t*8.9f))+.032f*crouch);
            joints[jaw].localPosition=V(.003f*shake,.109f-.158f*gape,-.014f-.012f*gape);
            joints[jaw].localRotation=Quaternion.Euler(13*gape,0,gape*(1.9f*Mathf.Sin(t*5)+shake));
            float blink=Pulse(Cycle(t,4.87f)-2.15f,.079f)+Pulse(Cycle(t,7.37f)-5.8f,.065f);
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;
                float squint=blink*quiet+.84f*cover+.20f*heave-.6f*shout+.04f*s;
                joints[eyelid[i]].localScale=V(1,Mathf.Clamp(1-squint+.2f*run,.10f,1.24f),1);
                float cycle=Cycle(gait+.5f*i,1);
                float swing=Wave(cycle+.22f);
                float footBack=s>0?-.048f:.048f;
                Vector3 sole=V(s*(.103f+.067f*alarm),.069f,footBack);
                float roll=0;
                if(stepWeight>0){
                    float stance=chasing?.282f:.61f;
                    float air=Mathf.Clamp01((cycle-stance)/(1-stance));
                    float foot=cycle<stance?1-2*cycle/stance:Mathf.Lerp(-1,1,Ease(.08f,.92f,air));
                    float liftFoot=Mathf.Sin(air*Mathf.PI);
                    float travel=chasing?Mathf.Lerp(.51f,.63f,w):WalkStride*.305f;
                    float height=liftFoot*(chasing?.24f+.21f*(1-air):.062f);
                    roll=chasing?58*liftFoot*(1-air)-13*Pulse(air-.89f,.10f):12*liftFoot*(1-air)-5*Pulse(air-.86f,.1f);
                    var footGoal=V(s*(.092f+.026f*liftFoot),.070f+height,travel*foot);
                    sole=Vector3.Lerp(sole,footGoal,stepWeight);
                }
                sole=Vector3.Lerp(sole,V(s*.201f,.073f,.51f-.077f*s),crouch);
                Chain(hip[i],knee[i],.565f,.518f,sole,V(s*(.110f+.20f*crouch),.04f,1));
                joints[ankle[i]].rotation=transform.rotation*Quaternion.Euler(roll*stepWeight-4*crouch,s*(7+11*crouch),0);

                // Shoulder elevation and clavicle protraction precede the reach.
                joints[shoulder[i]].localPosition=V(s*(.160f-.014f*cover),.603f+.009f*breathe+.041f*cover+
                    .027f*flinch+.014f*heave+.010f*shift*swing,.011f+.047f*cover+.032f*reach);
                var upper=Pos(shoulder[i]);
                var relaxed=upper+V(s*(.052f+.012f*breath),-1.122f+.015f*breath+.02f*shift,.084f-.16f*shift*swing+.027f*s);
                var runHand=upper+V(s*(.191f+.043f*swing),-.66f-.21f*swing,-.098f-.72f*swing);
                var wrist=Vector3.Lerp(relaxed,runHand,run);
                wrist=Vector3.Lerp(wrist,upper+V(s*.155f,-.35f+.084f*s,1.06f-.076f*s),reach);
                float panicSide=.047f+.005f*s+.004f*shake+.023f*shout;
                var cupped=Face.TransformPoint(V(s*panicSide,-.135f+.010f*s+.012f*heave+.009f*rocking,.028f+.011f*heave));
                var faceHand=transform.InverseTransformPoint(cupped);
                float arc=4*cover*(1-cover);
                wrist=Vector3.Lerp(wrist,faceHand,cover)+V(s*.23f,0,.36f)*arc+V(s*.12f,.045f,-.22f)*flinch;
                var pole=Vector3.Lerp(V(s*.48f,-.26f,-1),V(s*(.68f+.092f*shake),-.97f,.61f),cover);
                Chain(shoulder[i],elbow[i],UpperArm,Forearm,wrist,pole);
                var rest=transform.rotation*Quaternion.Euler(6+run*(8-32*swing)-88*reach,s*(9+14*run),s*(-6-8*run));
                var shield=joints[head].rotation*Quaternion.Euler(-29+4*heave,s*8,s*(174-2*shake));
                // Route the wrist through a fixed half-turn so small changes of head
                // angle cannot flip the shortest rotation from one side to the other.
                var mid=transform.rotation*Quaternion.Euler(-36,s*18,s*84);
                joints[hand[i]].rotation=cover<.5f?Quaternion.Slerp(rest,mid,cover*2):
                    Quaternion.Slerp(mid,shield,2*cover-1);
                for(int f=0;f<5;f++){
                    float reflex=.5f+.5f*Mathf.Sin(3.4f*t+f*.79f+1.6f*i);
                    float hook=6+5*reflex+cover*(3+4*heave)+run*(21+9*swing)-22*reach;
                    float fan=(f-1.45f)*(2+3.8f*reach+1.6f*cover);
                    int a=knuckle[i,f],b=curlJoint[i,f];
                    joints[a].localRotation=f==4?Quaternion.Euler(-hook*.52f,s*(14+12*cover),-s*13*reach):
                        Quaternion.Euler(-hook,s*2*reflex,s*fan);
                    joints[b].localRotation=Quaternion.Euler(-hook*(f==4?.53f:.84f)-8*heave,0,0);
                }
            }
            PoseBriar(cover);
        }
    }
}
