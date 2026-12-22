using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Original low-poly view props. Shapes are sealed ornamental game meshes, with no simulation or internals.
    internal static class SketchCompactWeaponArt
    {
        internal static RangedArtPose Build(IndustrialArt art,Transform parent,RangedItem item)
        {
            var prop=new CompactShell(art,parent,item.Style,item.Family);
            RangedArtPose pose;
            switch(item.Family){
                case RangedFamily.Pistol:pose=prop.Pistol();break;
                case RangedFamily.Revolver:pose=prop.Revolver();break;
                case RangedFamily.Smg:pose=prop.Smg();break;
                case RangedFamily.Bow:pose=prop.Bow();break;
                case RangedFamily.Crossbow:pose=prop.Crossbow();break;
                case RangedFamily.Nail:pose=prop.FieldTool(0);break;
                case RangedFamily.Harpoon:pose=prop.FieldTool(1);break;
                default:pose=prop.FieldTool(2);break;
            }
            prop.Finish();return pose;
        }

        sealed class CompactShell
        {
            readonly int style;
            Transform root;
            void Joint(string name)
            {
                Finish();
                vertices.Clear();uv.Clear();faces.Clear();paint.Clear();
                root=IndustrialArt.Group(root.parent,name,Vector3.zero);
            }
            readonly List<Vector3> vertices=new List<Vector3>(900);
            readonly List<Vector2> uv=new List<Vector2>(900);
            readonly List<Material> paint=new List<Material>();
            readonly List<List<int>> faces=new List<List<int>>();
            readonly Material body,shadow,trim,grip,wood,cloth,mark,glow,cord;
            static readonly string[] PistolTones={"#82634D","#5B6663","#4B5F6A","#6E745E"};
            static readonly string[] RevolverTones={"#81776C","#594B47","#69515B"};
            static readonly string[] SmgTones={"#7C7661","#536867","#82745F","#817A65"};

            internal CompactShell(IndustrialArt art,Transform parent,int style,RangedFamily family)
            {
                this.style=Mathf.Max(0,style);
                root=IndustrialArt.Group(parent,"Полевой реквизит · "+family+" "+style,Vector3.zero);
                string color=family==RangedFamily.Pistol?PistolTones[this.style%PistolTones.Length]:
                    family==RangedFamily.Revolver?RevolverTones[this.style%RevolverTones.Length]:
                    family==RangedFamily.Smg?SmgTones[this.style%SmgTones.Length]:
                    family==RangedFamily.Nail?"#AC7244":family==RangedFamily.Harpoon?"#3E716A":
                    family==RangedFamily.Blowpipe?"#857750":this.style%2==0?"#876645":"#426E69";
                body=art.Paint(color,.60f,0,Stock.Enamel);
                shadow=art.Paint("#302F30",.55f);
                trim=art.Paint("#96968B",.63f);
                grip=art.Paint("#33342D",.27f,0,Stock.Rubber);
                wood=art.Paint(family==RangedFamily.Revolver?"#765645":"#8A7253",.64f,0,Stock.Timber);
                cloth=art.Paint(family==RangedFamily.Bow?"#8D8B66":"#A19375",.54f,0,Stock.Canvas);
                mark=art.Paint(family==RangedFamily.Bow||family==RangedFamily.Crossbow||family==RangedFamily.Harpoon?"#73A994":
                    family==RangedFamily.Revolver&&style==2?"#B06F75":"#BE925D",.43f,0,Stock.Enamel);
                glow=art.Paint(family==RangedFamily.Harpoon||family==RangedFamily.Bow?"#A5CCAE":"#DAC688",.20f,.22f,Stock.Enamel);
                cord=art.Paint("#716C55",.37f,0,Stock.Canvas);
            }

            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            int Bucket(Material mat)
            {
                int slot=paint.IndexOf(mat);if(slot>=0)return slot;
                slot=paint.Count;paint.Add(mat);faces.Add(new List<int>());return slot;
            }
            void Tri(Vector3 a,Vector3 b,Vector3 c,Material m)
            {
                if(Vector3.Cross(b-a,c-a).sqrMagnitude<.00000000001f)return;
                int first=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.up);
                var list=faces[Bucket(m)];list.Add(first);list.Add(first+1);list.Add(first+2);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Material m){Tri(a,b,c,m);Tri(a,c,d,m);}
            void Box(float x,float y,float z,float w,float h,float l,Material m,float chamfer=.008f,Quaternion? rotation=null)
            {
                float a=w*.5f,b=h*.5f,d=l*.5f,t=Mathf.Min(chamfer,Mathf.Min(a,b)*.72f);
                if(a<.0001f||b<.0001f||d<.0001f)return;
                var q=rotation??Quaternion.identity;var center=V(x,y,z);
                Vector2[] edge={new Vector2(-a+t,-b),new Vector2(a-t,-b),new Vector2(a,-b+t),new Vector2(a,b-t),
                    new Vector2(a-t,b),new Vector2(-a+t,b),new Vector2(-a,b-t),new Vector2(-a,-b+t)};
                for(int i=0;i<edge.Length;i++){
                    var u=edge[i];var v=edge[(i+1)%edge.Length];
                    Vector3 p=center+q*V(u.x,u.y,-d),j=center+q*V(v.x,v.y,-d),
                        k=center+q*V(v.x,v.y,d),f=center+q*V(u.x,u.y,d);
                    Quad(p,j,k,f,m);
                    Tri(center+q*V(0,0,-d),j,p,m);Tri(center+q*V(0,0,d),f,k,m);
                }
            }
            void Capsule(Vector3 start,Vector3 finish,float begin,float end,Material mat,int n=10)
            {
                var axis=(finish-start).normalized;if(axis.sqrMagnitude<.01f)return;
                var side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.92f?Vector3.forward:Vector3.up).normalized;
                var up=Vector3.Cross(axis,side);
                for(int j=0;j<n;j++){
                    float a=6.283185f*j/n,b=6.283185f*(j+1)/n;
                    Vector3 p=side*Mathf.Cos(a)+up*Mathf.Sin(a),q=side*Mathf.Cos(b)+up*Mathf.Sin(b);
                    Quad(start+p*begin,start+q*begin,finish+q*end,finish+p*end,mat);
                    if(begin>.0002f)Tri(start,start+q*begin,start+p*begin,mat);
                    if(end>.0002f)Tri(finish,finish+p*end,finish+q*end,mat);
                }
            }
            void BlockLink(Vector3 a,Vector3 b,float w,float h,Material m)
            {
                var d=b-a;var c=(a+b)*.5f;
                if(d.sqrMagnitude<.000001f)return;
                var normal=Mathf.Abs(d.normalized.y)>.95f?Vector3.forward:Vector3.up;
                Box(c.x,c.y,c.z,w,h,d.magnitude,m,Mathf.Min(w,h)*.18f,Quaternion.LookRotation(d,normal));
            }
            void Band(Vector3 a,Vector3 b,float begin,float end,Material m)=>Capsule(a,b,begin,end,m,12);
            void Plate(float half,float y,float z,float tall,float longZ,Material m)
            {
                for(int side=-1;side<=1;side+=2)
                    Box(side*half,y,z,.009f,tall,longZ,m,.004f);
            }
            void Signage(float half,float y,float z,float height,int signs)
            {
                for(int i=0;i<signs;i++)for(int s=-1;s<=1;s+=2)
                    Box(s*half,y,z+.016f*i,.0027f,height,.008f,mark,.001f,Quaternion.Euler(-22,0,0));
            }
            void RightGrip(bool fabric,float thickness,float height,float back,float tilt)
            {
                var q=Quaternion.Euler(tilt,0,0);
                Box(0,-height*.23f,back,thickness,height,.074f,shadow,.013f,q);
                for(int s=-1;s<=1;s+=2)Box(s*(thickness*.5f-.002f),-.021f,back-.004f,.013f,height*.825f,.066f,fabric?wood:grip,.006f,q);
                Box(0,-height*.73f,back-.018f,thickness+.009f,.020f,.079f,grip,.008f,q);
                if(fabric)for(int i=0;i<4;i++)Box(0,-.013f-i*.020f,back-i*.004f,thickness+.015f,.012f,.080f,cloth,.006f,q);
                else for(int i=0;i<4;i++)for(int s=-1;s<=1;s+=2)
                    Box(s*(thickness*.5f+.006f),-.007f-i*.020f,back-.014f-i*.004f,.004f,.004f,.037f,trim,.001f,q);
            }
            void GripHalo(float reach,float top=.026f)
            {
                // A reference silhouette guard only; no interior controls modeled.
                var a=V(0,top,.009f);var b=V(0,-.033f,.025f);
                var c=V(0,-.041f,reach-.028f);var d=V(0,top,reach);
                BlockLink(a,b,.016f,.017f,shadow);BlockLink(b,c,.014f,.013f,shadow);BlockLink(c,d,.016f,.018f,shadow);
            }
            void Bead(float y,float z,int fading)
            {
                Box(0,y,z,.026f,.014f,.026f,shadow,.004f);
                Box(0,y+.008f,z+.003f,.009f,.011f,.010f,fading==0?mark:glow,.002f);
            }

            internal RangedArtPose Pistol()
            {
                int i=style%4;
                float snout=i==0?.205f:i==1?.175f:i==2?.295f:.224f;
                float tubeY=i==2?.093f:.081f;
                float w=i==3?.066f:i==0?.059f:.052f;
                RightGrip(i==0,w*.84f,.15f,i==0?-.029f:-.026f,i==2?-9:-14);
                GripHalo(i==3?.112f:.087f);
                Box(0,.043f,snout*.25f-.012f,w,.057f,snout+.064f,shadow,.010f);
                Joint("Салазки");
                if(i==0){
                    Box(0,tubeY,.054f,w,.047f,.187f,body,.007f,Quaternion.Euler(-2,0,0));
                    BlockLink(V(-.033f,.068f,.087f),V(-.034f,.11f,.153f),.014f,.012f,trim);
                    Capsule(V(0,tubeY,.111f),V(0,tubeY,snout),.021f,.017f,trim);
                    Band(V(0,tubeY,.129f),V(0,tubeY,.155f),.029f,.029f,cloth);
                    Plate(w*.48f,tubeY,.045f,.021f,.061f,wood);
                    Signage(w*.56f,.085f,.008f,.016f,2);
                } else if(i==1){
                    Box(0,tubeY,(snout-.069f)*.5f,w,.048f,snout+.075f,body,.010f);
                    Plate(w*.46f,.077f,.056f,.015f,.080f,grip);
                    Box(0,.063f,snout-.029f,w+.006f,.020f,.043f,trim);
                    Signage(w*.52f,.081f,-.020f,.018f,3);
                } else if(i==2){
                    Box(0,tubeY,.105f,w+.012f,.047f,.298f,body,.011f);
                    Box(0,tubeY,.248f,w*.79f,.031f,.092f,trim,.007f);
                    Box(0,tubeY+.034f,.139f,.039f,.028f,.076f,shadow,.007f);
                    Box(0,tubeY+.039f,.165f,.021f,.019f,.028f,mark,.004f);
                    Plate(w*.56f,.086f,.151f,.018f,.117f,trim);
                    Signage(w*.60f,.089f,.200f,.014f,4);
                } else {
                    Box(0,tubeY,.087f,w+.017f,.061f,.261f,body,.014f);
                    Plate(w*.64f,.085f,.134f,.032f,.128f,grip);
                    Box(0,tubeY+.027f,.037f,w*.66f,.023f,.115f,trim,.006f);
                    Box(0,tubeY,.218f,w*.73f,.043f,.029f,shadow,.009f);
                    Signage(w*.71f,.083f,.137f,.020f,3);
                }
                float rear=i==1?-.068f:i==0?-.032f:-.042f;
                for(int s=-1;s<=1;s+=2)
                {
                    Box(s*.019f,tubeY+.029f,rear+.014f,.014f,.021f,.030f,shadow,.003f);
                    Box(s*.019f,tubeY+.034f,rear-.002f,.006f,.007f,.004f,glow,.001f);
                    for(int j=0;j<5;j++)
                        Box(s*(w*.5f+.001f),tubeY,rear+.013f*j+.016f,.007f,.033f,.006f,j==0?mark:shadow,.001f,Quaternion.Euler(-14,0,0));
                }
                Bead(tubeY+.025f,snout-.031f,i);
                return new RangedArtPose(V(0,tubeY,snout+.027f),V(-.036f,-.028f,.049f),V(0,tubeY+.042f,snout-.031f));
            }

            internal RangedArtPose Revolver()
            {
                int i=style%3;
                float front=i==0?.201f:i==1?.299f:.240f, cy=i==2?.106f:.087f;
                float pod=i==0?.038f:i==1?.045f:.051f;
                RightGrip(i!=2,.044f,.15f,-.029f,-19);
                GripHalo(.095f,.035f);
                Box(0,.039f,.052f,.055f,.051f,.187f,shadow);
                Box(0,cy+.035f,.043f,pod*1.52f,.030f,.184f,body);
                Joint("Барабан");
                Capsule(V(0,cy,-.017f),V(0,cy,.082f),pod,pod,body,12);
                for(int j=0;j<6-i;j++)
                {
                    float angle=6.28318f*j/(6-i);
                    var c=V(Mathf.Sin(angle)*pod*.68f,cy+Mathf.Cos(angle)*pod*.68f,-.026f);
                    Capsule(c,c+Vector3.forward*.012f,.008f,.009f,mark,7);
                    Capsule(c-Vector3.forward*.001f,c,.004f,.004f,shadow,6);
                }
                Band(V(0,cy,-.024f),V(0,cy,-.007f),pod*1.04f,pod*1.04f,trim);
                Band(V(0,cy,.077f),V(0,cy,.091f),pod*.96f,pod*.92f,shadow);
                for(int s=-1;s<=1;s+=2){
                    Box(s*(pod-.002f),cy,.031f,.010f,pod*.83f,.059f,mark,.006f);
                    Box(s*(pod*.93f),cy+.014f,.043f,.010f,.008f,.022f,trim,.003f);
                }
                Joint("Верхняя рама");
                if(i==0){
                    Capsule(V(0,cy,.084f),V(0,cy,front),.022f,.015f,trim);
                    Box(0,cy+.021f,.145f,.030f,.013f,.110f,body,.004f);
                }else if(i==1){
                    Box(0,cy,.177f,.047f,.053f,.210f,body,.012f);
                    Box(0,cy-.022f,.190f,.034f,.018f,.184f,trim,.005f);
                    Signage(.026f,cy+.003f,.173f,.017f,5);
                    Band(V(0,cy,.270f),V(0,cy,front),.023f,.023f,shadow);
                }else{
                    Box(0,cy,.157f,.083f,.068f,.158f,body,.016f);
                    Plate(.042f,cy-.010f,.158f,.031f,.087f,shadow);
                    Box(0,cy-.033f,.173f,.052f,.023f,.099f,trim,.006f);
                    Signage(.047f,cy,.131f,.019f,4);
                }
                Bead(cy+.029f,front-.039f,i);
                return new RangedArtPose(V(0,cy,front+.026f),V(-.041f,-.026f,.039f),V(0,cy+.046f,front-.039f));
            }

            internal RangedArtPose Smg()
            {
                int i=style%4;
                float front=i==0?.438f:i==1?.349f:i==2?.489f:.505f;
                float cy=i==1?.072f:.089f;
                RightGrip(i==0||i==2,.046f,.149f,-.024f,-11);
                GripHalo(.113f);
                Box(0,cy-.014f,.093f,i==1?.104f:.079f,.088f,.317f,body,.016f);
                Plate(i==1?.052f:.041f,cy,.100f,.048f,.255f,shadow);
                if(i==0){
                    BlockLink(V(0,.087f,-.066f),V(0,.106f,-.250f),.039f,.032f,trim);
                    BlockLink(V(0,.031f,-.061f),V(0,-.011f,-.262f),.031f,.029f,shadow);
                    BlockLink(V(0,.106f,-.250f),V(0,-.029f,-.262f),.045f,.028f,wood);
                    Box(0,.052f,.29f,.090f,.071f,.151f,wood,.015f);
                    Box(0,.060f,.298f,.095f,.078f,.044f,cloth,.008f);
                    Joint("Подача");
                    Box(0,-.071f,.119f,.057f,.164f,.078f,mark,.009f,Quaternion.Euler(-16,0,0));
                }else if(i==1){
                    Box(0,cy,-.066f,.100f,.118f,.098f,grip,.012f);
                    Box(0,cy,.260f,.096f,.078f,.097f,body,.015f);
                    Box(0,cy+.052f,.107f,.065f,.022f,.145f,trim,.008f);
                    Joint("Подача");
                    Box(0,-.071f,.013f,.060f,.153f,.100f,grip,.008f,Quaternion.Euler(-9,0,0));
                }else if(i==2){
                    Box(0,.044f,-.188f,.081f,.077f,.246f,wood,.015f,Quaternion.Euler(4,0,0));
                    Box(0,.021f,-.314f,.074f,.120f,.024f,grip,.007f);
                    Box(0,.071f,.308f,.096f,.083f,.205f,wood,.016f);
                    Joint("Подача");
                    Capsule(V(-.040f,-.054f,.191f),V(.040f,-.054f,.191f),.074f,.074f,body,14);
                    Capsule(V(-.049f,-.054f,.191f),V(-.041f,-.054f,.191f),.049f,.052f,trim);
                }else{
                    Box(0,.058f,-.159f,.083f,.094f,.177f,body,.016f);
                    Box(0,.041f,-.253f,.075f,.114f,.028f,grip,.008f);
                    Box(0,.077f,.346f,.085f,.076f,.215f,grip,.013f);
                    Box(0,cy+.055f,.15f,.044f,.019f,.211f,trim,.004f);
                    for(int n=0;n<5;n++)Box(0,cy+.066f,.058f+.037f*n,.047f,.011f,.018f,shadow,.002f);
                    Joint("Подача");
                    Box(0,-.055f,.128f,.059f,.154f,.080f,shadow,.009f,Quaternion.Euler(-15,0,0));
                }
                Joint("Кожух");
                Capsule(V(0,cy,.262f),V(0,cy,front),i==0?.022f:.029f,.018f,trim);
                Band(V(0,cy,front-.048f),V(0,cy,front-.013f),.029f,.029f,shadow);
                Signage(i==1?.058f:.045f,cy+.012f,i==0?.133f:.164f,.020f,3+i%2);
                for(int s=-1;s<=1;s+=2)
                {
                    Box(s*.021f,cy+.049f,-.035f,.015f,.038f,.032f,shadow);
                    Box(s*.021f,cy+.059f,-.053f,.007f,.011f,.008f,glow,.001f);
                    for(int j=0;j<6;j++)
                        Box(s*(i==1?.056f:.044f),cy-.017f,.041f+j*.025f,.009f,.024f,.008f,j==0?mark:grip,.002f);
                }
                Bead(cy+.053f,front-.088f,i);
                return new RangedArtPose(V(0,cy,front+.038f),V(-.054f,.010f,i==1?.225f:.291f),V(0,cy+.070f,front-.088f));
            }

            internal RangedArtPose FieldTool(int tool)
            {
                if(tool==0){
                    RightGrip(true,.046f,.135f,-.026f,-21);
                    GripHalo(.119f);
                    Box(0,.071f,.126f,.098f,.111f,.259f,body,.024f);
                    Box(0,.124f,.124f,.073f,.032f,.226f,trim,.009f);
                    Box(0,.087f,.255f,.067f,.077f,.055f,grip,.011f);
                    Joint("Подача");
                    Box(0,-.008f,.182f,.081f,.058f,.185f,shadow,.008f);
                    Box(0,.019f,.220f,.089f,.040f,.140f,mark,.005f);
                    Joint("Направляющая");
                    Plate(.049f,.077f,.129f,.055f,.147f,shadow);
                    Signage(.054f,.088f,.139f,.034f,3);
                    Capsule(V(0,.081f,.263f),V(0,.081f,.319f),.032f,.018f,trim);
                    for(int i=0;i<5;i++)Box(0,.142f,.064f+.033f*i,.041f,.010f,.016f,shadow,.002f);
                    return new RangedArtPose(V(0,.081f,.354f),V(-.049f,-.024f,.189f),V(0,.154f,.159f));
                }
                if(tool==1){
                    RightGrip(false,.051f,.146f,-.022f,-16);
                    GripHalo(.117f);
                    Box(0,.067f,.114f,.091f,.091f,.249f,body,.014f);
                    Box(0,.040f,.313f,.080f,.070f,.280f,shadow,.010f);
                    Box(0,.108f,.239f,.047f,.027f,.369f,trim,.006f);
                    Box(0,.084f,.302f,.089f,.060f,.167f,body,.012f);
                    for(int s=-1;s<=1;s+=2){
                        if(s==-1)Plate(.045f,.091f,.302f,.027f,.089f,mark);
                        Capsule(V(s*.054f,.041f,.173f),V(s*.056f,.082f,.345f),.012f,.012f,trim,6);
                    }
                    Joint("Снаряд");
                    Capsule(V(0,.130f,.177f),V(0,.130f,.597f),.010f,.007f,wood,8);
                    Capsule(V(0,.130f,.552f),V(0,.130f,.632f),.027f,.002f,trim,6);
                    Box(0,.124f,.478f,.072f,.016f,.081f,mark,.007f);
                    return new RangedArtPose(V(0,.130f,.647f),V(-.053f,-.002f,.307f),V(0,.153f,.359f));
                }
                Capsule(V(0,.054f,-.165f),V(0,.072f,.545f),.021f,.017f,wood);
                Capsule(V(0,.053f,-.181f),V(0,.054f,-.128f),.025f,.022f,shadow,8);
                for(int j=0;j<12;j++){
                    float z=-.077f+.048f*j;
                    float y=.058f+.014f*(z+.05f)/.56f;
                    Band(V(0,y,z),V(0,y,z+.015f),.022f,.022f,j%4==0?mark:j%3==0?trim:cloth);
                }
                Band(V(0,.071f,.491f),V(0,.072f,.558f),.024f,.021f,trim);
                Box(0,.026f,-.021f,.043f,.051f,.097f,grip,.010f);
                Capsule(V(-.012f,.038f,.308f),V(-.032f,-.041f,.321f),.0025f,.0025f,cord,6);
                Box(-.031f,-.043f,.321f,.023f,.036f,.009f,mark,.003f);
                for(int s=-1;s<=1;s+=2)
                {
                    Capsule(V(s*.013f,.058f,-.133f),V(s*.021f,.076f,-.086f),.005f,.002f,mark,5);
                    Capsule(V(s*.021f,.076f,-.086f),V(s*.011f,.069f,-.046f),.002f,.004f,trim,5);
                }
                Bead(.099f,.455f,1);
                return new RangedArtPose(V(0,.072f,.584f),V(-.031f,.029f,.252f),V(0,.098f,.413f));
            }

            internal RangedArtPose Bow()
            {
                bool dressed=(style&1)!=0;
                float z=dressed?.349f:.375f,span=dressed?.406f:.513f;
                Box(0,.018f,z,.051f,.176f,.062f,wood,.011f,Quaternion.Euler(dressed?7:-4,0,0));
                for(int i=0;i<7;i++)Box(0,-.054f+.019f*i,z,.056f,.012f,.068f,(i%3)==0?mark:cloth,.005f);
                Box(-.027f,.077f,z,.052f,.012f,.033f,trim,.004f);
                for(int s=-1;s<=1;s+=2)Box(0,s*.069f,z,.061f,.009f,.073f,trim,.005f);
                for(int s=-1;s<=1;s+=2){
                    Joint(s>0?"Верхняя дуга":"Нижняя дуга");
                    var a=V(0,s*.081f,z);
                    var b=V(.003f,s*span*.42f,z-.006f);
                    var c=V(.009f,s*span*.75f,z-.042f);
                    var d=V(.014f,s*span,z-(dressed?.111f:.145f));
                    BlockLink(a,b,dressed?.047f:.034f,.039f,body);BlockLink(b,c,dressed?.036f:.028f,.028f,wood);
                    BlockLink(c,d,.022f,.021f,body);
                    if(dressed){
                        Capsule(d-Vector3.right*.026f,d+Vector3.right*.027f,.038f,.038f,shadow,10);
                        Capsule(d-Vector3.right*.031f,d-Vector3.right*.027f,.024f,.024f,trim,10);
                        BlockLink(V(-.004f,s*span*.34f,z+.020f),c,.021f,.019f,mark);
                    } else {
                        BlockLink(c,c+(d-c)*.34f,.038f,.030f,cloth);
                        Capsule(d,d+V(0,s*.015f,.006f),.016f,.009f,trim,7);
                    }
                    Signage(.014f,s*span*.57f,z-.024f,.013f,3);
                    for(int i=0;i<4;i++){
                        var knot=Vector3.Lerp(b,c,.49f+.069f*i);
                        Box(knot.x,knot.y,knot.z,.039f,.008f,.034f,i==0||i==3?trim:cloth,.003f,Quaternion.Euler(-14*s,0,0));
                    }
                }
                Joint("Снаряд");
                const float x=-.041f,y=.091f;
                Capsule(V(x,y,0),V(x,y,.596f),.0067f,.0057f,wood,8);
                Capsule(V(x,y,.578f),V(x,y,.611f),.008f,.008f,cloth,8);
                Capsule(V(x,y,.6f),V(x,y,.654f),.016f,.001f,trim,4);
                Capsule(V(x,y,.014f),V(x,y,.037f),.008f,.008f,mark,7);
                for(int j=0;j<3;j++){
                    var q=Quaternion.Euler(0,0,j*120+15);
                    Vector3 vane=V(x,y,.081f)+q*Vector3.up*.011f;
                    Box(vane.x,vane.y,vane.z,.003f,.019f,.072f,j==1?cloth:mark,.001f,q*Quaternion.Euler(9,0,0));
                }
                return new RangedArtPose(V(x,y,.654f),V(0,-.003f,z),V(x,.122f,z+.070f));
            }

            internal RangedArtPose Crossbow()
            {
                bool small=(style&1)!=0;
                float front=small?.338f:.483f,wing=small?.171f:.274f;
                RightGrip(!small,.046f,.137f,-.023f,-11);
                GripHalo(.105f);
                Box(0,.056f,.104f,small?.071f:.079f,.064f,.321f,small?body:wood,.009f);
                Box(0,.060f,front-.122f,.047f,.050f,.250f,body,.008f);
                Box(0,.093f,.229f,.029f,.015f,.319f,trim,.004f);
                Box(0,.048f,front*.62f,.086f,.039f,.086f,grip,.007f);
                if(!small){
                    Box(0,.033f,-.157f,.060f,.074f,.196f,wood,.012f);
                    Box(0,.019f,-.260f,.068f,.097f,.026f,grip,.006f);
                } else {
                    Box(0,.048f,.06f,.078f,.037f,.150f,shadow,.008f);
                }
                Signage(small?.041f:.047f,.064f,.167f,.018f,3);
                for(int s=-1;s<=1;s+=2){
                    Box(s*.027f,.108f,.053f,.009f,.041f,.029f,body,.003f);
                    Box(s*.027f,.129f,.053f,.009f,.006f,.021f,glow,.002f);
                }
                for(int s=-1;s<=1;s+=2){
                    Joint(s>0?"Верхняя дуга":"Нижняя дуга");
                    var a=V(s*.035f,.068f,front-.110f);var b=V(s*wing*.65f,.067f,front-.151f);
                    var c=V(s*wing,.100f,front-(small?.132f:.148f));
                    BlockLink(a,b,.032f,.034f,body);BlockLink(b,c,.021f,.029f,wood);
                    BlockLink(b,b+(c-b)*.42f,.035f,.030f,cloth);
                    Capsule(c,c+V(s*.012f,0,-.008f),.016f,.010f,trim,7);
                }
                Joint("Снаряд");
                Capsule(V(0,.108f,.128f),V(0,.108f,front+.045f),.006f,.005f,wood,7);
                Capsule(V(0,.108f,front+.029f),V(0,.108f,front+.076f),.013f,.001f,trim,6);
                for(int s=-1;s<=1;s+=2)
                    Box(s*.009f,.115f,.174f,.004f,.016f,.052f,mark,.001f,Quaternion.Euler(9,0,-s*44));
                return new RangedArtPose(V(0,.108f,front+.099f),V(-.036f,.023f,front*.58f),V(0,.138f,front-.022f));
            }

            internal void Finish()
            {
                var mesh=new Mesh{name=root.name};
                if(vertices.Count>65500)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=faces.Count;
                for(int i=0;i<faces.Count;i++)mesh.SetTriangles(faces[i],i,false);
                mesh.RecalculateNormals();mesh.RecalculateBounds();
                var obj=root.gameObject;
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterials=paint.ToArray();
                obj.AddComponent<SketchCompactPropLifetime>().Mesh=mesh;
            }
        }
    }

    internal sealed class SketchCompactPropLifetime:MonoBehaviour
    {
        internal Mesh Mesh;
        void OnDestroy(){if(Mesh!=null)Destroy(Mesh);}
    }
}
