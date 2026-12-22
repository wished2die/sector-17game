using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // One vertex-painted body and two hinged wings per creature, shared by its whole flock.
    // Forward is +Z. All geometry and audio are generated here, no ripped assets.
    internal sealed class AmbientFieldArt
    {
        internal readonly Material Skin;
        readonly List<Mesh> owned = new List<Mesh>();
        readonly Mesh[,] shapes = new Mesh[4,3];
        readonly AudioClip[] calls = new AudioClip[4];
        static Color32 C(int r,int g,int b) => new Color32((byte)r,(byte)g,(byte)b,255);
        internal AmbientFieldArt(IndustrialArt industrial)
        {
            Skin=industrial.Paint("#FFFFFA",.04f,0,Stock.Canvas);
            if(Skin.HasProperty("_TintByVertex")) Skin.SetFloat("_TintByVertex",1);
        }

        static void Oval(DetailMesh m,Vector3 c,Vector3 r,Color col)
        {
            const int rings=5, sides=9;
            Vector3 P(int j,int k) {
                float lat=(float)j/rings*Mathf.PI-.5f*Mathf.PI, angle=k*(Mathf.PI*2/sides);
                return c+Vector3.Scale(r,new Vector3(Mathf.Cos(lat)*Mathf.Cos(angle),Mathf.Sin(lat),Mathf.Cos(lat)*Mathf.Sin(angle)));
            }
            for(int j=0;j<rings;j++)for(int k=0;k<sides;k++) {
                var a=P(j,k);var b=P(j,k+1);var h=P(j+1,k);var d=P(j+1,k+1);
                var tone=col*(.84f+.16f*j/rings);
                if(j>0)m.Tri(a,h,b,tone);
                if(j<rings-1)m.Tri(b,h,d,tone);
            }
        }
        static void Vane(DetailMesh m,Vector3 root,Vector3 tip,float width,Color color) {
            var d=tip-root;
            var n=new Vector3(d.z,0,-d.x).normalized*width;
            var c=Vector3.Lerp(root,tip,.44f);
            var ridge=c+Vector3.up*(width*.18f);
            m.Leaf(root,c+n,ridge,color);m.Leaf(ridge,c+n,tip,color);
            m.Leaf(root,ridge,c-n,color*.83f);m.Leaf(ridge,tip,c-n,color*.83f);
        }
        static DetailMesh Body(int k)
        {
            var m=new DetailMesh();
            if(k==3) {
                var charcoal=C(49,39,26);
                Oval(m,Vector3.zero,new Vector3(.012f,.014f,.042f),charcoal);
                Oval(m,new Vector3(0,.01f,.041f),new Vector3(.013f,.012f,.014f),charcoal);
                for(int s=-1;s<=1;s+=2)m.Stem(new Vector3(0,.015f,.04f),new Vector3(.023f*s,.04f,.068f),.0025f,.0015f,charcoal,4);
                return m;
            }
            bool raven=k==0, magpie=k==1, shore=k==2;
            Color dark=raven?C(45,49,60):magpie?C(29,40,47):C(118,105,78);
            Color iridescence=raven?C(62,68,85):magpie?C(46,83,91):C(145,129,95);
            Color belly=raven?dark:magpie?C(226,223,199):C(218,210,182);
            Oval(m,new Vector3(0,0,-.015f),new Vector3(.094f,.107f,.217f),belly);
            Oval(m,new Vector3(0,.043f,-.044f),new Vector3(.092f,.083f,.183f),dark);
            Oval(m,new Vector3(0,.065f,.145f),new Vector3(.077f,.096f,.113f),dark);
            Oval(m,new Vector3(0,.119f,.203f),new Vector3(.072f,.071f,.086f),dark);
            Color beak=shore?C(75,68,53):C(46,46,46);
            m.Stem(new Vector3(0,.112f,.253f),new Vector3(0,.095f,shore?.411f:raven?.382f:.346f),shore?.018f:raven?.044f:.033f,.003f,beak,6);
            for(int s=-1;s<=1;s+=2) {
                Oval(m,new Vector3(.063f*s,.137f,.222f),Vector3.one*.013f,C(19,17,14));
                Oval(m,new Vector3(.073f*s,.142f,.225f),Vector3.one*.0034f,C(209,199,160));
                // Folded scapulars stay visible even when the primaries are spread.
                Oval(m,new Vector3(.072f*s,.046f,-.063f),new Vector3(.041f,.058f,.151f),iridescence);
                Vector3 leg=new Vector3(.047f*s,-.073f,-.012f),foot=new Vector3(.056f*s,-.162f,-.003f);
                m.Stem(leg,foot,shore?.006f:.01f,.006f,beak,5);
                m.Stem(foot,foot+new Vector3(.022f*s,0,.048f),.006f,.002f,beak,4);
                m.Stem(foot,foot+new Vector3(-.018f*s,0,.039f),.005f,.001f,beak,4);
            }
            for(int f=-2;f<=2;f++) {
                float z=(magpie?.505f:raven?.36f:.25f)-Mathf.Abs(f)*(raven?.037f:.021f);
                Vane(m,new Vector3(.013f*f,.034f,-.14f),new Vector3(.04f*f,.049f,-z),.029f,iridescence);
            }
            return m;
        }
        static DetailMesh Wing(int k,int s)
        {
            var m=new DetailMesh();
            Vector3 P(float x,float y,float z)=>new Vector3(s*x,y,z);
            if(k==3) {
                var black=C(54,34,30);var orange=C(226,111,45);var ochre=C(243,164,54);var cream=C(251,218,156);
                var joint=P(0,0,0);
                var a=P(.045f,.004f,.056f);var b=P(.094f,.009f,.042f);var c=P(.076f,0,-.003f);
                var d=P(.083f,.004f,-.036f);var e=P(.048f,0,-.057f);var f=P(.013f,0,-.039f);
                m.Leaf(joint,a,b,black);m.Leaf(joint,b,c,black);m.Leaf(joint,c,d,black);m.Leaf(joint,d,e,black);m.Leaf(joint,e,f,black);
                m.Leaf(P(.004f,.003f,.006f),P(.044f,.008f,.048f),P(.082f,.012f,.039f),ochre);
                m.Leaf(P(.004f,.003f,.006f),P(.082f,.012f,.039f),P(.063f,.004f,-.004f),orange);
                m.Leaf(P(.005f,.003f,-.003f),P(.069f,.009f,-.029f),P(.048f,.006f,-.047f),orange);
                m.Leaf(P(.052f,.012f,.043f),P(.063f,.013f,.043f),P(.057f,.012f,.036f),cream);
                return m;
            }
            bool raven=k==0,magpie=k==1;
            Color baseCol=raven?C(51,57,69):magpie?C(49,84,92):C(136,122,91);
            Color prim=raven?C(35,40,48):magpie?C(34,54,67):C(85,77,65);
            float span=raven?.70f:magpie?.58f:.60f;
            Vector3 a0=P(0,0,.066f),a1=P(span*.42f,.033f,.137f),a2=P(span*.71f,.018f,.111f),a3=P(span*.89f,0,.064f);
            Vector3 b0=P(0,0,-.136f),b1=P(span*.42f,-.007f,-.16f),b2=P(span*.71f,-.005f,-.089f);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color col){m.Leaf(a,b,c,col);m.Leaf(a,c,d,col);}
            Quad(a0,a1,b1,b0,magpie?C(220,219,196):baseCol);
            Quad(a1,a2,b2,b1,baseCol);m.Leaf(a2,a3,b2,baseCol);
            for(int i=0;i<5;i++){
                float l=Mathf.Lerp(.99f,.63f,i/4f);
                Vector3 tail=P(span*l,-.012f-i*.002f,Mathf.Lerp(.083f,-.188f,i/4f));
                Vane(m,P(span*(.58f-i*.047f),.012f,Mathf.Lerp(.095f,-.045f,i/4f)),tail,raven?.044f:.042f,i%2==0?prim:baseCol);
            }
            if(k==2)Quad(P(.17f,.033f,.013f),P(.39f,.033f,.032f),P(.42f,.014f,.005f),P(.17f,.032f,-.019f),C(220,213,185));
            return m;
        }

        internal Transform Part(Transform holder,int k,int slot)
        {
            if(!shapes[k,slot]) {
                var m=slot==0?Body(k):Wing(k,slot==1?-1:1);
                shapes[k,slot]=m.Finish("Field fauna "+k+" "+slot);owned.Add(shapes[k,slot]);
            }
            var part=IndustrialArt.Group(holder,slot==0?"Body":slot==1?"Left wing":"Right wing",Vector3.zero);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=shapes[k,slot];
            var r=part.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=Skin;r.shadowCastingMode=k<3?ShadowCastingMode.On:ShadowCastingMode.Off;
            return part;
        }

        // Quiet short spatial calls, generated without loading a recording or looping a global bird soundtrack.
        internal AudioClip Sound(int id) {
            if(calls[id])return calls[id];
            const int rate=16000;
            float len=id==0?.58f:id==1?.46f:id==2?.39f:.46f;
            float[] data=new float[(int)(len*rate)];float phase=0,air=0;
            uint random=719u;
            for(int i=0;i<data.Length;i++){
                random=unchecked(1664525u*random+1013904223u);
                float t=i/(float)rate,u=t/len,noise=(random>>9)*(1f/4194304f)-1;
                float f=id==0?226-105*u+11*Mathf.Sin(21*t):id==1?740-280*u:1860-520*u+130*Mathf.Sin(24*t);
                phase+=f*(2*Mathf.PI/rate);air=Mathf.Lerp(air,noise,.22f);
                float env=Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*u)),1.6f);
                float pulse=id==1?Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*69)),2):id==3?Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*46)),3):1;
                float signal=id==3?air:id==2?.54f*Mathf.Sin(phase)+.12f*Mathf.Sin(2*phase):
                    (.42f*Mathf.Sin(phase)+.22f*Mathf.Sin(2*phase)+.12f*Mathf.Sin(3*phase))*(.65f+.35f*Mathf.Sin(phase*.17f))+.42f*air;
                data[i]=signal*env*pulse*.88f;
            }
            var clip=AudioClip.Create("Field: "+id,data.Length,1,rate,false);clip.SetData(data,0);calls[id]=clip;return clip;
        }
        internal void Dispose() {
            foreach(var m in owned)if(m)Object.Destroy(m);
            foreach(var c in calls)if(c)Object.Destroy(c);
        }
    }
}