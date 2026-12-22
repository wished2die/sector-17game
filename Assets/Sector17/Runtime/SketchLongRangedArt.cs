using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Original exterior-only game shells. Stylized blocks, fictitious parts and proportions;
    // no internal geometry or functioning representation is modeled.
    internal static class SketchLongRangedArt
    {
        internal static RangedArtPose Build(IndustrialArt art,Transform parent,RangedItem def)
            => new Shell(art,parent,def).Build();

        sealed class Shell
        {
            const int Dark=0,Iron=1,Old=2,Body=3,Fibre=4,Trim=5,Wrap=6,Void=7,Glass=8,Mark=9,Glow=10;
            readonly Material[] paint;
            readonly Transform root;
            readonly RangedFamily family;
            readonly int style;
            Shape mesh=new Shape();
            Shape shell;
            void BeginJoint(){shell=mesh;mesh=new Shape();}
            void EndJoint(string label)
            {
                var part=IndustrialArt.Group(root,label,Vector3.zero).gameObject;
                var moving=mesh.Finish(paint,out var palette);
                part.AddComponent<MeshFilter>().sharedMesh=moving;
                part.AddComponent<MeshRenderer>().sharedMaterials=palette;
                part.AddComponent<LongRangedMeshLifetime>().Mesh=moving;
                mesh=shell;shell=null;
            }
            static readonly Vector3 R=Vector3.right,U=Vector3.up,F=Vector3.forward;

            internal Shell(IndustrialArt art,Transform parent,RangedItem def)
            {
                root=parent;family=def.Family;style=def.Style;
                string[] theme;
                switch(family){
                    case RangedFamily.Shotgun: theme=new[]{"#937759","#9B644B","#7F684C","#596B68","#637276"};break;
                    case RangedFamily.Rifle: theme=new[]{"#A37B59","#905847","#817A57","#557673","#707966"};break;
                    case RangedFamily.Sniper: theme=new[]{"#93694D","#667A82"};break;
                    case RangedFamily.MachineGun: theme=new[]{"#877051","#69735E","#536D78"};break;
                    case RangedFamily.Launcher: theme=new[]{"#A37A54","#BC7750","#566D76"};break;
                    default:theme=new[]{"#AA784F"};break;
                }
                string body=theme[Mathf.Clamp(style,0,theme.Length-1)];
                Material m(string hex,float wear,float glow=0,Stock stock=Stock.Steel)=>art.Paint(hex,wear,glow,stock);
                bool isWood=(family==RangedFamily.Rifle&&style<2)||(family==RangedFamily.Shotgun&&style<3)||(family==RangedFamily.Sniper&&style==0);
                paint=new[]{m("#353D3D",.73f,.17f),m("#757C78",.61f,.22f),m("#875E48",.82f,.16f),
                    m(body,.68f,.24f,isWood?Stock.Timber:Stock.Enamel),m("#947F64",.72f,.24f,Stock.Canvas),
                    m("#BCB195",.63f,.25f),m("#494944",.73f,.16f,Stock.Rubber),m("#262D2C",.56f,.13f),
                    m("#658A87",.54f,.41f,Stock.Enamel),m("#C49B66",.58f,.26f,Stock.Enamel),m("#DEA86C",.50f,.57f,Stock.Enamel)};
            }
            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            void B(float x,float y,float z,float w,float h,float l,int mat)=>
                mesh.Box(V(x,y,z),V(w,h,l),Quaternion.identity,mat);
            void Rot(float x,float y,float z,float w,float h,float l,float pitch,float yaw,float roll,int mat)=>
                mesh.Box(V(x,y,z),V(w,h,l),Quaternion.Euler(pitch,yaw,roll),mat);
            void Pipe(float x,float y,float a,float b,float w,float h,int m)=>
                mesh.Tube(V(x,y,a),V(x,y,b),w*.5f,h*.5f,10,m);
            void Join(Vector3 a,Vector3 b,float width,int m)=>mesh.Beam(a,b,width,width,m);
            void Edge(float z,float radius,float y,int mat)=>
                Pipe(0,y,z-.025f,z+.023f,radius*2,radius*1.89f,mat);

            internal RangedArtPose Build()
            {
                RangedArtPose pose;
                switch(family){
                    case RangedFamily.Shotgun: pose=Shotgun();break;
                    case RangedFamily.Rifle:pose=Rifle();break;
                    case RangedFamily.Sniper:pose=Sniper();break;
                    case RangedFamily.MachineGun:pose=Heavy();break;
                    case RangedFamily.Launcher:pose=Projector(false);break;
                    default:pose=Projector(true);break;
                }
                var item=IndustrialArt.Group(root,"Сборной игровой корпус",Vector3.zero).gameObject;
                var m=mesh.Finish(paint,out var materials);
                item.AddComponent<MeshFilter>().sharedMesh=m;
                item.AddComponent<MeshRenderer>().sharedMaterials=materials;
                item.AddComponent<LongRangedMeshLifetime>().Mesh=m;
                return pose;
            }

            // Right hand at origin. External trim and wear are larger than they would be on
            // a real object, so the shape reads in a 112 px inventory square.
            void Handle(float w=.14f,bool wrapped=false)
            {
                Rot(0,-.013f,-.044f,w,.298f,.196f,-15,0,0,wrapped?Body:Wrap);
                Rot(0,-.152f,-.086f,w+.022f,.039f,.203f,-15,0,0,Dark);
                for(int s=-1;s<=1;s+=2)for(int j=0;j<4;j++)
                    Rot(s*(w*.5f+.005f),-.094f+j*.050f,-.056f+j*.014f,.016f,.020f,.149f,-12,0,0,wrapped&&j%3==0?Trim:Wrap);
                B(0,.141f,-.019f,w+.021f,.076f,.203f,Dark);
            }
            void Core(float width,float a,float b,float lower,float upper,int material)
            {
                mesh.Case(a,b,width,lower,upper,material);
                // Inlaid side insignia, rolled lips, a scarred backplate and peened fasteners.
                float y=(lower+upper)*.5f,span=b-a;
                mesh.Case(a-.021f,a+.024f,width*1.04f,lower+.009f,upper+.009f,Iron);
                mesh.Case(a-.026f,a-.021f,width*.88f,lower+.028f,upper-.019f,Dark);
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*(width*.5f+.026f);
                    B(x,upper-.046f,a+span*.54f,.015f,.018f,span*.86f,Trim);
                    for(int j=0;j<4;j++)
                    {
                        float z=a+span*(.12f+.229f*j);
                        mesh.Tube(V(x,y+.026f,z),V(x+s*.014f,y+.026f,z),.021f,.017f,7,Dark);
                        mesh.Tube(V(x+s*.014f,y+.026f,z),V(x+s*.017f,y+.026f,z),.009f,.009f,6,Trim);
                    }
                    for(int j=0;j<=style+1;j++)
                        Rot(s*width*.215f,y+.055f-.029f*j,a-.03f,width*.22f,.01f,.009f,0,0,s*21,j==0?Mark:Iron);
                    for(int sign=-1;sign<=1;sign+=2)
                        Join(V(x+s*.013f,y-.025f,a+.10f+sign*.057f),V(x+s*.013f,y-.025f+s*.052f,a+.10f),.012f,Mark);
                }
                B(0,upper-.024f,(a+b)*.5f,width*.89f,.049f,(b-a)*.91f,Dark);
                B(0,lower+.024f,(a+b)*.5f,width*.85f,.060f,(b-a)*.90f,Dark);
                for(int s=-1;s<=1;s+=2){
                    B(s*(width*.50f+.006f),(lower+upper)*.5f,(a+b)*.5f,.031f,(upper-lower)*.52f,(b-a)*.71f,material==Body?Iron:Body);
                    for(int i=0;i<3;i++)
                        B(s*(width*.50f+.026f),upper-.106f,a+(b-a)*(.20f+i*.21f),.019f,.029f,.039f,i==0?Trim:Dark);
                }
            }

            void Tail(float length,float w,int form,int fill=Body)
            {
                float far=-length,near=-.12f;
                if(form==0){
                    mesh.Case(far,near,w,.031f,.235f,fill);
                    Rot(0,.114f,far+.01f,w+.055f,.276f,.064f,-14,0,0,Wrap);
                    Rot(0,.231f,far*.66f,w*.92f,.093f,length*.58f,-3,0,0,fill);
                    for(int s=-1;s<=1;s+=2)
                        Rot(s*(w*.50f+.007f),.162f,far*.68f,.012f,.026f,length*.34f,5,0,0,Trim);
                } else if(form==1) {
                    Join(V(0,.267f,near),V(0,.262f,far),w*.53f,Dark);
                    Join(V(0,.067f,near-.085f),V(0,.028f,far+.080f),w*.49f,Iron);
                    Rot(0,.144f,far,w,.321f,.103f,-12,0,0,Wrap);
                    Rot(0,.288f,far+.164f,w*1.06f,.089f,length*.42f,-5,0,0,fill);
                } else {
                    B(0,.216f,(far+near)*.5f,w*.65f,.125f,length*.84f,Iron);
                    mesh.Case(far,far+.26f,w,.011f,.276f,fill);
                    Rot(0,.146f,far-.010f,w+.036f,.331f,.086f,-15,0,0,Wrap);
                    B(0,.263f,far+.147f,w*.91f,.090f,.262f,fill);
                    B(0,.061f,far+.147f,w*.89f,.062f,.233f,Dark);
                }
            }

            void WindowOptic(float y,float z,float length,float width,int shape)
            {
                if(shape==2 && family!=RangedFamily.Sniper){
                    // A see-through hood. The reticle is drawn at the camera centre.
                    for(int s=-1;s<=1;s+=2)
                    {
                        B(s*width*.448f,y,z,width*.132f,width*.85f,length*.68f,Dark);
                        B(s*width*.448f,y,z-length*.345f,width*.133f,width*.72f,.009f,Iron);
                        B(s*width*.45f,y-width*.21f,z-length*.368f,.012f,.026f,.009f,Glow);
                        Rot(s*width*.353f,y+width*.405f,z,width*.352f,.021f,length*.696f,0,0,-s*31,Iron);
                    }
                    B(0,y+width*.49f,z,width*.56f,.023f,length*.70f,Dark);
                    B(0,y-width*.476f,z,width*1.17f,.042f,length*.98f,Iron);
                    B(0,y-width*.451f,z-length*.487f,width*.47f,.018f,.018f,Mark);
                }else {
                    Pipe(0,y,z-length*.50f,z+length*.50f,width,width*.92f,Dark);
                    Pipe(0,y,z-length*.51f,z-length*.37f,width*1.19f,width*1.17f,Iron);
                    Pipe(0,y,z+length*.36f,z+length*.52f,width*(shape==1?1.39f:1.13f),width*1.16f,Iron);
                    float near=z-length*.527f;
                    Pipe(0,y,near,near+.021f,width*1.15f,width*1.14f,Wrap);
                    Pipe(0,y,near-.006f,near,width*.96f,width*.97f,Mark);
                    Pipe(0,y,near-.009f,near-.006f,width*.90f,width*.90f,Void);
                    Pipe(0,y,near-.011f,near-.009f,width*.69f,width*.68f,Glass);
                    for(int i=0;i<16;i++)
                    {
                        float a=i*22.5f,x=Mathf.Cos(a*Mathf.Deg2Rad),dy=Mathf.Sin(a*Mathf.Deg2Rad);
                        Rot(x*width*.55f,y+dy*width*.55f,near+.022f,.016f,.018f,.043f,0,0,a,i%4==0?Trim:Dark);
                    }
                    mesh.Tube(V(0,y+width*.4f,z),V(0,y+width*.67f,z),width*.235f,width*.235f,10,Dark);
                    mesh.Tube(V(0,y+width*.65f,z),V(0,y+width*.69f,z),width*.252f,width*.252f,10,Mark);
                    Pipe(0,y,z+length*.507f,z+length*.520f,width*.69f,width*.64f,Glass);
                    B(width*.48f,y,z+.03f,.056f,width*.53f,.101f,Old);
                }
                B(0,y-width*.65f,z-length*.26f,width*.67f,.103f,.116f,Dark);
                B(0,y-width*.65f,z+length*.26f,width*.67f,.103f,.116f,Dark);
            }

            float IronNotches(float strapY,float front,float rear=.12f)
            {
                B(-.048f,strapY+.033f,rear,.044f,.122f,.102f,Dark);
                B(.048f,strapY+.033f,rear,.044f,.122f,.102f,Dark);
                for(int i=-1;i<=1;i+=2)B(.048f*i,strapY+.071f,rear-.053f,.013f,.024f,.008f,Glow);
                B(0,strapY+.050f,front,.027f,.137f,.073f,Iron);
                B(0,strapY+.116f,front,.028f,.018f,.021f,Trim);
                return strapY+.085f;
            }
            void Wear(float width,float y,float z,float spread,int flags)
            {
                for(int s=-1;s<=1;s+=2){
                    for(int j=0;j<3;j++)
                        Rot(s*(width*.5f+.029f),y+.040f*(j%2),z+(j-1)*spread,.008f,.009f,.113f-j*.022f,12+j*4,0,0,j==0?Trim:Old);
                    if(flags>0){
                        B(s*(width*.5f+.032f),y-.040f,z+spread*.71f,.014f,.051f,.158f,Mark);
                        for(int j=0;j<flags;j++)B(s*(width*.5f+.040f),y-.040f,z+spread*.71f-.067f+j*.029f,.011f,.043f,.011f,Dark);
                    }
                }
            }
            void UnderCase(float z,float x,float size,int kind)
            {
                BeginJoint();
                if(kind==2){
                    mesh.Tube(V(x-.103f,-.012f,z),V(x+.115f,-.012f,z),size*.69f,size*.63f,12,Dark);
                    mesh.Tube(V(x+.115f,-.012f,z),V(x+.131f,-.012f,z),size*.59f,size*.52f,10,Iron);
                    B(x,.071f,z,.211f,.114f,size*.94f,Dark);
                } else if(kind==1){
                    Rot(x,-.136f,z-.025f,size*.51f,size*.94f,size*.77f,-17,0,0,Dark);
                    Rot(x,-.329f,z+.054f,size*.56f,.205f,size*.79f,-38,0,0,Dark);
                    Rot(x,-.420f,z+.140f,size*.59f,.059f,size*.89f,-36,0,0,Iron);
                    B(x+size*.28f,-.22f,z+.019f,.026f,.199f,.110f,Old);
                } else {
                    Rot(x,-.061f,z,size*.59f,size*.76f,size*.79f,-6,0,0,Body);
                    Rot(x,-size*.42f-.054f,z+.022f,size*.64f,.043f,size*.88f,-6,0,0,Dark);
                    for(int s=-1;s<=1;s+=2)B(x+s*size*.307f,-.082f,z,.017f,.175f,.179f,Dark);
                }
                EndJoint("Подача");
            }

            RangedArtPose Shotgun()
            {
                int k=Mathf.Clamp(style,0,4);float front=new[]{1.14f,1.29f,1.64f,1.53f,1.42f}[k];
                float w=new[]{.254f,.327f,.306f,.312f,.392f}[k], y=k==4?.37f:.355f;
                Tail(new[]{.43f,.68f,.73f,.60f,.64f}[k],w*.68f,k<3?0:k==3?1:2);
                Handle(k==4?.168f:.142f,k<2);
                Core(w,-.214f,.508f,.14f,.416f,k==0?Old:k==3?Dark:Body);
                float supportZ=k<2?.58f:k==2?.82f:.71f;
                if(k==0){
                    Pipe(0,y,.27f,front,.208f,.194f,Iron);
                    Edge(front-.021f,.111f,y,Old);
                    mesh.Case(.40f,.87f,.254f,.145f,.309f,Body);
                    for(int j=0;j<5;j++)Rot(0,.226f,.48f+j*.050f,.266f,.180f,.042f,-9,0,0,j%3==0?Trim:Fibre);
                    B(.145f,.256f,.36f,.044f,.092f,.195f,Old);
                }else if(k==1){
                    for(int s=-1;s<=1;s+=2){
                        Pipe(s*.087f,y,.373f,front,.143f,.157f,Dark);
                        Pipe(s*.087f,y,front-.060f,front+.011f,.155f,.165f,Iron);
                        Pipe(s*.087f,y,front+.011f,front+.026f,.099f,.102f,Void);
                    }
                    mesh.Case(.36f,.87f,.307f,.104f,.249f,Body);
                    Pipe(0,.24f,.27f,.47f,.270f,.258f,Old);
                }else if(k==2){
                    Pipe(0,y,.424f,front,.159f,.159f,Dark);
                    Pipe(0,.220f,.53f,front-.202f,.139f,.139f,Iron);
                    BeginJoint();
                    mesh.Case(.57f,1.013f,.311f,.086f,.282f,Body);
                    for(int j=0;j<8;j++)B(0,.180f,.59f+j*.052f,.321f,.214f,.023f,j==0||j==7?Dark:Body);
                    EndJoint("Цевьё");
                    B(0,.422f,.242f,.176f,.027f,.451f,Iron);
                }else {
                    mesh.Case(.433f,.991f,w*.95f,.142f,.399f,k==4?Body:Dark);
                    Pipe(0,y,.421f,front,.174f,.181f,Iron);
                    Edge(front-.084f,k==3?.102f:.129f,y,Dark);
                    Edge(front-.015f,k==3?.103f:.132f,y,Iron);
                    for(int s=-1;s<=1;s+=2)
                        for(int j=0;j<4;j++)B(s*(w*.469f+.026f),.292f,.561f+j*.086f,.034f,.036f,.055f,Dark);
                    UnderCase(k==3?.37f:.35f,k==3?0:.012f,k==3?.38f:.396f,k==4?2:0);
                    if(k==3)WindowOptic(.50f,.238f,.21f,.113f,2);
                    if(k==4){
                        B(.120f,.453f,.291f,.16f,.068f,.239f,Mark);
                        Rot(-.174f,.29f,.753f,.112f,.118f,.255f,0,8,7,Fibre);
                    }
                }
                if(k!=1)Pipe(0,y,front-.007f,front+.019f,k==0?.127f:.112f,.128f,Void);
                float sight=k==3?.51f:IronNotches(.419f,front-.14f);
                Wear(w,.291f,.186f,.145f,k>=3?3:0);
                return new RangedArtPose(V(0,y,front+.03f),V(-w*.24f,k==2?.108f:.143f,supportZ),V(0,sight,.181f));
            }

            RangedArtPose Rifle()
            {
                int k=Mathf.Clamp(style,0,4);
                float front=new[]{1.48f,1.54f,1.72f,1.48f,1.56f}[k],w=k==2?.270f:k==4?.331f:.293f,y=.37f;
                Tail(new[]{.61f,.72f,.78f,.60f,.67f}[k],w*.68f,k<3?0:k==3?1:2);
                Handle(.147f,k<3);
                Core(w,-.25f,.522f,.121f,.428f,k==1?Old:k==3?Iron:Body);
                mesh.Case(.417f,k==2?1.14f:1.019f,w*.88f,.183f,.417f,k<3?Body:Dark);
                Pipe(0,y,.46f,front,k==2?.101f:.128f,k==2?.105f:.136f,Iron);
                Edge(front-.044f,k==2?.063f:.088f,y,Dark);
                Pipe(0,y,front-.001f,front+.017f,.078f,.080f,Void);
                float sight=.51f;
                if(k==0){
                    UnderCase(.31f,0,.291f,0);
                    for(int s=-1;s<=1;s+=2)B(s*.117f,.324f,.77f,.025f,.091f,.345f,Fibre);
                    sight=IronNotches(.421f,front-.17f);
                }else if(k==1){
                    UnderCase(.349f,0,.346f,1);
                    Pipe(0,.248f,.514f,.981f,.135f,.137f,Old);
                    for(int j=0;j<6;j++)B(0,.428f,.50f+j*.071f,.228f,.038f,.032f,Old);
                    sight=IronNotches(.427f,front-.136f);
                }else if(k==2){
                    UnderCase(.29f,0,.281f,0);
                    WindowOptic(.565f,.239f,.59f,.153f,1);
                    sight=.567f;
                    B(0,.435f,-.32f,.163f,.064f,.222f,Fibre);
                }else if(k==3){
                    UnderCase(.352f,0,.339f,1);
                    for(int j=0;j<5;j++)Rot(0,.282f,.567f+j*.067f,.274f,.180f,.036f,7,0,0,j%3==0?Fibre:Dark);
                    sight=IronNotches(.418f,front-.153f);
                    for(int s=-1;s<=1;s+=2)B(s*.162f,.344f,.305f,.028f,.083f,.239f,Body);
                }else{
                    UnderCase(.351f,0,.368f,0);
                    WindowOptic(.557f,.246f,.268f,.171f,2);
                    for(int j=0;j<7;j++)B(0,.442f,.504f+j*.081f,.228f,.037f,.041f,Iron);
                    for(int s=-1;s<=1;s+=2)B(s*.162f,.312f,.744f,.041f,.111f,.419f,Body);
                    sight=.559f;
                }
                Wear(w,.274f,.173f,.141f,k+1);
                return new RangedArtPose(V(0,y,front+.019f),V(-w*.23f,.193f,k==2?.91f:.76f),V(0,sight,.183f));
            }

            RangedArtPose Sniper()
            {
                bool reinforced=style>0;float front=reinforced?2.08f:1.97f,w=reinforced?.321f:.258f,y=.369f;
                Tail(reinforced?.835f:.767f,w*.71f,reinforced?1:0);
                Handle(reinforced?.163f:.144f,!reinforced);
                Core(w,-.306f,.648f,.116f,.428f,reinforced?Dark:Body);
                mesh.Case(.516f,1.21f,w*.89f,.142f,.381f,Body);
                Pipe(0,y,.594f,front,reinforced?.148f:.103f,reinforced?.149f:.108f,Iron);
                Pipe(0,y,front-.15f,front+.016f,reinforced?.226f:.117f,reinforced?.20f:.124f,Dark);
                Pipe(0,y,front+.013f,front+.03f,reinforced?.114f:.075f,reinforced?.116f:.073f,Void);
                WindowOptic(reinforced?.654f:.596f,.223f,reinforced?.824f:.626f,reinforced?.255f:.181f,reinforced?2:1);
                UnderCase(.399f,0,reinforced?.343f:.27f,0);
                if(reinforced){
                    for(int j=0;j<6;j++)B(0,.423f,.611f+j*.079f,.281f,.044f,.039f,Iron);
                    for(int s=-1;s<=1;s+=2){
                        Join(V(s*.089f,.173f,.926f),V(s*.187f,-.033f,1.179f),.071f,Dark);
                        B(s*.189f,-.048f,1.24f,.133f,.064f,.183f,Wrap);
                    }
                } else {
                    for(int i=0;i<4;i++)Rot(0,.253f,1.062f+i*.029f,.241f,.219f,.021f,3,0,0,i%3==0?Trim:Fibre);
                    B(0,.272f,-.486f,.205f,.105f,.409f,Fibre);
                }
                Wear(w,.266f,.168f,.163f,reinforced?5:1);
                return new RangedArtPose(V(0,y,front+.034f),V(-w*.24f,.153f,.898f),V(0,reinforced?.652f:.595f,.176f));
            }

            RangedArtPose Heavy()
            {
                int k=Mathf.Clamp(style,0,2);float w=k==0?.389f:k==1?.418f:.527f,front=k==0?1.53f:k==1?1.81f:1.66f,y=.353f;
                Tail(k==2?.56f:.67f,w*.66f,k==0?0:1);
                Handle(.174f,k==0);
                Core(w,-.314f,.635f,.109f,.448f,k==0?Old:Dark);
                mesh.Case(.56f,1.15f,w*.95f,.128f,.446f,Body);
                if(k<2){
                    Pipe(0,y,.67f,front,.211f,.185f,Dark);
                    Edge(front-.096f,.121f,y,Iron);
                    Pipe(0,y,front-.020f,front+.024f,.164f,.142f,Void);
                    BeginJoint();
                    float sx=k==0?-.14f:-.178f;
                    B(sx,-.071f,.341f,w*.89f,.374f,.589f,Body);
                    B(sx,.093f,.341f,w*.93f,.067f,.613f,Iron);
                    B(sx,-.267f,.341f,w*.93f,.053f,.613f,Dark);
                    // Exterior brass-colored painted blocks indicate a salvaged pack, not working feed internals.
                    for(int j=0;j<6;j++)
                        Rot(sx-.130f+j*.045f,.141f+.015f*j,.35f,.036f,.044f,.098f,0,0,-13+j*3,j%2==0?Mark:Trim);
                    EndJoint("Подача");
                    if(k==1){
                        WindowOptic(.569f,.166f,.334f,.161f,2);
                        Join(V(-.103f,.154f,.973f),V(-.28f,-.106f,1.18f),.074f,Dark);
                        Join(V(.103f,.154f,.973f),V(.28f,-.106f,1.18f),.074f,Dark);
                    } else IronNotches(.447f,1.25f);
                } else {
                    Pipe(0,y,.55f,1.11f,.493f,.398f,Dark);
                    BeginJoint();
                    for(int j=0;j<5;j++){
                        float a=j*Mathf.PI*2/5;
                        Pipe(Mathf.Cos(a)*.143f,y+Mathf.Sin(a)*.143f,.91f,front,.125f,.125f,j%2==0?Iron:Dark);
                    }
                    Pipe(0,y,front-.170f,front-.075f,.446f,.445f,Mark);
                    Pipe(0,y,front-.061f,front+.025f,.477f,.460f,Dark);
                    Pipe(0,y,front+.018f,front+.046f,.332f,.333f,Void);
                    EndJoint("Ротор");
                    UnderCase(.334f,.025f,.479f,2);
                    B(.211f,.333f,.137f,.111f,.182f,.367f,Body);
                    B(.268f,.368f,.194f,.043f,.077f,.160f,Glass);
                    B(0,.507f,.174f,.234f,.054f,.123f,Trim);
                }
                for(int s=-1;s<=1;s+=2)for(int j=0;j<5;j++)
                    B(s*(w*.48f+.021f),.277f,.627f+j*.086f,.035f,.055f,.067f,j%3==0?Mark:Dark);
                Wear(w,.328f,.145f,.194f,k+2);
                return new RangedArtPose(V(0,y,front+.049f),V(-w*.29f,.123f,.796f),V(0,k==1?.57f:.545f,.183f));
            }

            RangedArtPose Projector(bool flare)
            {
                int k=Mathf.Clamp(style,0,2);
                float w=flare?.37f:k==0?.37f:k==1?.488f:.484f,y=flare?.34f:k==0?.343f:.407f;
                float front=flare?1.14f:k==0?1.13f:k==1?1.64f:1.54f;
                Handle(.164f,true);
                Core(w,-.24f,.581f,.12f,.473f,k==1&&!flare?Old:Body);
                if(flare){
                    mesh.Case(.48f,.843f,.372f,.124f,.401f,Dark);
                    Pipe(0,y,.727f,front-.094f,.248f,.228f,Old);
                    Pipe(0,y,front-.192f,front+.016f,.315f,.293f,Dark);
                    Pipe(0,y,front+.008f,front+.037f,.198f,.171f,Glow);
                    BeginJoint();
                    mesh.Tube(V(0,-.112f,-.60f),V(0,-.112f,.237f),.172f,.159f,12,Body);
                    Edge(.231f,.177f,-.112f,Iron);
                    Edge(-.515f,.189f,-.112f,Dark);
                    EndJoint("Подача");
                    for(int s=-1;s<=1;s+=2){
                        Join(V(s*.089f,-.094f,.288f),V(s*.194f,-.018f,.487f),.078f,Dark);
                        Join(V(s*.194f,-.018f,.487f),V(s*.163f,.247f,.669f),.059f,Dark);
                        B(s*.199f,.264f,.344f,.043f,.177f,.278f,Mark);
                        B(s*.222f,.283f,.370f,.019f,.129f,.053f,Glow);
                    }
                    B(0,.497f,.211f,.133f,.073f,.182f,Mark);
                    Wear(w,.38f,.152f,.171f,4);
                    return new RangedArtPose(V(0,y,front+.037f),V(-.174f,.145f,.654f),V(0,.532f,.203f));
                }
                if(k==0){
                    Tail(.47f,.215f,0);
                    mesh.Case(.491f,.87f,.361f,.115f,.391f,Body);
                    Pipe(0,y,.36f,front,.279f,.239f,Iron);
                    Edge(front-.070f,.161f,y,Old);
                    Pipe(0,y,front,front+.035f,.188f,.157f,Void);
                    IronNotches(.456f,front-.12f);
                } else if(k==1){
                    Pipe(0,y,-.572f,front-.05f,.435f,.423f,Body);
                    for(int j=0;j<3;j++)Edge(new[]{-.481f,.476f,1.108f}[j],.237f,y,j==2?Trim:Dark);
                    Pipe(0,y,front-.160f,front+.020f,.529f,.510f,Dark);
                    Pipe(0,y,front+.012f,front+.037f,.311f,.291f,Void);
                    B(0,.133f,-.272f,.403f,.097f,.607f,Fibre);
                    B(-.253f,.422f,.463f,.111f,.119f,.601f,Mark);
                    B(0,.651f,.20f,.217f,.074f,.252f,Iron);
                } else {
                    Tail(.528f,.247f,2);
                    mesh.Case(.461f,front-.08f,.541f,.128f,.592f,Body);
                    Pipe(0,y,front-.227f,front+.009f,.462f,.410f,Iron);
                    Pipe(0,y,front+.005f,front+.027f,.315f,.267f,Void);
                    for(int j=0;j<4;j++)B(0,.604f,.762f+j*.143f,.456f,.064f,.072f,j==1?Mark:Dark);
                    B(-.282f,.446f,.351f,.138f,.216f,.380f,Dark);
                    B(-.358f,.457f,.355f,.023f,.145f,.226f,Glass);
                    B(-.370f,.457f,.361f,.018f,.049f,.131f,Glow);
                    B(0,.542f,.266f,.238f,.103f,.199f,Trim);
                }
                Wear(w,.275f,.171f,.149f,k+2);
                return new RangedArtPose(V(0,y,front+.044f),V(-w*.24f,.146f,k==0?.63f:.803f),V(0,k==1?.68f:k==2?.633f:.521f,.217f));
            }
        }

        // Flat facets with bevel-like side facets, only one renderer with material batches.
        sealed class Shape
        {
            readonly List<Vector3> v=new List<Vector3>(1152),n=new List<Vector3>(1152);
            readonly List<int>[] slots=new List<int>[11];
            static readonly Vector3 R=Vector3.right,U=Vector3.up,F=Vector3.forward;
            internal Shape(){for(int i=0;i<slots.Length;i++)slots[i]=new List<int>();}
            internal void Beam(Vector3 a,Vector3 b,float width,float depth,int m)
            {
                var d=b-a;
                Box((a+b)*.5f,new Vector3(width,d.magnitude,depth),Quaternion.FromToRotation(U,d),m);
            }
            internal void Box(Vector3 c,Vector3 s,Quaternion q,int m)
            {
                var x=q*(R*s.x*.5f);var y=q*(U*s.y*.5f);var z=q*(F*s.z*.5f);
                Q(c+x-y-z,c+x+y-z,c+x+y+z,c+x-y+z,q*R,m);
                Q(c-x-y+z,c-x+y+z,c-x+y-z,c-x-y-z,-(q*R),m);
                Q(c-x+y-z,c-x+y+z,c+x+y+z,c+x+y-z,q*U,m);
                Q(c-x-y+z,c-x-y-z,c+x-y-z,c+x-y+z,-(q*U),m);
                Q(c+x-y+z,c+x+y+z,c-x+y+z,c-x-y+z,q*F,m);
                Q(c-x-y-z,c-x+y-z,c+x+y-z,c+x-y-z,-(q*F),m);
            }
            internal void Case(float z0,float z1,float width,float lo,float hi,int m)
            {
                float a=width*.5f,b=Mathf.Min(a*.25f,(hi-lo)*.22f);
                var edge=new[]{new Vector3(-a+b,lo,0),new Vector3(a-b,lo,0),new Vector3(a,lo+b,0),new Vector3(a,hi-b,0),
                    new Vector3(a-b,hi,0),new Vector3(-a+b,hi,0),new Vector3(-a,hi-b,0),new Vector3(-a,lo+b,0)};
                var center=U*(hi+lo)*.5f;
                for(int i=0;i<8;i++){
                    var x=edge[i];var y=edge[(i+1)%8];
                    Q(x+z0*F,y+z0*F,y+z1*F,x+z1*F,Vector3.Cross(y-x,F).normalized,m);
                    Tri(center+z0*F,y+z0*F,x+z0*F,-F,m);
                    Tri(center+z1*F,x+z1*F,y+z1*F,F,m);
                }
            }
            internal void Tube(Vector3 a,Vector3 b,float w,float h,int sides,int m)
            {
                var d=(b-a).normalized;
                var x=Vector3.Cross(U,d).normalized;
                if(x.sqrMagnitude<.01f)x=R;
                var y=Vector3.Cross(d,x).normalized;
                for(int i=0;i<sides;i++){
                    float a0=i*2*Mathf.PI/sides,a1=(i+1)*2*Mathf.PI/sides;
                    var p=x*(w*Mathf.Cos(a0))+y*(h*Mathf.Sin(a0));
                    var q=x*(w*Mathf.Cos(a1))+y*(h*Mathf.Sin(a1));
                    Q(a+p,a+q,b+q,b+p,(p+q).normalized,m);
                    Tri(a,a+q,a+p,-d,m);Tri(b,b+p,b+q,d,m);
                }
            }
            void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,int m)
            {
                int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
                n.Add(normal);n.Add(normal);n.Add(normal);n.Add(normal);
                var ix=slots[m];ix.Add(i);ix.Add(i+1);ix.Add(i+2);ix.Add(i);ix.Add(i+2);ix.Add(i+3);
            }
            void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 normal,int m)
            {
                int i=v.Count;v.Add(a);v.Add(b);v.Add(c);n.Add(normal);n.Add(normal);n.Add(normal);
                var ix=slots[m];ix.Add(i);ix.Add(i+1);ix.Add(i+2);
            }
            internal Mesh Finish(Material[] active,out Material[] paint)
            {
                var mesh=new Mesh{name="Потёртый игровой силуэт"};
                if(v.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(v);mesh.SetNormals(n);
                var chosen=new List<int>();for(int i=0;i<slots.Length;i++)if(slots[i].Count>0)chosen.Add(i);
                mesh.subMeshCount=chosen.Count;paint=new Material[chosen.Count];
                for(int i=0;i<chosen.Count;i++){mesh.SetTriangles(slots[chosen[i]],i,false);paint[i]=active[chosen[i]];}
                mesh.RecalculateBounds();mesh.UploadMeshData(true);return mesh;
            }
        }
    }

    internal sealed class LongRangedMeshLifetime : MonoBehaviour
    {
        internal Mesh Mesh;
        void OnDestroy(){if(Mesh!=null)Destroy(Mesh);}
    }
}
