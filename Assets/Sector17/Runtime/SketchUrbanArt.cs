using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Rng = System.Random;

namespace Sector17
{
    internal enum UrbanBuildingKind { Apartment, PanelTower, RowHouse, Workshop, Office, School, Service, Rubble, Clinic, Retail, Garage }

    // One world-seeded civic shell per lot. Facade -Z, footings at the lot origin.
    internal static partial class SketchUrbanArt
    {
        internal static Vector3 Build(IndustrialArt art,Transform parent,UrbanBuildingKind kind,Vector2 size,int floors,int ruinSeed,bool district=false)
            => new Shell(art,parent,kind,size,floors,ruinSeed,district).Build();

        sealed partial class Shell
        {
            const int Wall=0, Frame=1, Brick=2, Steel=3, Black=4, Accent=5, Moss=6;
            const float floor=.115f;
            static readonly Vector3 R=Vector3.right,U=Vector3.up,F=Vector3.forward;
            readonly IndustrialArt frontageArt;
            readonly Transform root,solids;
            readonly UrbanBuildingKind kind;
            readonly Rng rng;
            readonly Material[] materials;
            readonly Batch batch=new Batch();
            readonly float w,d,h,sideDamage,frontDamage,doorW,doorX,bay,zFront,wear;
            readonly int levels,bays,doorBay;
            readonly bool loft,industrial,office,housing,leftLoss;
            readonly bool district,preserved;
            public Shell(IndustrialArt art,Transform parent,UrbanBuildingKind kind,Vector2 size,int floors,int seed,bool district)
            {
                frontageArt=art;root=parent;this.kind=kind;rng=new Rng(seed);
                this.district=district;preserved=district && seed%7!=0;
                w=Mathf.Max(4,size.x);d=Mathf.Max(4,size.y);
                industrial=kind==UrbanBuildingKind.Workshop||kind==UrbanBuildingKind.Service;
                office=kind==UrbanBuildingKind.Office;
                housing=kind==UrbanBuildingKind.Apartment||kind==UrbanBuildingKind.PanelTower||kind==UrbanBuildingKind.RowHouse;
                loft=kind==UrbanBuildingKind.RowHouse||industrial;
                levels=kind==UrbanBuildingKind.Rubble?1:Mathf.Clamp(floors,1,12);
                h=industrial?Range(3.55f,4.35f):kind==UrbanBuildingKind.School?3.38f:office?3.11f:Range(2.83f,3.04f);
                bays=Mathf.Clamp(Mathf.RoundToInt(w/(industrial?4.7f:3.18f)),w>=7?3:1,10);
                bay=w/bays;zFront=-d*.5f;
                doorBay=bays/2+(bays>=5&&rng.Next(3)==0?(rng.Next(2)==0?-1:1):0);
                doorW=Mathf.Min(bay-.53f,industrial?3.4f:kind==UrbanBuildingKind.School?2.45f:Mathf.Max(1.72f,bay*.63f));
                doorX=BayX(doorBay);
                leftLoss=Chance(.5f);
                frontDamage=leftLoss?Range(.09f,.32f):Range(.68f,.91f);
                sideDamage=Range(.25f,.76f);wear=preserved?Range(.07f,.26f):Range(.30f,.93f);
                string[] baseTones=industrial?new[]{"#827D71","#797A6D","#8C8475"}:
                    kind==UrbanBuildingKind.School?new[]{"#9B8C73","#8B8775"}:
                    kind==UrbanBuildingKind.RowHouse?new[]{"#926F58","#887562","#968674"}:
                    new[]{"#A19B88","#8F8E83","#9D9788","#A09989","#92897C"};
                string[] accents=industrial?new[]{"#6F735A","#696D63","#6C5B4C"}:
                    new[]{"#677A75","#78806F","#847760","#7D6E62","#79857F"};
                Material stone(string hex,float erosion)=>art.Paint(hex,erosion,0,Stock.Masonry);
                materials=new[]{stone(baseTones[rng.Next(baseTones.Length)],.77f),stone("#76766D",.75f),
                    stone("#886753",.78f),art.Paint("#535450",.77f),art.Paint("#353834",.65f),
                    stone(accents[rng.Next(accents.Length)],.77f),stone("#62674B",.79f)};
                if(kind==UrbanBuildingKind.RowHouse || industrial || kind==UrbanBuildingKind.School || seed%5==1)
                    materials[Wall]=art.Paint(materials[Wall].name,.77f,0,Stock.Plaster);
                if(district)materials[Black]=art.Paint("#26363D",.35f,0,Stock.Window);
                materials[Wall]=art.ArchitecturePaint(industrial?"CorrugatedRust":kind==UrbanBuildingKind.RowHouse?"OldBrick":"CrackedConcrete",materials[Wall]);
                materials[Frame]=art.ArchitecturePaint("CrackedConcrete",materials[Frame]);
                materials[Brick]=art.ArchitecturePaint("OldBrick",materials[Brick]);
                materials[Steel]=art.ArchitecturePaint("RustSteel",materials[Steel]);
                materials[Accent]=art.ArchitecturePaint(industrial?"CorrugatedRust":"CrackedConcrete",materials[Accent]);
                materials[Moss]=art.ArchitecturePaint("DampConcreteMoss",materials[Moss]);
                solids=IndustrialArt.Group(root,"Остов · коллизии",Vector3.zero);solids.gameObject.layer=8;
            }

