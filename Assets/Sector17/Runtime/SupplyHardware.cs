using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        readonly Mesh[] fittings=new Mesh[12];
        Material fittingsStock;
        internal void FitHardware(Transform root,int id)
        {
            if(id<0 || id>=fittings.Length) return;
            if(fittings[id]==null) fittings[id]=Hardware(id);
            if(fittingsStock==null)
            {
                fittingsStock=Paint("#FFFEFC",.26f,0,Stock.Hide);
                fittingsStock.SetFloat("_TintByVertex",1);
            }
            Facet(root,"Фурнитура",Vector3.zero,Vector3.one,fittingsStock,false,fittings[id]);
        }

        // All trim on a supply is a single cached vertex-coloured mesh, including threads and hinges.
        static Mesh Hardware(int id)
        {
            var m=new DetailMesh();
            Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
            Color C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            Color steel=C(0xB4B6A8),gun=C(0x51575A),black=C(0x252229),brass=C(0xC19B60),
                thread=C(0xDBBD8B),ochre=C(0xC5903B),red=C(0xA44532),rust=C(0x692E24),ink=C(0x3D3834);
            void Plate(float x,float y,float z,float w,float h,float d,Color c,float roll=0)
                =>m.Block(P(x,y,z),P(w,h,d),c,Quaternion.Euler(0,0,roll));
            void Cord(Vector3 a,Vector3 b,float r,Color c)=>m.Stem(a,b,r,r,c,7);
            void Hoop(float y,float r,float w,Color color,int teeth=0)
            {
                int count=teeth>0?teeth:20;
                for(int i=0;i<count;i++)
                {
                    float t=i*2*Mathf.PI/count,t1=(i+1)*2*Mathf.PI/count;
                    Vector3 a=P(Mathf.Sin(t),0,Mathf.Cos(t)),b=P(Mathf.Sin(t1),0,Mathf.Cos(t1));
                    if(teeth==0) Cord(a*r+Vector3.up*y,b*r+Vector3.up*y,w,color);
                    else Cord(a*r+Vector3.up*(y-w),a*r+Vector3.up*(y+w),.005f,color);
                }
            }
            void Seal(float z,float y,float size)
            {
                for(int j=0;j<4;j++) Plate(-size*.32f,y+(.36f-j*.16f)*size,z,
                    size*(j==2?.27f:.45f),.009f,.006f,ink);
                Plate(.04f,y,z,.014f,.056f,.008f,red);
            }
            switch(id)
            {
                case 0:
                    // Gusset, teeth of the zip, double welt, reinforced webbing and brass slide locks.
                    for(int s=-1;s<=1;s+=2)
                    {
                        float x=s*.285f;
                        Plate(0,.234f,.124f*s,.735f,.025f,.03f,rust);
                        Plate(0,-.224f,.146f*s,.72f,.022f,.023f,rust);
                        Plate(s*.379f,0,.135f,.023f,.422f,.027f,rust);
                        Plate(s*.391f,.015f,0,.032f,.30f,.223f,rust);
                        Plate(s*.397f,.014f,0,.033f,.256f,.201f,red);
                        Plate(x,0,.183f,.066f,.458f,.025f,black);
                        Plate(x,.25f,0,.07f,.018f,.307f,black);
                        Plate(x,-.027f,.198f,.093f,.083f,.02f,brass);
                        Plate(x,-.027f,.21f,.068f,.051f,.012f,ink);
                        Plate(x,-.026f,.217f,.076f,.011f,.009f,brass);
                        Plate(x,.081f,.201f,.063f,.136f,.014f,gun);
                        Plate(x,.104f,.209f,.037f,.012f,.008f,brass);
                        for(int k=0;k<8;k++)
                            Plate(x+s*.021f,.046f+k*.017f,.211f,.005f,.010f,.005f,thread);
                        for(int k=0;k<12;k++)
                            Plate(-.211f+.038f*k,s<0?-.203f:.071f,s<0?.155f:.178f,.021f,.006f,.006f,thread);
                    }
                    Plate(0,.246f,-.015f,.723f,.017f,.04f,ink);
                    for(int k=0;k<27;k++) Plate(-.235f+.018f*k,.256f,-.015f,.008f,.009f,.035f,steel*.73f);
                    Plate(.172f,.263f,-.024f,.062f,.018f,.052f,brass);
                    Plate(.172f,.26f,.055f,.038f,.014f,.119f,brass);
                    Plate(.172f,.269f,.085f,.018f,.005f,.036f,ink);
                    Plate(0,.137f,.178f,.25f,.074f,.013f,rust);
                    Plate(0,.14f,.187f,.221f,.056f,.008f,ink);
                    for(int k=0;k<14;k++)
                        Plate(-.092f+.014f*k,.139f,.193f,k%3==0?.009f:.005f,.03f,.006f,thread);
                    break;
                case 1:
                    Hoop(.19f,.184f,.011f,ink);Hoop(.316f,.187f,.009f,brass);
                    Hoop(-.302f,.184f,.01f,steel); Hoop(.36f,.134f,.014f,black);
                    for(int k=0;k<3;k++) Hoop(-.162f-k*.044f,.184f,.007f,gun);
                    for(int k=0;k<10;k++) Plate(-.075f+k*.016f,-.033f,.186f,k%2==0?.009f:.004f,.041f,.005f,ink);
                    Hoop(.263f,.189f,.039f,brass,24);
                    break;
                case 2:
                    for(int k=0;k<10;k++)
                        Plate(-.247f+.054f*k,.054f-.012f*k,.225f,.006f,.065f,.007f,thread,-5+k*1.1f);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var center=P(s*.348f,-s*.079f,0);
                        var n=P(s*.976f,-s*.223f,0);
                        var side=P(.223f,.976f,0);
                        for(int j=0;j<18;j++)
                        {
                            float t=j*Mathf.PI/9,q=t+Mathf.PI/9;
                            Vector3 A(float angle)=>center+(Mathf.Cos(angle)*side+Mathf.Sin(angle)*Vector3.forward)*.08f;
                            m.Leaf(center,A(t),A(q),ink);
                            Cord(A(t),A(q),.011f,thread);
                        }
                        Cord(center-n*.022f,center,.081f,ink);
                    }
                    break;
                case 3: case 7: case 9:
                    bool specimen=id==7;
                    float r=specimen?.15f:.17f,cap=specimen?.164f:.118f;
                    Hoop(specimen?.229f:.224f,cap,.009f,gun);
                    Hoop(.28f,cap,.032f,id==3?rust:brass,21);
                    Hoop(specimen?-.229f:-.204f,r,.009f,steel);
                    Hoop(specimen?.17f:.117f,r,.008f,id==3?red:ochre);
                    for(int j=0;j<6;j++)
                    {
                        float y=-.148f+j*.042f;
                        Cord(P(-r,y,-.022f),P(-r,y,j%2==0?.046f:.016f),.004f,thread);
                    }
                    Seal(specimen?.159f:.182f,-.03f,.135f);
                    break;
                case 4:
                    Hoop(.174f,.097f,.015f,gun); Hoop(-.179f,.091f,.014f,steel);
                    Hoop(-.224f,.055f,.015f,red);Hoop(.335f,.029f,.006f,black);
                    Plate(0,.194f,0,.324f,.027f,.103f,steel);
                    for(int i=0;i<5;i++) Plate(-.027f,-.135f+i*.055f,.089f,.042f,.006f,.009f,red);
                    break;
                case 5:
                    for(int s=-1;s<=1;s+=2)
                    {
                        Plate(s*.284f,0,.119f,.035f,.359f,.017f,ink);
                        for(int k=0;k<20;k++)Plate(-.271f+k*.0285f,.201f*s,.128f,.01f,.044f,.01f,brass);
                    }
                    Plate(.122f,.026f,.14f,.084f,.119f,.008f,rust);
                    for(int k=0;k<13;k++) Plate(-.137f+.021f*k,-.078f,.143f,k%3==1?.015f:.008f,.05f,.006f,ink);
                    break;
                case 6:
                    var axis=Quaternion.Euler(32,7,-54)*Vector3.up;
                    var tip=P(.12f,.09f,.09f)+axis*.315f;
                    Cord(tip-axis*.054f,tip,.081f,gun);
                    for(int j=0;j<3;j++) Cord(tip-axis*(.026f*j+.009f),tip-axis*.026f*j,.082f,brass);
                    for(int j=0;j<3;j++)Plate(-.08f+j*.085f,.02f,.106f,.05f,.05f,.025f,gun,45);
                    break;
                case 8:
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 foot=P(s*.14f,-.19f,0);
                        for(int k=-1;k<=1;k+=2)
                        {
                            Vector3 claw=P(s*.226f,-.069f,k*.113f);
                            m.Stem(foot,claw,.031f,.018f,brass,5);
                            m.Stem(claw,P(.158f*s,.059f,.086f*k),.02f,.001f,steel);
                            m.Stem(P(0,-.232f,0),P(s*.156f,-.12f,.12f*k),.077f,.036f,gun);
                        }
                    }
                    Hoop(-.189f,.132f,.022f,brass);
                    Hoop(-.216f,.103f,.015f,gun);
                    break;
                case 10:
                    Hoop(.203f,.017f,.01f,ink);
                    for(int k=0;k<6;k++)
                    {
                        float t=k*Mathf.PI/3;
                        Vector3 Seam(float angle)=>P(.312f*Mathf.Sin(t)*Mathf.Sin(angle),.03f+.177f*Mathf.Cos(angle),.288f*Mathf.Cos(t)*Mathf.Sin(angle));
                        for(int j=0;j<7;j++)Cord(Seam(j*.26f),Seam((j+1)*.26f),.006f,ink);
                    }
                    Plate(0,.036f,.27f,.108f,.018f,.006f,red);
                    Plate(0,.036f,.27f,.018f,.084f,.007f,red);
                    Plate(0,-.071f,.416f,.47f,.028f,.015f,ink);
                    break;
                case 11:
                    for(int s=-1;s<=1;s+=2)
                    {
                        Plate(-.052f,.298f,.094f*s,.119f,.12f,.031f,gun,45);
                        Plate(-.052f,.298f,.115f*s,.07f,.071f,.019f,brass,45);
                        Plate(-.052f,.298f,.126f*s,.05f,.012f,.012f,ink,-22);
                        for(int k=0;k<5;k++)Plate(.044f-k*.017f,-.237f+k*.083f,.103f*s,.216f,.019f,.019f,gun,12);
                    }
                    break;
            }
            return m.Finish("Снаряжение · "+id);
        }
    }
}
