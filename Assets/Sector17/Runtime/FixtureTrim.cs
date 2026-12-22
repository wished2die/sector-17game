using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        Mesh portalFittings,caseFittings;
        static Mesh CastTrim(bool doorway)
        {
            var mesh=new DetailMesh();
            Color steel=new Color32(120,124,115,255),rim=new Color32(174,151,108,255),
                iron=new Color32(50,49,46,255),ink=new Color32(31,35,38,255);
            Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            void Bar(float x,float y,float z,float w,float h,float d,Color c,float roll=0)
                =>mesh.Block(V(x,y,z),V(w,h,d),c,Quaternion.Euler(0,0,roll));
            for(int s=-1;s<=1;s+=2)
            {
                if(doorway)
                {
                    Bar(s*1.052f,.119f,0,.512f,.233f,.595f,iron);
                    Bar(s*1.052f,.046f,0,.541f,.082f,.61f,steel);
                    Bar(s*1.297f,1.14f,-.05f,.094f,2.1f,.112f,rim);
                    Bar(s*.772f,2.338f,-.27f,.639f,.209f,.051f,ink);
                    for(int i=0;i<6;i++) Bar(s*(.55f+i*.089f),2.338f,-.301f,.036f,.194f,.018f,i==0?rim:steel,s*23);
                    for(int i=0;i<4;i++)
                    {
                        float y=.24f+i*.61f;
                        Bar(s*1.292f,y,-.066f,.167f,.094f,.187f,iron);
                        for(int j=-1;j<=1;j+=2)
                        {
                            Bar(s*1.10f+j*.094f,y,-.298f,.064f,.064f,.028f,ink,45);
                            Bar(s*1.10f+j*.094f,y,-.314f,.042f,.042f,.017f,steel,45);
                        }
                    }
                    Bar(s*.41f,2.31f,-.297f,.037f,.24f,.067f,rim);
                    Bar(s*.403f,2.096f,-.169f,.828f,.057f,.142f,steel);
                    Bar(s*.174f,2.047f,-.227f,.365f,.032f,.037f,rim,s*16);
                }
                else
                {
                    Bar(s*.384f,.047f,0,.171f,.096f,.731f,ink);
                    Bar(s*.384f,.695f,0,.085f,.058f,.762f,rim);
                    Bar(s*.384f,.465f,.355f,.097f,.323f,.026f,steel);
                    Bar(s*.54f,.425f,0,.034f,.19f,.368f,ink);
                    Bar(s*.565f,.446f,0,.048f,.049f,.346f,steel);
                    Bar(s*.503f,.326f,-.339f,.056f,.55f,.054f,steel);
                    for(int j=0;j<3;j++)
                        Bar(s*.499f,.089f+j*.219f,-.372f,.03f,.03f,.02f,ink,45);
                }
            }
            if(!doorway)
            {
                Bar(0,.222f,-.354f,.361f,.132f,.025f,iron);
                for(int j=0;j<14;j++)Bar(-.143f+.022f*j,.229f,-.37f,j%3==0?.014f:.006f,.079f,.012f,steel);
            }
            return mesh.Finish(doorway?"Латунная обвязка шлюза":"Оковка ящика");
        }
    }
}