            float BayX(int i)=>-.5f*w+(i+.5f)*bay;
            bool Chance(float p)=>rng.NextDouble()<p;
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            void Collider(Vector3 c,Vector3 s){
                var b=solids.gameObject.AddComponent<BoxCollider>();b.center=c;b.size=s;
            }
            void Box(float x,float y,float z,float a,float b,float c,int mat,bool solid=false){
                if(a<.018f||b<.018f||c<.018f)return;
                Vector3 p=V(x,y,z),s=V(a,b,c);batch.Box(p,s,Quaternion.identity,mat);
                if(solid)Collider(p,s);
            }
            void Rod(Vector3 a,Vector3 b,float width,float depth,int material){
                Vector3 v=b-a;
                if(v.sqrMagnitude>.0003f)
                    batch.Box((a+b)*.5f,V(width,v.magnitude,depth),Quaternion.FromToRotation(U,v),material);
            }
            void Segment(float left,float right,float lo,float hi,float depth,float thick,int m,bool solid)
                => Box((left+right)*.5f,(lo+hi)*.5f,depth,right-left,hi-lo,thick,m,solid);

            public Vector3 Build()
            {
                Box(0,-.17f,0,w,.57f,d,Frame,true);
                Vector3 entry=V(doorX,floor,zFront-.75f),loot=V(doorX,floor,-d*.13f);
                if(kind==UrbanBuildingKind.Rubble) Demolished();
                else {
                    for(int f=0;f<levels;f++){
                        for(int i=0;i<bays;i++){Facade(f,i,false);Facade(f,i,true);}
                        Ends(f);
                    }
                    Decks();Roof();Interior();Finishes();
                    if(district){StreetFacade();ServiceFrontage(frontageArt);}
                }
                Scatter(loot);
                if(kind!=UrbanBuildingKind.Rubble)BuildingInteriorAudio.Box(root,new Bounds(new Vector3(0,levels*h*.5f,0),new Vector3(Mathf.Max(.2f,w-.4f),levels*h,Mathf.Max(.2f,d-.4f))),false,industrial);
                solids.gameObject.AddComponent<SurfaceMaterialTag>().Material=RustSurface.Stone;
                var node=IndustrialArt.Group(root,"Корпус · сборная геометрия",Vector3.zero).gameObject;
                var mesh=batch.Bake(out var slots);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var active=new Material[slots.Count];
                for(int i=0;i<slots.Count;i++)active[i]=materials[slots[i]];
                node.AddComponent<MeshRenderer>().sharedMaterials=active;
                node.AddComponent<SketchUrbanMeshLifetime>().Mesh=mesh;
                IndustrialArt.Group(root,"Открытый вход",entry);
                return IndustrialArt.Group(root,"Доступный пол",loot).position;
            }

            bool LostBay(int level,int i)
            {
                // Step the upper silhouette into a genuinely missing wing, not a row of dark windows.
                if(loft||levels<3||bays<3||wear<(levels>=5?.41f:.61f))return false;
                int fromEdge=leftLoss?i:bays-1-i;
                int first=levels-1-(levels>=5&&wear>.58f?1:0);
                return level>=first && fromEdge<Mathf.Min(bays-2,1+(levels>=6?(level-first):0));
            }

            int Damage(int f,int i,bool rear)
            {
                float u=(i+.5f)/bays,height=(f+.5f)/levels;
                float core=rear?(.10f+sideDamage*.82f):frontDamage;
                float cone=Mathf.Max(0,1-Mathf.Abs(u-core)*2.65f);
                float force=cone*(.26f+height*.81f)+wear*.17f+Range(-.16f,.19f)+(office?.07f:0);
                if(preserved)return force>.95f||Chance(.045f)?1:0;
                if(force>.77f && (f>0 || Chance(.28f)))return 2;
                return force>.48f||Chance(.14f)?1:0;
            }

