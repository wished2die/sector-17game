using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        Mesh bogMantle;

        internal void DrapeReeds(Transform parent, float height)
        {
            if (bogMantle == null) bogMantle = WeaveReeds();
            Facet(parent,bogMantle.name,Vector3.zero,new Vector3(1,height,1),Soil,profile:bogMantle);
        }

        // Height is relative to the rig. The folds share a single draw and follow the torso.
        static Mesh WeaveReeds()
        {
            var m = new DetailMesh();
            var pitch = new Color(.07f,.145f,.156f);
            var moss = new Color(.19f,.32f,.242f);
            var lichen = new Color(.35f,.392f,.195f);
            var horn = new Color(.47f,.38f,.272f);
            Vector3 Radial(float a,float x,float y,float z) => new Vector3(Mathf.Sin(a)*x,y,-Mathf.Cos(a)*z);

            for (int i=0;i<32;i++)
            {
                float a=i*Mathf.PI/16;
                Vector3 off=Radial(a+Mathf.PI/2,.055f,0,.051f);
                Vector3 root=Radial(a,.127f,.836f,.134f);
                Vector3 collar=Radial(a,.347f,.774f,.231f);
                Vector3 waist=Radial(a+.095f,.269f,.542f,.212f);
                Vector3 hem=Radial(a-.067f,.328f,.296f+.074f*Mathf.Cos(i*7.81f),.269f);
                Vector3 tip=Radial(a-.19f,.357f,hem.y-.074f-.052f*Mathf.Sin(3.2f*i),.324f);
                Color reed=Color.Lerp(pitch,moss,.45f+.35f*Mathf.Sin(4.5f*i));
                void Fold(Vector3 start,Vector3 end,float x,float y)
                {
                    m.Leaf(start-off*x,end-off*y,start+off*x,reed);
                    m.Leaf(start+off*x,end-off*y,end+off*y,reed*.89f);
                }
                Fold(root,collar,.45f,1);
                Fold(collar,waist,1,.75f);
                Fold(waist,hem,.75f,.91f);
                m.Leaf(hem-off*.91f,tip,hem+off*.91f,reed);
                if (i%2==0)
                {
                    Vector3 fringe=Radial(a,.396f,.744f,.26f);
                    m.Leaf(root-off,fringe,root+off,moss);
                    m.Leaf(collar-off,fringe-Vector3.up*.085f,collar+off,i%6==0 ? lichen : moss);
                    m.Stem(collar,fringe,.012f,0,horn);
                }
            }

            // Bent locks pass over the shoulders, leaving an opening for the face.
            for(int i=-11;i<=11;i++)
            {
                float a=i*.19f;
                Vector3 top=Radial(a,.136f,.999f,.159f);
                Vector3 bend=Radial(a,.212f,.913f,.24f);
                Vector3 fan=Radial(a+.16f,.307f,.759f,.284f);
                Vector3 tip=Radial(a+.27f,.321f,.604f+.13f*Mathf.Sin(12.1f*i),.32f);
                Color tone=Color.Lerp(pitch,moss,.41f+.38f*Mathf.Cos(i*3.1f));
                m.Stem(top,bend,.026f,.042f,tone,6);
                m.Stem(bend,fan,.042f,.025f,tone,6);
                m.Stem(fan,tip,.025f,0,tone,6);
            }
            for(int s=-1;s<=1;s+=2)
            {
                var socket=new Vector3(s*.14f,.948f,-.062f);
                var fork=new Vector3(s*.246f,1.012f,-.092f);
                var blade=new Vector3(s*.298f,1.09f,-.18f);
                m.Stem(socket,fork,.051f,.029f,horn,8);
                m.Stem(fork,blade,.031f,.019f,horn);
                m.Stem(blade,new Vector3(s*.257f,1.156f,-.145f),.019f,0,lichen);
                m.Stem(fork,new Vector3(s*.376f,1.045f,.036f),.022f,0,horn);
                m.Stem(blade,new Vector3(s*.384f,1.14f,-.25f),.016f,0,horn);
            }
            return m.Finish("Тростниковая мантия");
        }
    }
}
