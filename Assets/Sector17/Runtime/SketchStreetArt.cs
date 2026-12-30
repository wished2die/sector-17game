using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal bool UrbanLampTime => started && !Indoor && (!LegacyDayCycle || clock>=ShiftLength*.62f || clock<ShiftLength*.13f);
    }

    internal sealed partial class ZoneWorld
    {
        SketchStreetLighting urbanStreetLighting;
        void BuildUrbanStreetDetails(Transform holder,Vector2Int cell,Vector3 origin)
        {
            var plan=UrbanPlan;
            if(plan==null||!plan.HasPaving(cell))return;
            var streets=new List<UrbanStreet>(plan.StreetsAt(cell));
            if(streets.Count==0)return;
            var artBatch=new StreetArtBatch(plan,streets,cell,origin,seed,(Vector2 p)=>Ground(p.x,p.y));
            if(!artBatch.Build())return;
            var node=IndustrialArt.Group(holder,"Городские детали · улица",Vector3.zero).gameObject;
            var data=node.AddComponent<SketchStreetDetails>();
            data.Mesh=artBatch.Mesh.Finish("Бордюры, фонари и городские детали");
            data.LampCount=artBatch.LampCount;data.CrosswalkCount=artBatch.Crossings.Count;
            data.BenchCount=artBatch.BenchCount;data.TreeCount=artBatch.TreeCount;
            data.Working=artBatch.Working;data.Crossings=artBatch.Crossings;
            node.AddComponent<MeshFilter>().sharedMesh=data.Mesh;
            node.AddComponent<MeshRenderer>().sharedMaterial=artBatch.TreeCount>0?art.Boughs:art.Soil;
            if(artBatch.Working.Count>0){
                var lens=IndustrialArt.Group(node.transform,"Янтарное стекло фонарей",Vector3.zero).gameObject;
                data.Lens=artBatch.Lens.Finish("Рассеиватели");
                lens.AddComponent<MeshFilter>().sharedMesh=data.Lens;
                var render=lens.AddComponent<MeshRenderer>();
                render.sharedMaterial=art.Paint("#E4BE74",.37f,.54f);
                render.shadowCastingMode=ShadowCastingMode.Off;
                if(urbanStreetLighting==null){
                    urbanStreetLighting=IndustrialArt.Group(root,"Городское освещение",Vector3.zero).gameObject.AddComponent<SketchStreetLighting>();
                    urbanStreetLighting.Initialize(game);
                }
                urbanStreetLighting.Add(data);
            }
            if(artBatch.Solids.Count>0){
                var posts=IndustrialArt.Group(node.transform,"Основания · коллизии тротуара",Vector3.zero).gameObject;
                posts.layer=8;
                foreach(var post in artBatch.Solids){
                    var collider=posts.AddComponent<BoxCollider>();collider.center=post.center;collider.size=post.size;
                }
            }
        }

        sealed class StreetArtBatch
        {
            internal readonly DetailMesh Mesh=new DetailMesh{WindMask=true},Lens=new DetailMesh();
            internal readonly List<Vector3> Working=new List<Vector3>(),Crossings=new List<Vector3>();
            internal readonly List<Bounds> Solids=new List<Bounds>();
            internal int LampCount,TreeCount,BenchCount;
            readonly SketchUrbanPlan plan;
            readonly List<UrbanStreet> streets;
            readonly Vector2Int cell;
            readonly Vector3 origin;
            readonly int seed;
            readonly System.Func<Vector2,float> height;
            readonly List<Vector2> occupied=new List<Vector2>();
            readonly List<Vector2> crossCenters=new List<Vector2>();

            static readonly Vector3 U=Vector3.up;
            static readonly Color Concrete=new Color(.58f,.555f,.496f), Ash=new Color(.43f,.421f,.377f),
                Steel=new Color(.335f,.370f,.355f), Iron=new Color(.247f,.257f,.239f),
                Rust=new Color(.444f,.331f,.263f), Wood=new Color(.387f,.317f,.238f),
                Leaf=new Color(.393f,.456f,.264f), Loam=new Color(.272f,.277f,.186f),
                Lime=new Color(.731f,.700f,.570f), White=new Color(.86f,.846f,.745f),
                Blue=new Color(.29f,.42f,.47f), Amber=new Color(.73f,.64f,.38f);

            internal StreetArtBatch(SketchUrbanPlan plan,List<UrbanStreet> streets,Vector2Int cell,Vector3 origin,int seed,System.Func<Vector2,float> height)
            {this.plan=plan;this.streets=streets;this.cell=cell;this.origin=origin;this.seed=seed;this.height=height;}
            static Vector3 V(Vector2 p,float y)=>new Vector3(p.x,y,p.y);
            static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            bool Here(Vector2 p)=>SketchUrbanPlan.Cell(p)==cell;
            uint Roll(Vector2 p,int salt)=>WorldLayout.Hash(seed,Mathf.RoundToInt(p.x*3),Mathf.RoundToInt(p.y*3),salt);
            float B(Vector2 p,int salt)=>(Roll(p,salt)&0xffffu)/65535f;
            Vector3 At(Vector2 p,float y=0)=>V(p,height(p)+y)-V(new Vector2(origin.x,origin.z),0);
            Vector3 Walk(Vector2 p)=>At(p,.020f);
            Vector3 Lane(Vector2 p)=>At(p,.047f);
            bool Marked(Vector2 p)=>plan.Paving(p,out var asphalt,out _)>.10f && asphalt>.08f;
            bool InWalk(Vector2 p,float clearance=.28f){
                return plan.Paving(p,out var asphalt,out _)>.10f && asphalt<-.38f && !plan.Footprint(p,clearance);
            }
            static Quaternion Face(Vector2 f)=>Quaternion.LookRotation(V(f,0),U);
            void Flat(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color dye){
                if(Vector3.Cross(b-a,c-a).y<0){Mesh.Tri(a,c,b,dye);Mesh.Tri(a,d,c,dye);}
                else {Mesh.Tri(a,b,c,dye);Mesh.Tri(a,c,d,dye);}
            }
            void Stripe(Vector2 p,Vector2 f,float halfWidth,float halfLength,Color dye){
                Vector2 s=new Vector2(f.y,-f.x)*halfWidth,d=f*halfLength;
                Flat(Lane(p-s-d),Lane(p-s+d),Lane(p+s+d),Lane(p+s-d),dye);
            }
            bool Space(Vector2 p,float radius){
                foreach(var a in occupied)if((a-p).sqrMagnitude<radius*radius)return false;
                occupied.Add(p);return true;
            }

            internal bool Build(){
                bool any=false;
                foreach(var r in streets){
                    var delta=r.B-r.A;float len=delta.magnitude;
                    if(len<5||r.Width<2.8f)continue;
                    var f=delta/len;var s=new Vector2(f.y,-f.x);
                    if(!r.Alley&&r.Width>6f)Crosswalks(r,f,s,len);
                    if(r.Main&&r.Width>9f)
                        for(float t=6;t<len-4;t+=10.7f){
                            var p=r.A+f*t;
                            if(!Here(p)||NearCross(p,4.7f)||!Marked(p))continue;
                            float q=B(p,12093);
                            if(q>.08f){Stripe(p,f,.058f,1.05f+q*.5f,Lime*(.78f+q*.18f));any=true;}
                        }
                    for(int i=-1;i<=1;i+=2){
                        any|=Curbs(r,f,s*i,len);
                        if(r.Sidewalk>.8f)any|=Furniture(r,f,s*i,len,i);
                    }
                }
                return any||Crossings.Count>0;
            }

            void Crosswalks(UrbanStreet r,Vector2 f,Vector2 s,float len){
                foreach(var other in streets){
                    if(other.Alley||other.City!=r.City||other.Width<5.50f||(!other.Main&&!r.Main && r.Width<8.5f))continue;
                    var v=other.B-other.A;float otherLen=v.magnitude;if(otherLen<4)continue;v/=otherLen;
                    float den=Cross(f,v);if(Mathf.Abs(den)<.78f)continue;
                    var d=other.A-r.A;float along=Cross(d,v)/den,t=Cross(d,f)/den;
                    if(along<-.6f||along>len+.6f||t<-.6f||t>otherLen+.6f)continue;
                    var cross=r.A+f*along;
                    if(B(cross,10331)<.18f)continue;
                    for(int sign=-1;sign<=1;sign+=2){
                        float z=along+sign*(other.Width*.50f+1.86f);
                        if(z<1.38f||z>len-1.38f)continue;
                        var p=r.A+f*z;
                        if(!Here(p)||NearCross(p,1.65f)||!Marked(p))continue;
                        if(!Marked(p+r.Width*.37f*s)||!Marked(p-r.Width*.37f*s))continue;
                        crossCenters.Add(p);Crossings.Add(Lane(p));
                        for(float x=-r.Width*.5f+.68f;x<r.Width*.5f-.46f;x+=.78f){
                            var q=p+s*x;
                            float age=B(q,39219);
                            if(age<.095f)continue;
                            var k=q+f*((age-.5f)*.38f);
                            Stripe(k,f,.205f,Mathf.Lerp(.96f,1.32f,age),White*(.70f+age*.21f));
                            if(age>.64f)Stripe(q+f*1.35f,f,.13f,.15f,Lime*.73f);
                        }
                    }
                }
            }

            bool NearCross(Vector2 p,float radius){
                foreach(var q in crossCenters)if((p-q).sqrMagnitude<radius*radius)return true;
                return false;
            }

            bool Curbs(UrbanStreet road,Vector2 f,Vector2 outward,float len)
            {
                if(road.Sidewalk<.70f)return false;
                bool any=false;
                int n=Mathf.CeilToInt(len/1.76f);
                float step=len/n,offset=road.Width*.50f+.057f;
                for(int i=0;i<n;i++){
                    var a=road.A+outward*offset+f*(i*step);
                    var b=road.A+outward*offset+f*((i+1)*step);
                    var p=(a+b)*.5f;
                    if(!Here(p)||NearCross(p,2.0f))continue;
                    if(plan.Paving(p+outward*.17f,out float above,out _)<=.11f||above>.04f)continue;
                    plan.Paving(a,out var aLane,out _);plan.Paving(b,out var bLane,out _);
                    if(aLane>.34f||bLane>.34f)continue;
                    float wear=B(p,35771);
                    float top=.109f+wear*.009f;
                    var inset=outward*.081f;var toward=-outward*.070f;
                    var al=At(a+toward,.021f);var bl=At(b+toward,.021f);
                    var ah=At(a+inset,top);var bh=At(b+inset,top);
                    var ac=At(a+toward,top-.026f);var bc=At(b+toward,top-.026f);
                    var stone=Color.Lerp(Concrete,Ash,wear*.52f);
                    Mesh.Tri(al,ac,bl,stone*.81f);Mesh.Tri(ac,bc,bl,stone*.81f);
                    Mesh.Tri(bl,ac,al,stone*.79f);Mesh.Tri(bl,bc,ac,stone*.79f);
                    Flat(ac,bc,bh,ah,stone);
                    if(i%2==0){
                        var e=a+outward*Mathf.Min(.38f,road.Sidewalk*.27f);
                        var j=a+outward*(road.Sidewalk*.86f);
                        Flat(At(e-f*.012f,.043f),At(j-f*.012f,.043f),At(j+f*.012f,.043f),At(e+f*.012f,.043f),Ash*.81f);
                    }
                    any=true;
                }
                return any;
            }

            bool Furniture(UrbanStreet road,Vector2 f,Vector2 outward,float len,int side)
            {
                if(len<12)return false;
                bool any=false;
                float step=road.Main?23.6f:road.Alley?32f:25.5f;
                float start=6.9f+(side>0?0:3.1f)+2.4f*B(road.A,4756);
                float walk=road.Sidewalk;
                float lampD=road.Width*.5f+Mathf.Max(.55f,walk-.40f);
                for(float t=start;t<len-6.1f;t+=step){
                    var p=road.A+f*t+outward*lampD;
                    if(!Here(p)||NearCross(p,3.8f)||!InWalk(p)||!Space(p,1.75f))continue;
                    AddLamp(p,-outward,f,road.Main,road.Alley);
                    any=true;
                }
                if(walk<1.85f||road.Alley)return any;
                float propD=road.Width*.5f+walk-Mathf.Min(.59f,walk*.23f);
                for(float t=11.4f+(side>0?0:4.7f);t<len-6.5f;t+=road.Main?11.8f:15.9f){
                    var p=road.A+f*t+outward*propD;
                    if(!Here(p)||NearCross(p,3.7f)||!InWalk(p,.57f)||!Space(p,2.1f))continue;
                    float r=B(p,61779);
                    if(r<.19f)AddStreetCrates(p,f,r);
                    else if(road.Main && walk>2.42f && r>.44f)AddTree(p);
                    else if(walk>2.13f && r>.20f)AddBench(p,f,outward);
                    else AddBin(p,f,r);
                    any=true;
                }
                return any;
            }

            void AddStreetCrates(Vector2 p,Vector2 f,float r)
            {
                var at=Walk(p);
                var turn=Face(f)*Quaternion.Euler(0,12+r*63,0);
                Mesh.Block(at+U*.24f,new Vector3(.64f,.48f,.58f),Wood,turn);
                Mesh.Block(at+new Vector3(.08f,.52f,-.07f),new Vector3(.46f,.16f,.36f),Rust,turn);
                Solids.Add(new Bounds(at+U*.30f,new Vector3(.61f,.60f,.61f)));
            }

            void AddLamp(Vector2 p,Vector2 inward,Vector2 f,bool major,bool alley)
            {
                var baseP=Walk(p);
                float r=B(p,34804);
                bool broken=r<.22f,dead=r>=.22f&&r<.51f;
                float h=major?5.25f:alley?3.75f:4.51f;
                var x=V(inward,0);var lean=V(f,0)*(broken?.34f:(r-.51f)*.09f);
                var elbow=baseP+U*(h-.55f)+lean;
                var neck=baseP+U*(h-.055f)+x*.34f+lean;
                var throat=neck+x*(major?1.00f:.76f);
                var steel=Color.Lerp(Steel,Rust,broken?.61f:r*.34f);
                Mesh.Block(baseP+U*.078f,new Vector3(.35f,.174f,.36f),DarkStone(),Face(f));
                Mesh.Stem(baseP+U*.15f,baseP+U*.76f,.117f,.084f,steel,7);
                Mesh.Stem(baseP+U*.73f,elbow,.067f,.044f,steel,7);
                Mesh.Stem(elbow,neck,.044f,.037f,steel,6);
                Mesh.Stem(neck,throat,.037f,.034f,steel,6);
                if(!broken){
                    Mesh.Block(throat+U*.034f,new Vector3(.385f,.177f,.276f),steel,Face(inward));
                    Mesh.Block(throat-U*.046f,new Vector3(.329f,.080f,.217f),dead?Iron:Amber*.74f,Face(inward));
                    if(!dead){
                        Lens.Block(throat-U*.086f,new Vector3(.299f,.043f,.193f),White,Face(inward));
                        Working.Add(throat-U*.26f);
                    }
                } else {
                    Vector3 loose=throat-.20f*U-x*.047f,tip=loose+new Vector3(.11f,-.21f,.09f);
                    Mesh.Stem(throat,loose,.020f,.017f,Iron,4);Mesh.Stem(loose,tip,.017f,.015f,Rust,4);
                    Mesh.Block(loose+U*.041f,new Vector3(.19f,.15f,.23f),Rust,Quaternion.Euler(-22,19,17));
                }
                Mesh.Block(baseP+U*.90f+x*.069f,new Vector3(.08f,.201f,.105f),Iron,Face(f));
                Solids.Add(new Bounds(baseP+U*.68f,new Vector3(.28f,1.35f,.28f)));
                LampCount++;
            }

            Color DarkStone()=>Color.Lerp(Ash,Iron,.46f);

            void AddBench(Vector2 p,Vector2 f,Vector2 outward)
            {
                var baseP=Walk(p);var along=V(f,0);var back=V(outward,0);
                var q=Face(outward);
                for(int i=-1;i<=1;i+=2){
                    var s=baseP+along*i*.64f;
                    Mesh.Block(s+U*.23f,new Vector3(.16f,.45f,.48f),Concrete*.84f,q);
                    Mesh.Stem(s+back*.12f+U*.32f,s+back*.24f+U*.87f,.035f,.030f,Iron,5);
                }
                for(int j=0;j<3;j++)
                    Mesh.Block(baseP+U*(.48f+j*.013f)+back*(-.17f+j*.16f),new Vector3(1.75f,.088f,.138f),Wood*(.91f+j*.058f),q);
                for(int i=0;i<2;i++)
                    Mesh.Block(baseP+U*(.68f+i*.17f)+back*.232f,new Vector3(1.73f,.124f,.066f),Wood*(1-i*.11f),q);
                BenchCount++;
            }

            void AddBin(Vector2 p,Vector2 f,float r)
            {
                var b=Walk(p);var q=Face(f);
                if(r<.20f){
                    Mesh.Stem(b,b+U*.79f,.091f,.059f,Steel,7);
                    Mesh.Stem(b+U*.53f,b+U*.65f,.067f,.067f,Lime,7);
                    return;
                }
                Mesh.Block(b+U*.055f,new Vector3(.38f,.112f,.35f),Iron,q);
                Mesh.Block(b+U*.29f,new Vector3(.34f,.49f,.31f),r>.76f?Rust:Blue,q);
                Mesh.Block(b+U*.547f,new Vector3(.386f,.070f,.357f),Steel,q);
                Mesh.Block(b+U*.586f,new Vector3(.206f,.016f,.169f),Iron,q);
            }

            void AddTree(Vector2 p)
            {
                var b=Walk(p);var tone=Color.Lerp(Leaf,new Color(.51f,.46f,.236f),B(p,92630)*.56f);
                float h=Mathf.Lerp(2.8f,4.1f,B(p,39557));var trunk=b+U*h;
                // Low 0.1m inset planter; trunk collision stays well outside the clear pedestrian lane.
                Mesh.Block(b+U*.050f,new Vector3(.83f,.112f,.83f),Concrete,Quaternion.identity);
                Mesh.Block(b+U*.104f,new Vector3(.665f,.023f,.665f),Loam,Quaternion.identity);
                int first=Mesh.Count;
                Mesh.Stem(b+U*.105f,trunk,.086f,.034f,Wood*.85f,7);
                for(int i=0;i<5;i++){
                    float a=6.283185f*(i*.20f+B(p,41597)*.27f);
                    var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    float k=B(p,28922+i);
                    var from=b+U*(.62f*h+k*.28f);
                    var tip=trunk+radial*Mathf.Lerp(.4f,.94f,k)+U*(k*.73f-.40f);
                    Mesh.Stem(from,tip,.045f,.017f,Wood*.82f,5);
                    Crown(tip+U*.23f,.47f+k*.31f,.70f+k*.33f,tone*(.84f+k*.24f),a*.45f);
                }
                Crown(trunk+U*.50f,.75f,.94f,tone*1.04f,B(p,60772)*4);
                Mesh.BendFrom(first,b.y+1.6f,h-.68f,127);
                Solids.Add(new Bounds(b+U*.54f,new Vector3(.195f,1.09f,.195f)));
                TreeCount++;
            }

            void Crown(Vector3 p,float w,float h,Color tint,float angle)
            {
                Vector3 top=p+U*h*.69f,bottom=p-U*h*.39f;
                const int n=7;
                for(int i=0;i<n;i++){
                    float a=angle+i*Mathf.PI*2/n,b=angle+(i+1)*Mathf.PI*2/n;
                    var l=p+new Vector3(Mathf.Cos(a)*w,i%2==0?.02f:-.10f,Mathf.Sin(a)*w);
                    var r=p+new Vector3(Mathf.Cos(b)*w,i%2==0?-.10f:.02f,Mathf.Sin(b)*w);
                    Mesh.Tri(l,top,r,tint*(.89f+(i%3)*.10f));
                    Mesh.Tri(l,r,bottom,tint*.78f);
                    var span=(r-l)*.19f;
                    var outward=((r+l)*.5f-p)*.51f;
                    for(int j=0;j<3;j++){
                        var axis=Vector3.Lerp(l,r,.19f+.29f*j);
                        var mid=Vector3.Lerp(axis,top,.29f+.12f*j);
                        var tip=axis+outward*(.62f+.27f*j)+U*(h*.22f*Mathf.Sin(3*a+j));
                        Mesh.Leaf(mid-span,mid+span,tip,tint*(.86f+.15f*j));
                        Mesh.Leaf(axis-span,axis+span,tip-U*(h*.26f),tint*.73f);
                    }
                }
            }
        }
    }

    internal sealed class SketchStreetDetails : MonoBehaviour
    {
        internal Mesh Mesh,Lens;
        internal List<Vector3> Working,Crossings;
        internal int LampCount,CrosswalkCount,BenchCount,TreeCount;
        void OnDestroy(){if(Mesh!=null)Destroy(Mesh);if(Lens!=null)Destroy(Lens);}
    }

    // One world-shared light budget. Street fixtures can number in hundreds, never hundreds of active lights.
    internal sealed class SketchStreetLighting : MonoBehaviour
    {
        const int Capacity=5;
        readonly Light[] pool=new Light[Capacity];
        readonly Vector3[] closest=new Vector3[Capacity];
        readonly float[] distances=new float[Capacity];
        readonly List<SketchStreetDetails> chunks=new List<SketchStreetDetails>();
        SectorGame game;
        float updateAt;
        internal void Initialize(SectorGame source)
        {
            game=source;
            for(int i=0;i<Capacity;i++){
                var l=IndustrialArt.Group(transform,"Свет улицы",Vector3.zero).gameObject.AddComponent<Light>();
                l.type=LightType.Point;
                var hd=HdrpWorldLighting.InitPunctual(l);
                // Five pooled point lights share the punctual atlas with the torch and fires.
                hd.SetShadowResolution(256);hd.shapeRadius=.09f;
                l.range=9.6f;l.intensity=HdrpWorldLighting.Candela(2.15f);l.color=new Color(1,.74f,.43f);
                l.shadows=LightShadows.Soft;l.renderMode=LightRenderMode.Auto;l.enabled=false;pool[i]=l;
            }
        }
        internal void Add(SketchStreetDetails data){chunks.Add(data);updateAt=0;}
        void LateUpdate()
        {
            if(Time.unscaledTime<updateAt)return;
            updateAt=Time.unscaledTime+.30f;
            Refresh();
        }
        internal void Refresh()
        {
            bool enabledByTime=game!=null&&game.UrbanLampTime;
            const float distanceLimit=48*48;
            for(int i=0;i<Capacity;i++)distances[i]=distanceLimit;
            for(int j=chunks.Count-1;j>=0;j--){
                var chunk=chunks[j];
                if(chunk==null){chunks.RemoveAt(j);continue;}
                if(!enabledByTime||!chunk.isActiveAndEnabled)continue;
                foreach(var point in chunk.Working){
                    var target=chunk.transform.TransformPoint(point);
                    float d=(target-game.PlayerPosition).sqrMagnitude;
                    if(d>=distances[Capacity-1])continue;
                    int i=Capacity-1;
                    while(i>0&&d<distances[i-1]){distances[i]=distances[i-1];closest[i]=closest[i-1];i--;}
                    distances[i]=d;closest[i]=target;
                }
            }
            for(int i=0;i<Capacity;i++){
                pool[i].enabled=distances[i]<distanceLimit;
                if(pool[i].enabled)pool[i].transform.position=closest[i];
            }
        }
    }
}