            void Facade(int f,int i,bool rear)
            {
                float x=BayX(i),z=(rear?1:-1)*d*.5f,o=rear?1:-1,y=f*h+floor,a=x-bay*.5f,b=x+bay*.5f;
                float t=kind==UrbanBuildingKind.RowHouse?.33f:.27f;
                float pier=industrial?.33f:kind==UrbanBuildingKind.PanelTower?.36f:.25f;
                if(LostBay(f,i)){
                    if(!LostBay(f-1,i)){
                        Chip(a+.04f,a+bay*Range(.40f,.69f),y+.015f,y+Range(.39f,1.18f),z,t,Brick,!leftLoss);
                        Rod(V(a+.38f,y,z),V(a+.29f,y+Range(.48f,1.24f),z+o*.19f),.024f,.024f,Steel);
                        Rod(V(b-.71f,y,z),V(b-.55f,y+Range(.29f,.92f),z+o*.36f),.024f,.024f,Steel);
                    }
                    return;
                }
                bool door=f==0&&!rear&&i==doorBay;
                int damage=door?0:Damage(f,i,rear);
                Box(a+pier*.5f,y+h*.5f,z,pier,h,t,Frame,f==0);
                if(i==bays-1)Box(b-pier*.5f,y+h*.5f,z,pier,h,t,Frame,f==0);
                float xa=a+pier,xb=b-.026f,span=xb-xa,c=(xa+xb)*.5f;
                if(door){
                    float lo=x-doorW*.5f,hi=x+doorW*.5f;
                    float head=y+(industrial?Mathf.Min(h-.48f,3.04f):Mathf.Min(h-.39f,2.38f));
                    Segment(xa,lo,y,head,z,t,Wall,true);Segment(hi,xb,y,head,z,t,Wall,true);
                    Segment(xa,xb,head,y+h,z,t,Wall,true);
                    Box(x,head+.095f,z+o*.047f,doorW+.23f,.18f,.31f,Frame);
                    if(!district && (kind==UrbanBuildingKind.School||office))
                        Box(x,head+.065f,z-.46f,doorW+.79f,.17f,.96f,Frame);
                    if(industrial){
                        Box(x,head+.19f,z+o*.155f,doorW+.25f,.33f,.068f,Accent);
                        for(int j=0;j<3;j++) Box(x,head+.08f+j*.093f,z+o*.193f,doorW+.25f,.022f,.028f,Steel);
                    }
                    return;
                }
                float sill=industrial?h*.43f:office?h*.29f:kind==UrbanBuildingKind.School?h*.27f:h*.33f;
                float lintel=industrial?h*.87f:office?h*.83f:h*.78f;
                bool balcony=!rear&&housing&&kind!=UrbanBuildingKind.RowHouse&&f>0&&i%2==0&&!Chance(.21f);
                if(balcony)sill=.12f;
                if(damage==2){
                    if(f==0)Segment(xa,xb,y,y+.53f,z,t,Brick,true);
                    Chip(xa,xa+span*Range(.30f,.75f),y+.02f,y+Mathf.Min(h*.49f,sill+.4f),z,t,Brick,Chance(.5f));
                    if(Chance(.68f)){
                        Box(c,y+h-.155f,z,span,.31f,t,Frame);
                        Rod(V(xb-.18f,y+h-.1f,z-o*.06f),V(xb-.41f,y+h-Range(.58f,1.3f),z+o*.22f),.027f,.027f,Steel);
                    }
                    if(balcony&&Chance(.51f))Balcony(x,y,z,true);
                    return;
                }
                if(damage==0 && (rear&&Chance(.24f)||(i==0||i==bays-1)&&housing&&Chance(.15f))){
                    Segment(xa,xb,y,y+h,z,t,Wall,f==0);return;
                }
                float jamb=span*(industrial?.125f:office?.10f:.17f),gl=xa+jamb,gr=xb-jamb,gy0=y+sill,gy1=y+lintel;
                Segment(xa,xb,y,gy0,z,t,housing&&f==0?Accent:Wall,f==0);
                Segment(xa,gl,gy0,gy1,z,t,Wall,f==0);
                if(damage==0)Segment(gr,xb,gy0,gy1,z,t,Wall,f==0);
                else {
                    if(f==0)Segment(gr,xb,gy0,gy0+(gy1-gy0)*.35f,z,t,Brick,true);
                    Chip(gr,xb,gy0,gy0+(gy1-gy0)*.62f,z,t,Brick,true);
                }
                if(damage==0||Chance(.63f))Segment(xa,xb,gy1,y+h,z,t,Wall,f==0);
                else Rod(V(c,y+h-.08f,z),V(c+.44f,gy1-.18f,z+o*.22f),.024f,.024f,Steel);
                if(damage==0||Chance(.54f))Window(gl,gr,gy0,gy1,z,o,damage>0,industrial||office||kind==UrbanBuildingKind.School);
                if(balcony){
                    if(district && damage==0 && i!=doorBay)RoundBalcony(x,y,z);
                    else if(!district || i!=doorBay)Balcony(x,y,z,damage>0);
                }
                if(!rear && (kind==UrbanBuildingKind.Apartment||kind==UrbanBuildingKind.School) && i%3==0)
                    Box(c,y+h-.11f,z+o*.062f,span*.94f,.16f,.17f,Accent);
            }

            void Chip(float x0,float x1,float y0,float y1,float z,float t,int m,bool highRight)
            {
                if(x1-x0<.08f||y1-y0<.08f)return;
                float sx=x1-x0,sy=y1-y0;
                var p=new[]{V(x0,y0,z),V(x1,y0,z),V(x1,y0+sy*(highRight?.96f:.31f),z),
                    V(x0+sx*.62f,y0+sy*Range(.39f,.48f),z),V(x0+sx*.33f,y0+sy*Range(.41f,.59f),z),
                    V(x0,y0+sy*(highRight?.28f:.93f),z)};
                batch.Prism(p,F*t,m);
            }

            void Window(float l,float r,float a,float b,float z,float o,bool broken,bool grid)
            {
                float front=z+o*.155f,x=(l+r)*.5f,dy=b-a,sx=r-l;
                Box(x,a+.048f,z+o*.166f,sx+.14f,.094f,.25f,Frame);
                if(!broken||Chance(.72f))Box(x,b-.042f,front,sx,.064f,.062f,Steel);
                Box(l+.027f,(a+b)*.5f,front,.058f,dy,.066f,Steel,a<3);
                if(!broken)Box(r-.029f,(a+b)*.5f,front,.058f,dy,.066f,Steel,a<3);
                int divisions=grid&&sx>1.82f?3:2;
                if(!broken||Chance(.53f))
                    for(int j=1;j<divisions;j++)Box(l+sx*j/divisions,(a+b)*.5f,front,.054f,dy,.055f,Steel,a<3);
                if(district && !broken && a>=3)
                    Box(x,(a+b)*.5f,z+o*.072f,sx,dy,.03f,Chance(.74f)?Black:Accent);
                if(!broken && a<3 && ((int)((x+z)*10)&3)!=0)
                    Box(x,(a+b)*.5f,front-.016f,sx-.10f,dy-.11f,.026f,district?Black:Accent,true);
                if(grid&&!broken)Box(x,a+dy*.57f,front,sx,.054f,.052f,Steel);
                if(district&&!broken&&o<0&&a<6.2f){
                    // Sheet-metal sill returns, folded drip nose and real transom: no filled openings.
                    Box(x,a-.022f,z+o*.259f,sx+.22f,.074f,.39f,Frame);
                    Box(x,a-.062f,z+o*.455f,sx+.23f,.096f,.043f,Steel);
                    Box(x,b+.046f,z+o*.208f,sx+.19f,.10f,.23f,Frame);
                    Box(x,b+.065f,z+o*.327f,sx+.21f,.057f,.038f,Steel);
                    if(!grid)Box(x,a+dy*.68f,front+o*.046f,sx-.03f,.043f,.043f,Steel);
                }
                if(!broken&&Chance(.13f)&&dy>1)Box(l+sx*.24f,(a+b)*.5f,z-o*.023f,sx*.42f,dy-.11f,.027f,Black);
            }

            void Balcony(float x,float y,float z,bool ruined)
            {
                float length=bay*(ruined?Range(.45f,.68f):.89f),reach=Range(.83f,1.17f),far=z-reach;
                Box(x,y-.07f,z-reach*.52f,length,.17f,reach,Frame);
                if(!ruined)Box(x,y+.38f,far,length,.73f,.11f,Chance(.69f)?Accent:Frame);
                if(!ruined||Chance(.55f))Rod(V(x-length*.5f,y+.79f,far),
                    V(x+length*.5f,y+(ruined?.24f:.79f),far-(ruined?.2f:0)),.066f,.054f,Steel);
                if(!ruined)
                    for(int s=-1;s<=1;s+=2)Box(x+s*length*.49f,y+.37f,z-reach*.52f,.079f,.72f,reach,Frame);
            }

            void Ends(int f)
            {
                float y=f*h+floor;int count=Mathf.Clamp(Mathf.RoundToInt(d/3.8f),2,7);
                float span=d/count;
                for(int s=-1;s<=1;s+=2){
                    if(LostBay(f,s<0?0:bays-1))continue;
                    float x=s*w*.5f;
                    for(int i=0;i<count;i++){
                        float z=-d*.5f+(i+.5f)*span;
                        bool torn=f>0&&Chance(preserved?.02f:.18f+wear*.20f+(s==(leftLoss?-1:1)?.16f:0));
                        bool blind=housing&&kind!=UrbanBuildingKind.RowHouse&&i!=1||Chance(.38f);
                        Box(x,y+h*.48f,z-span*.47f,.25f,h*.96f,span*.115f,Frame,f==0);
                        if(torn){
                            float stay=Range(.22f,.74f);
                            Box(x,y+h*stay*.5f,z+.14f,.25f,h*stay,span*.69f,Brick);
                            if(Chance(.62f))Rod(V(x,y+h*stay,z-.3f),V(x+s*.23f,y+h*stay+.42f,z-.21f),.025f,.025f,Steel);
                        } else if(blind){
                            Box(x,y+h*.498f,z,.244f,h*.992f,span*.939f,Wall,f==0);
                            if(i==1||i==count-1)Box(x+s*.018f,y+h*.47f,z+.12f,.25f,h*.80f,span*.32f,Accent);
                        } else {
                            Box(x,y+h*.16f,z,.25f,h*.32f,span*.94f,Wall,f==0);
                            Box(x,y+h*.875f,z,.25f,h*.25f,span*.94f,Wall,f==0);
                            Box(x,y+h*.554f,z+span*.405f,.26f,h*.48f,span*.14f,Wall,f==0);
                            if(preserved)Box(x,y+h*.55f,z,.06f,h*.48f,span*.88f,Black);
                            Box(x+s*.11f,y+h*.55f,z,.07f,h*.46f,.058f,Steel);
                            Box(x+s*.145f,y+h*.32f,z,.12f,.10f,span*.70f,Frame);
                        }
                    }
                    if(f==0||Chance(.68f))Box(x+s*.032f,y+h-.09f,0,.285f,.16f,d,Frame);
                }
            }

            void Decks()
            {
                for(int f=1;f<=levels;f++){
                    float y=f*h+floor;bool roof=f==levels;
                    if(preserved){Box(0,y-.12f,0,w,.245f,d,Frame);continue;}
                    float loss=Mathf.Clamp01((f/(float)levels)*wear*.83f);
                    for(int i=0;i<bays;i++){
                        if(LostBay(f-1,i))continue;
                        float u=(i+.5f)/bays,weak=Mathf.Max(0,1-Mathf.Abs(u-frontDamage)*3.2f);
                        if(roof&&loft&&Chance(.68f))continue;
                        if(Chance(weak*loss*(roof?1.38f:1)+.07f)){
                            float remains=Range(.22f,.55f),z=d*(loss>.39f?.5f:-.5f)*(1-remains);
                            Box(BayX(i),y-.13f,z,bay*.991f,.26f,d*remains,Frame);
                            Rod(V(BayX(i)-bay*.26f,y-.17f,z),V(BayX(i)-bay*.36f,y-.36f,z-Mathf.Sign(z)*d*.46f),.025f,.025f,Steel);
                            if(roof&&Chance(.35f))batch.Box(V(BayX(i),y-.62f,z-Mathf.Sign(z)*d*.35f),
                                V(bay*.79f,.24f,d*.46f),Quaternion.Euler(Range(24,52)*Mathf.Sign(z),0,Range(-12,11)),Frame);
                        }else Box(BayX(i),y-.12f,0,bay*.998f,.245f,d*.985f,Frame);
                    }
                }
            }

            void Roof()
            {
                float y=levels*h+floor;
                if(loft){
                    float ridge=kind==UrbanBuildingKind.RowHouse?Range(1.05f,2.38f):Range(.50f,1.12f);
                    for(int i=0;i<=bays;i++){
                        float x=-w*.5f+i*bay;
                        if(i==0||i==bays||Chance(.80f)){
                            Vector3 peak=V(x,y+ridge,0);
                            Rod(V(x,y-.05f,-d*.51f),peak,.093f,.13f,Steel);
                            Rod(peak,V(x,y-.05f,d*.51f),.093f,.13f,Steel);
                            if(industrial)Rod(V(x,y-.08f,-d*.50f),V(x,y-.08f,d*.50f),.095f,.125f,Steel);
                        }
                        if(i==bays)continue;
                        for(int s=-1;s<=1;s+=2){
                            if(!preserved && Chance(.28f+wear*.25f))continue;
                            float coverage=!preserved && Chance(.37f)?Range(.38f,.76f):1,r=d*.52f*coverage;
                            float angle=Mathf.Atan2(ridge,d*.52f)*Mathf.Rad2Deg;
                            batch.Box(V(x+bay*.5f,y+ridge*(1-coverage*.5f),s*r*.5f),
                                V(bay*.996f,.095f,r/Mathf.Cos(angle*Mathf.Deg2Rad)),Quaternion.Euler(s*angle,0,0),industrial?Accent:Brick);
                            if(industrial)for(int j=0;j<4;j++) {
                                float xx=x+bay*.12f+j*bay*.24f;
                                Rod(V(xx,y+ridge+.07f,0),V(xx,y+ridge*(1-coverage)+.07f,s*r),.045f,.055f,Steel);
                            }
                        }
                    }
                    return;
                }
                for(int i=0;i<bays;i++){
                    if(LostBay(levels-1,i)||Chance(.14f+wear*.46f)&&i!=doorBay)continue;
                    float x=BayX(i);
                    Box(x,y+.27f,zFront+.04f,bay*(Chance(.28f)?Range(.40f,.83f):.992f),.59f,.24f,Frame);
                    if(Chance(.61f))Box(x,y+.24f,-zFront-.04f,bay*.88f,.53f,.21f,Wall);
                }
                if(office||kind==UrbanBuildingKind.PanelTower||kind==UrbanBuildingKind.School){
                    float x=(leftLoss?1:-1)*w*.29f;
                    Box(x,y+.55f,d*.12f,Mathf.Min(2.7f,w*.21f),1.1f,Mathf.Min(2.4f,d*.27f),Wall);
                    Box(x,y+1.12f,d*.12f,Mathf.Min(2.85f,w*.235f),.15f,Mathf.Min(2.55f,d*.29f),Frame);
                    if(Chance(.70f)){
                        var a=V(x,y+1.11f,d*.13f);var b=V(x+.12f,y+Range(2.4f,3.8f),d*.13f);
                        Rod(a,b,.061f,.063f,Steel);Rod(b-U*.23f-R*.49f,b-U*.18f+R*.53f,.036f,.039f,Steel);
                    }
                }
            }

            void Interior()
            {
                for(int i=0;i<bays;i++){
                    float x=BayX(i);
                    if(Mathf.Abs(x-doorX)<doorW*.54f+.82f)continue;
                    float z=d*Range(.14f,.38f);
                    if(industrial||kind==UrbanBuildingKind.School){
                        float table=Mathf.Min(bay*.70f,1.48f);
                        Box(x,.92f,z,table,.093f,.66f,Brick);
                        for(int s=-1;s<=1;s+=2)Box(x+table*.376f*s,.48f,z,.091f,.81f,.54f,Steel);
                        if(Chance(.61f))Box(x,.71f,z+.48f,.33f,1.17f,.21f,Steel);
                    }else{
                        float cabinet=Mathf.Clamp(bay*.30f,.39f,.94f);
                        Box(x,.55f,z,cabinet,.86f,.49f,Accent);
                        Box(x,.99f,z,cabinet+.05f,.093f,.52f,Frame);
                    }
                }
                if(w>9 && d>8 && !industrial){
                    float x=(doorX<0?1:-1)*(w*.5f-1.6f);
                    if(Mathf.Abs(x-doorX)<doorW*.56f+.64f)return;
                    Box(x,h*.44f+.1f,d*.19f,.15f,h*.88f,d*.48f,Brick,true);
                    Box(x,h*.43f+.1f,-d*.126f,.15f,h*.86f,d*.12f,Wall,true);
                    if(levels>1&&Chance(.64f)){
                        float sx=x*.87f;
                        for(int i=0;i<7;i++)Box(sx,floor+(i+1)*.075f,d*.33f-i*.24f,1.17f,(i+1)*.15f,.25f,Frame,true);
                        Rod(V(sx-.54f,1.10f,d*.339f),V(sx-.56f,2.11f,d*.33f-1.47f),.055f,.056f,Steel);
                    }
                }
            }

            void Finishes()
            {
                float z=zFront;
                if(kind==UrbanBuildingKind.School||industrial||office){
                    string sign=kind==UrbanBuildingKind.School?"ШКОЛА":kind==UrbanBuildingKind.Service?"РЕМОНТ":
                        kind==UrbanBuildingKind.Workshop?"ЦЕХ":levels>3?"УПРАВЛЕНИЕ":"КОНТОРА";
                    float y=levels>3&&office?levels*h+.45f:Mathf.Min(h-.19f,3.43f);
                    float sx=Mathf.Min(bay*1.59f,sign.Length*.42f+.39f);
                    Box(doorX,y,z-.18f,sx,.46f,.14f,Accent);
                    Box(doorX,y-.218f,z-.25f,sx,.025f,.055f,Steel);
                    IndustrialArt.Sign(root,sign,V(doorX,y,z-.264f),office?.245f:.285f,new Color(.78f,.73f,.57f,1));
                } else if(housing) {
                    float x=doorX+doorW*.63f;
                    Box(x,2.18f,z-.15f,.39f,.25f,.044f,Accent);
                    IndustrialArt.Sign(root,rng.Next(1,98).ToString("00"),V(x,2.18f,z-.178f),.164f,new Color(.79f,.81f,.73f));
                }
                if(!district&&w>8&&Chance(.73f)){
                    float x=(leftLoss?1:-1)*(w*.5f-.29f),start=Mathf.Min(levels*h*.83f,8.52f),end=Range(.41f,2.6f);
                    Rod(V(x,start,z-.229f),V(x,end,z-.229f),.086f,.095f,Steel);
                    Rod(V(x,end,z-.229f),V(x+(leftLoss?.17f:-.21f),end-.39f,z-.32f),.081f,.093f,Steel);
                    if(levels>1){
                        var a=V(x,Mathf.Min(3.9f,h+.47f),z-.229f);
                        var b=V(x*.4f,3.49f,z-.344f);var c=V(-x*.43f,3.78f,z-.258f);
                        Rod(a,b,.020f,.020f,Black);Rod(b,c,.019f,.019f,Black);
                        Rod(c,c+V(-.33f,-.79f,-.11f),.019f,.019f,Black);
                    }
                }
            }

            void Demolished()
            {
                float z=(Chance(.50f)?1:-1)*d*.41f,sx=Chance(.50f)?-1:1,x=sx*w*.35f;
                float a=Mathf.Min(x,x+sx*w*.13f),b=Mathf.Max(x,x+sx*w*.13f);
                Segment(a,b,floor,floor+1.31f,z,.32f,Brick,true);
                Chip(a-.14f,b+.18f,floor+1.17f,floor+2.93f,z,.31f,Brick,Chance(.5f));
                Box(x+sx*w*.11f,1.27f,z*.69f,.31f,2.31f,d*.25f,Frame,true);
                var p=V(x-sx*.63f,.65f,-d*.18f);
                batch.Box(p,V(w*.20f,.25f,d*.39f),Quaternion.Euler(-13,sx*21,sx*20),Frame);
                Rod(p+V(-.54f,.23f,-.39f),p+V(-1.41f,.49f,-.99f),.035f,.035f,Steel);
                Rod(p+V(.34f,.26f,.69f),p+V(.73f,.04f,1.21f),.027f,.027f,Steel);
            }

            void Scatter(Vector3 safe)
            {
                int count=kind==UrbanBuildingKind.Rubble?31:Mathf.Clamp(Mathf.RoundToInt(11+w*.56f+levels*.74f),12,33);
                for(int i=0;i<count;i++){
                    int edge=rng.Next(4);
                    float x=edge==0?Range(-w*.5f,-w*.36f):edge==1?Range(w*.36f,w*.5f):Range(-w*.47f,w*.47f);
                    float z=edge==2?Range(zFront-.37f,zFront+.78f):edge==3?Range(-zFront-.20f,-zFront+.32f):Range(zFront,-zFront);
                    if(Mathf.Abs(x-doorX)<doorW*.52f+1.04f&&z<=safe.z+1.23f)continue;
                    bool slab=Chance(.20f);
                    float sz=slab?Range(.47f,1.04f):Range(.17f,.52f),ht=slab?Range(.095f,.24f):Range(.13f,.31f);
                    float y=floor+ht*.29f;
                    batch.Box(V(x,y,z),V(sz,ht,sz*Range(.68f,1.57f)),Quaternion.Euler(Range(-26,26),Range(0,360),Range(-29,29)),
                        Chance(.49f)?Frame:Chance(.36f)?Moss:Brick);
                    if(slab&&Chance(.28f))Rod(V(x,y+.054f,z),V(x+Range(-.14f,.57f),y+.21f,z-sz*.71f),.021f,.020f,Steel);
                }
                if(w>7&&(kind==UrbanBuildingKind.Rubble||levels>2&&Chance(.77f))){
                    var p=V((leftLoss?-1:1)*w*.38f,.53f,zFront+.44f);
                    batch.Box(p,V(Mathf.Min(w*.23f,2.13f),.22f,Range(1.55f,2.8f)),
                        Quaternion.Euler(Range(-30,-18),Range(-18,50),Range(-10,18)),Frame);
                    Rod(p+V(-.69f,.15f,-.38f),p+V(-1.19f,.14f,-1.13f),.027f,.027f,Steel);
                    Rod(p+V(.28f,.14f,-.42f),p+V(.64f,.11f,-1.07f),.026f,.026f,Steel);
                }
            }
        }

        // All pieces share a material-batched mesh. No per-window GameObject or collider;
        // several dozens of primitive wall/floor colliders are attached to a single child.
        sealed class Batch
        {
            readonly List<Vector3> vertices=new List<Vector3>(2048);
            readonly List<Vector3> normals=new List<Vector3>(2048);
            readonly List<int>[] slots={new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>(),new List<int>()};

            public void Box(Vector3 c,Vector3 s,Quaternion q,int m)
            {
                Vector3 x=q*(Vector3.right*s.x*.5f),y=q*(Vector3.up*s.y*.5f),z=q*(Vector3.forward*s.z*.5f);
                Emit(c+x-y-z,c+x+y-z,c+x+y+z,c+x-y+z,q*Vector3.right,m);
                Emit(c-x-y+z,c-x+y+z,c-x+y-z,c-x-y-z,q*Vector3.left,m);
                Emit(c-x+y-z,c-x+y+z,c+x+y+z,c+x+y-z,q*Vector3.up,m);
                Emit(c-x-y+z,c-x-y-z,c+x-y-z,c+x-y+z,q*Vector3.down,m);
                Emit(c+x-y+z,c+x+y+z,c-x+y+z,c-x-y+z,q*Vector3.forward,m);
                Emit(c-x-y-z,c-x+y-z,c+x+y-z,c+x-y-z,q*Vector3.back,m);
            }
            public void Prism(Vector3[] p,Vector3 shift,int m)
            {
                Vector3 offset=shift*.5f,axis=shift.normalized;
                for(int i=1;i<p.Length-1;i++){
                    Tri(p[0]+offset,p[i]+offset,p[i+1]+offset,axis,m);
                    Tri(p[0]-offset,p[i+1]-offset,p[i]-offset,-axis,m);
                }
                for(int i=0;i<p.Length;i++){
                    var a=p[i];var b=p[(i+1)%p.Length];
                    Emit(a-offset,b-offset,b+offset,a+offset,Vector3.Cross(b-a,axis).normalized,m);
                }
            }
            void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 n,int m)
            {
                int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
                normals.Add(n);normals.Add(n);normals.Add(n);
                var list=slots[m];list.Add(i);list.Add(i+1);list.Add(i+2);
            }
            void Emit(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m)
            {
                int i=vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                normals.Add(n);normals.Add(n);normals.Add(n);normals.Add(n);
                var list=slots[m];list.Add(i);list.Add(i+1);list.Add(i+2);list.Add(i);list.Add(i+2);list.Add(i+3);
            }
            public Mesh Bake(out List<int> active)
            {
                var mesh=new Mesh{name="Панели, кирпич и стальной каркас"};
                if(vertices.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(vertices);mesh.SetNormals(normals);
                active=new List<int>();for(int i=0;i<slots.Length;i++)if(slots[i].Count>0)active.Add(i);
                mesh.subMeshCount=active.Count;
                for(int i=0;i<active.Count;i++)mesh.SetTriangles(slots[active[i]],i,false);
                mesh.RecalculateBounds();mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }

    internal sealed class SketchUrbanMeshLifetime : MonoBehaviour
    {
        internal Mesh Mesh;
        void OnDestroy(){if(Mesh!=null)Destroy(Mesh);}
    }
}
