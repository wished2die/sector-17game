using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    public enum RadtownFootprint { Rectangle, L, U, T, Courtyard }
    public enum RadtownBuildingKind { Industrial, Administrative, Military, Depot, Residential }
    [Serializable] public sealed class RadtownBuildingSettings
    {
        public int Seed=17; public float Width=28,Depth=28;
        public int Floors=5; [Range(0,1)]public float Decay=.42f;
        public RadtownFootprint Shape=RadtownFootprint.Rectangle;
        public RadtownBuildingKind Kind=RadtownBuildingKind.Residential;
        public bool OverheadBridge; public RadtownArchetype? Archetype;
        public bool ExactDoorways,GroundFloorLoot;
        public RadtownArchetypePreset Preset;
    }
    public sealed class RadtownLootSocket
    {
        public readonly Transform Marker; public readonly string Id,Kind;
        public RadtownLootSocket(Transform marker,string id,string kind){Marker=marker;Id=id;Kind=kind;}
    }
    public sealed class RadtownBuildingResult
    {
        public Transform Root,RoofAccess;
        public int FloorCount; public float FloorHeight; public Bounds LocalBounds;
        public readonly List<Transform> Entrances=new List<Transform>();
        public readonly List<RadtownLootSocket> LootSockets=new List<RadtownLootSocket>();
        public readonly List<RadtownDoorway> Doorways=new List<RadtownDoorway>();
        // Local-space foot positions, ordered from ground landing to roof. Markers do not block movement.
        public readonly List<Vector3> StairRoute=new List<Vector3>();
        public readonly List<Vector3> FloorLandings=new List<Vector3>();
    }
    public static class RadtownBuildingGenerator
    {
        public static RadtownBuildingResult Build(Transform parent,RadtownBuildingSettings settings,Material[] materials=null)
        {
            if(!parent)throw new ArgumentNullException(nameof(parent));
            if(settings==null)throw new ArgumentNullException(nameof(settings));
            if(float.IsNaN(settings.Width)||float.IsNaN(settings.Depth)||float.IsInfinity(settings.Width)||float.IsInfinity(settings.Depth)
                ||settings.Width<8||settings.Depth<8)throw new ArgumentException("Radtown parcels need at least 8 x 8 metres.");
            return new Plan(parent,settings,materials!=null&&materials.Length>=4?materials:RadtownMaterialGenerator.GetMaterials()).Construct();
        }
        internal static void Free(UnityEngine.Object o){if(!o)return;if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
        static Transform Tag(Transform p,string name,Vector3 at)
        { var t=new GameObject(name).transform;t.SetParent(p,false);t.localPosition=at;return t; }
        static readonly int[] VX={0,1,0,-1}, VZ={-1,0,1,0};
        sealed class Plan
        {
            readonly RadtownBuildingSettings s; readonly Material[] mats; readonly RadtownPresetValues style;
            readonly RadtownBuildingResult res=new RadtownBuildingResult();
            readonly int nx,nz,F; readonly int[,] h; readonly float X,Z,cw,cd,H,decay,inset;
            int cx,cz,liftX=-1,liftZ=-1,bLeft=-1,bRight=-1,bRow=-1,bFloor=-1;
            float ax,bx,z0,z1,z2,z3;
            readonly Dictionary<long,RadtownModuleResult> facade=new Dictionary<long,RadtownModuleResult>();
            RadtownBuildingMeshLifetime lease;
            public Plan(Transform parent,RadtownBuildingSettings cfg,Material[] mat)
            {
                s=cfg;mats=new[]{mat[0],mat[1],mat[2],mat[3]};decay=Mathf.Clamp01(s.Decay);
                var a=s.Archetype??(s.Kind==RadtownBuildingKind.Residential?(s.Floors>=7?RadtownArchetype.Residential9:RadtownArchetype.Residential5):
                    s.Kind==RadtownBuildingKind.Administrative?RadtownArchetype.Administration:s.Kind==RadtownBuildingKind.Depot?RadtownArchetype.Railway:
                    s.Kind==RadtownBuildingKind.Military?RadtownArchetype.Military:RadtownArchetype.Factory);
                style=s.Preset?s.Preset.Values:RadtownArchetypePreset.For(a);
                F=Mathf.Clamp(s.Floors>0?s.Floors:style.Floors(s.Seed),1,12);
                H=Mathf.Clamp(style.FloorHeight,2.85f,4.6f);
                inset=Mathf.Min(s.Width,s.Depth)<13?.56f:1.75f;
                float W=Mathf.Min(75,s.Width)-2*inset,D=Mathf.Min(75,s.Depth)-2*inset;
                X=-W*.5f; Z=-D*.5f;
                nx=Mathf.Clamp(Mathf.FloorToInt(W/Mathf.Max(4.0f,style.ModuleWidth)),1,10);
                nz=Mathf.Clamp(Mathf.FloorToInt(D/Mathf.Max(3.2f,style.ModuleWidth)),2,10);
                cw=W/nx;cd=D/nz;h=new int[nx,nz];
                bool shaped=nx>=3 && nz>=3;
                for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                    int arm=Mathf.Max(1,nx/4),bar=Mathf.Max(1,nz/3);
                    bool keep=!shaped||s.Shape==RadtownFootprint.Rectangle||
                     (s.Shape==RadtownFootprint.L&&(i<arm||j<bar))||
                     (s.Shape==RadtownFootprint.U&&(i<arm||i>=nx-arm||j>=nz-bar))||
                     (s.Shape==RadtownFootprint.T&&(Mathf.Abs(i-(nx-1)*.5f)<=Mathf.Max(.52f,nx*.14f)||j>=nz-bar))||
                     (s.Shape==RadtownFootprint.Courtyard&&(i<arm||i>=nx-arm||j<bar||j>=nz-bar));
                    h[i,j]=keep?F:0;
                }
                // Place core on two adjacent active cells at the street. Every supported shape has such a pair.
                float nearest=100;
                for(int i=0;i<nx;i++)if(h[i,0]>0 && h[i,1]>0 && Mathf.Abs(i-(nx-1)*.5f)<nearest)
                {cx=i;cz=0;nearest=Mathf.Abs(i-(nx-1)*.5f);}
                if(nearest==100)throw new ArgumentException("No valid stair core in parcel.");
                ax=X+cx*cw+.20f; bx=ax+Mathf.Min(2.84f,cw-1.42f);
                z0=Z+cz*cd+.20f; z1=z0+1.23f;
                z2=z1+Mathf.Min(3.55f,cd*2-2.85f);z3=z2+1.18f;
                // Distances over the true occupied lattice, not Manhattan distance through courtyards.
                var dist=new int[nx,nz]; var bfs=new Queue<Vector2Int>();
                for(int j=0;j<nz;j++)for(int i=0;i<nx;i++)dist[i,j]=-1;
                dist[cx,0]=dist[cx,1]=0;bfs.Enqueue(new Vector2Int(cx,0));bfs.Enqueue(new Vector2Int(cx,1));
                while(bfs.Count>0){var c=bfs.Dequeue();for(int k=0;k<4;k++){int u=c.x+VX[k],v=c.y+VZ[k];
                    if(Get(u,v)==0||dist[u,v]>=0)continue;dist[u,v]=dist[c.x,c.y]+1;bfs.Enqueue(new Vector2Int(u,v));}}
                for(int j=0;j<nz;j++)for(int i=0;i<nx;i++)if(h[i,j]>0){
                    if(dist[i,j]>=3 && F>2)h[i,j]=Mathf.Max(2,F-(dist[i,j]-2)/2-1);
                    if(!Core(i,j)&&liftX<0&&dist[i,j]>1){liftX=i;liftZ=j;}
                }
                if(s.OverheadBridge && F>=2){
                    for(int j=nz/2;j>=0&&bLeft<0;j--)for(int i=0;i<nx-2;i++){
                        if(Get(i,j)<2||Get(i+1,j)!=0)continue;
                        int k=i+2;while(k<nx&&Get(k,j)==0)k++;
                        if(k<nx&&Get(k,j)>=2){bLeft=i;bRight=k;bRow=j;bFloor=1;break;}
                    }}
                res.Root=Tag(parent,"Radtown | "+s.Kind+" "+s.Seed,Vector3.zero);res.FloorCount=F;res.FloorHeight=H;
                lease=res.Root.gameObject.AddComponent<RadtownBuildingMeshLifetime>();
            }
            int Get(int i,int j)=>i<0||j<0||i>=nx||j>=nz?0:h[i,j];
            bool Core(int i,int j)=>i==cx&&(j==cz||j==cz+1);
            int Seed(int i,int j,int f,int k){unchecked{return s.Seed ^ i*73856093 ^ j*19349663 ^ f*83492791 ^ k*196613;}}
            float R(int i,int j,int f,int k)=>RadtownPresetValues.Sample(Seed(i,j,f,k),83);
            float Mid(float a,float b)=>(a+b)*.5f;
            public RadtownBuildingResult Construct()
            {
                try{
                    for(int f=0;f<=F;f++){
                        var floor=new FloorMesh();
                        try{
                            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                                int levels=h[i,j];if(levels==0||f>levels)continue;
                                float x=X+i*cw,z=Z+j*cd,y=f*H;
                                // A single continuous walking slab everywhere except the stair and damaged optional corner.
                                Slab(floor,x,z,y,i,j,f);
                                if(f==levels){RoofEdge(floor,i,j,f,x,z,y);continue;}
                                for(int k=0;k<4;k++)if(Get(i+VX[k],j+VZ[k])<=f)Exterior(floor,i,j,k,f,x,z,y);
                                if(Get(i+1,j)>f && !Core(i,j)&&!Core(i+1,j))
                                    Portal(floor,new Vector3(x+cw,y,z+cd*.5f),90,cd,H,1.52f,.14f,0);
                                if(Get(i,j+1)>f && !Core(i,j)&&!Core(i,j+1))
                                    Portal(floor,new Vector3(x+cw*.5f,y,z+cd),0,cw,H,1.56f,.14f,0);
                                if(i==liftX && j==liftZ)Elevator(floor,x,z,y);
                                Dress(floor,i,j,f,x,z,y);
                            }
                            if(f<F)Stairs(floor,f);
                            if(f==bFloor)Bridge(floor,f);
                            if(f==F)RoofHouse(floor);
                            floor.Commit(res.Root,"Level "+f,lease,mats);
                        }finally{floor.Cleanup();}
                    }
                    if(s.GroundFloorLoot)EnsureBranchLoot();
                    RadtownArchetypeDetails.Append(res,s,mats,nx,nz,X,Z,cw,cd,H,Get,
                        Rect.MinMaxRect(ax-.68f,z0-.55f,bx+1.55f,z3+.80f));
                    var pieces=res.Root.GetComponentsInChildren<MeshFilter>(true); bool first=true;
                    foreach(var piece in pieces){if(!piece.sharedMesh)continue;var bounds=piece.sharedMesh.bounds;
                        if(first){res.LocalBounds=bounds;first=false;}else res.LocalBounds.Encapsulate(bounds);}
                    BuildingInteriorAudio.Cells(res.Root,h,X,Z,cw,cd,H,false,s.Kind==RadtownBuildingKind.Industrial||s.Kind==RadtownBuildingKind.Military||s.Kind==RadtownBuildingKind.Depot);
                    return res;
                }catch{Free(res.Root.gameObject);throw;}
                finally{foreach(var m in facade.Values){Free(m.RenderMesh);Free(m.ColliderMesh);}}
            }
            void Slab(FloorMesh m,float x,float z,float y,int i,int j,int f)
            {
                Rect cut=new Rect();bool opening=false;
                if(Core(i,j)&&f>0){cut=Rect.MinMaxRect(ax,z1,bx,z3);opening=true;}
                else if(i==liftX && j==liftZ && f>0 && f<h[i,j]){
                    cut=Rect.MinMaxRect(x+.49f,z+.48f,x+1.66f,z+1.70f);opening=true;}
                else if(!Core(i,j)&&!(i==liftX&&j==liftZ)&&f>0&&decay>.58f&&R(i,j,f,77)>.84f)
                {cut=Rect.MinMaxRect(x+.48f,z+cd-.90f,x+1.19f,z+cd-.40f);opening=true;}
                void Deck(float a,float b,float c,float d){if(c-a>.008f&&d-b>.008f)
                    m.Box(new Vector3(Mid(a,c),y-.09f,Mid(b,d)),new Vector3(c-a,.18f,d-b),0,true);}
                float x1=x+cw,zE=z+cd;
                if(!opening||cut.xMax<=x||cut.xMin>=x1||cut.yMax<=z||cut.yMin>=zE){Deck(x,z,x1,zE);return;}
                float l=Mathf.Max(x,cut.xMin),r=Mathf.Min(x1,cut.xMax),n=Mathf.Max(z,cut.yMin),v=Mathf.Min(zE,cut.yMax);
                Deck(x,z,l,zE);Deck(r,z,x1,zE);Deck(l,z,r,n);Deck(l,v,r,zE);
            }
            void Exterior(FloorMesh m,int i,int j,int side,int f,float x,float z,float y)
            {
                int ni=i+VX[side],nj=j+VZ[side],adj=Get(ni,nj);float len=(side%2==0?cw:cd);
                Vector3 p=new Vector3(x+cw*.5f+VX[side]*cw*.5f,y,z+cd*.5f+VZ[side]*cd*.5f);
                float yaw=-90*side;
                bool street=f==0&&side==0&&j==0&&i==cx;
                bool rear=f==0&&side==2&&j==nz-1&&i==nx-1;
                bool bridge=f==bFloor&&j==bRow&&((side==1&&i==bLeft)||(side==3&&i==bRight));
                bool roofDoor=f>0&&adj==f&&(side==0||side==3||R(i,j,f,side)>.4f);
                if(street||rear||bridge||roofDoor){
                    Portal(m,p,yaw,len,H,street?1.95f:1.55f,.34f,0);
                    if(street||rear){
                        var t=Tag(res.Root,"Entrance "+res.Entrances.Count,p+new Vector3(VX[side]*.46f,.025f,VZ[side]*.46f));
                        t.localRotation=Quaternion.Euler(0,yaw,0);res.Entrances.Add(t);
                        // Cast-in projecting portal. Does not narrow the clear entrance.
                        var at=p+new Vector3(VX[side]*.20f,H-.38f,VZ[side]*.20f);
                        m.Box(at,new Vector3(Mathf.Min(2.48f,len),.15f,inset<1? .49f:1.25f),0,false,Quaternion.Euler(0,yaw,0));
                        if(street)NumberPlate(m,p,yaw,H);
                    } return;
                }
                bool courtyard=ni>=0&&ni<nx&&nj>=0&&nj<nz&&adj==0;
                int variant=(int)(R(i,j,f,side+20)*6);
                bool upper=f!=0;
                long key=(long)(side%2)+(upper?2:0)+(courtyard?4:0)+variant*8;
                if(!facade.TryGetValue(key,out var result)){
                    var mod=new RadtownModuleSettings{Width=len,Height=H,WallThickness=.32f,Decay=decay};
                    int sv=Seed(variant,side%2,upper?1:0,courtyard?13:7);
                    style.Apply(ref mod,sv,upper);
                    // Balconies project into the reserved setback, never the street parcel.
                    // Deep escape modules only go inside generously wide courtyards.
                    if(!courtyard||cw<5.7f)mod.FireEscape=false;
                    if(!courtyard){mod.Canopy=false;if(inset<1.6f){mod.BalconyKind=RadtownBalconyKind.None;mod.Utility=false;}}
                    if(courtyard&&cw<4.2f)mod.BalconyKind=RadtownBalconyKind.Juliet;
                    result=RadtownModuleBuilder.BuildMesh(mod);facade.Add(key,result);
                }
                m.Module(result,Matrix4x4.TRS(p,Quaternion.Euler(0,yaw,0),Vector3.one));
            }
            void NumberPlate(FloorMesh m,Vector3 p,float yaw,float height)
            {
                var q=Quaternion.Euler(0,yaw,0);var plate=p+q*new Vector3(0,Mathf.Min(height-.20f,2.58f),-.22f);
                m.Box(plate,new Vector3(.94f,.31f,.036f),1,false,q);
                // Durable wing identification, stamped geometry rather than a unique material or font atlas.
                int number=(int)((uint)s.Seed%1000u);int[] masks={63,6,91,79,102,109,125,7,127,111};
                for(int d=2;d>=0;d--){int mask=masks[number%10];number/=10;
                    for(int bit=0;bit<7;bit++)if((mask&(1<<bit))!=0){
                        bool hor=bit==0||bit==3||bit==6;
                        float dx=(d-1)*.243f+(hor?0:bit==1||bit==2?.066f:-.066f);
                        float dy=bit==0?.097f:bit==3?-.097f:bit==6?0:bit==1||bit==5?.049f:-.049f;
                        m.Box(plate+q*new Vector3(dx,dy,-.023f),hor?new Vector3(.126f,.019f,.009f):new Vector3(.018f,.086f,.009f),0,false,q);
                    }}
            }
            void Portal(FloorMesh m,Vector3 c,float yaw,float w,float h,float opening,float thick,int slot)
            {
                Quaternion q=Quaternion.Euler(0,yaw,0);float ow=Mathf.Min(w-.3f,opening),sl=(w-ow)*.5f;
                if(s.ExactDoorways){ow=Mathf.Min(w-.3f,1.2f);sl=(w-ow)*.5f;}
                float door=Mathf.Min(s.ExactDoorways?2.2f:2.40f,h-.27f);
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 p=c+q*new Vector3(sign*(ow+sl)*.5f,h*.5f,0);
                    m.Box(p,new Vector3(sl,h,thick),slot,true,q);}
                m.Box(c+Vector3.up*(door+(h-door)*.5f),new Vector3(ow,h-door,thick),slot,true,q);
                if(s.ExactDoorways)res.Doorways.Add(new RadtownDoorway(c,yaw,ow,door,"portal-"+res.Doorways.Count));
            }
            void RoofEdge(FloorMesh m,int i,int j,int f,float x,float z,float y)
            {
                for(int k=0;k<4;k++)if(Get(i+VX[k],j+VZ[k])<f){
                    float l=k%2==0?cw:cd;var p=new Vector3(x+cw*.5f+VX[k]*(cw-.13f)*.5f,y+.17f,z+cd*.5f+VZ[k]*(cd-.13f)*.5f);
                    float broken=decay>.50f&&R(i,j,f,k+815)<decay*.38f?.68f:1f;
                    m.Box(p,new Vector3(l*broken,.34f,.14f),0,true,Quaternion.Euler(0,-k*90,0));
                }
            }
            void Elevator(FloorMesh m,float x,float z,float y)
            {
                // Sealed separate shaft: every landing still uses the permanently open stair.
                float sx=x+1.08f,sz=z+1.09f;
                m.Box(new Vector3(sx,y+H*.5f,sz-.65f),new Vector3(1.46f,H,.15f),0,true);
                m.Box(new Vector3(sx-.66f,y+H*.5f,sz),new Vector3(.15f,H,1.42f),0,true);
                m.Box(new Vector3(sx+.66f,y+H*.5f,sz),new Vector3(.15f,H,1.42f),0,true);
                m.Box(new Vector3(sx,y+H*.5f,sz+.65f),new Vector3(1.45f,H,.14f),0,true);
                for(int k=-1;k<=1;k+=2)m.Box(new Vector3(sx+k*.28f,y+1.06f,sz+.73f),new Vector3(.55f,2.1f,.035f),1,false);
            }
            void Dress(FloorMesh m,int i,int j,int f,float x,float z,float y)
            {
                if(Core(i,j)||i==liftX&&j==liftZ)return;
                float n=R(i,j,f,600);if(n>.42f && !(s.GroundFloorLoot&&f==0))return;
                float px=x+cw-.83f,pz=z+.76f;
                bool home=s.Kind==RadtownBuildingKind.Residential;
                int mat=home||s.Kind==RadtownBuildingKind.Administrative?2:1;
                // Keep furniture and sockets away from all centreline portals.
                m.Box(new Vector3(px,y+.54f,pz),new Vector3(1.16f,.12f,.58f),mat,false);
                for(int k=-1;k<=1;k+=2)m.Box(new Vector3(px+k*.49f,y+.25f,pz),new Vector3(.10f,.5f,.5f),mat,false);
                if(!home&&s.Kind!=RadtownBuildingKind.Administrative)
                    m.Box(new Vector3(px,y+1.34f,pz-.22f),new Vector3(1.10f,.10f,.48f),1,false);
                if((n>.17f && !(s.GroundFloorLoot&&f==0))||res.LootSockets.Count>=36)return;
                string id="f"+f+"/r"+j+"c"+i;
                string kind=home?"Residential":s.Kind==RadtownBuildingKind.Administrative?"Documents":
                    s.Kind==RadtownBuildingKind.Military?"Supply":s.Kind==RadtownBuildingKind.Depot?"Storage":"Tools";
                var t=Tag(res.Root,"Loot "+id,new Vector3(px,y+.607f,pz));
                res.LootSockets.Add(new RadtownLootSocket(t,id,kind));
            }
            // Fallback floor socket only where the actual room grid contains a slab,
            // never in a stair/elevator core or immediately in a hinged door's path.
            // Opposite corner from the standard table prevents floating or hidden crates.
            void EnsureBranchLoot()
            {
                bool Clear(Vector3 p){
                    foreach(var door in res.Doorways){
                        if(Mathf.Abs(p.y-door.Position.y)>1.45f)continue;
                        var hinge=door.Position+Quaternion.Euler(0,door.Yaw,0)*new Vector3(-.565f,0,0);
                        var d=p-hinge;d.y=0;
                        if(d.sqrMagnitude<1.56f*1.56f)return false;
                    }
                    return true;
                }
                for(int f=0;f<F;f++){
                    bool found=false;
                    foreach(var marker in res.LootSockets)
                        if(marker.Marker&&Mathf.FloorToInt(marker.Marker.localPosition.y/H)==f&&Clear(marker.Marker.localPosition)){found=true;break;}
                    if(found)continue;
                    for(int j=0;j<nz&&!found;j++)for(int i=0;i<nx&&!found;i++){
                        if(Get(i,j)<=f||Core(i,j)||(i==liftX&&j==liftZ))continue;
                        var p=new Vector3(X+i*cw+.88f,f*H+.025f,Z+j*cd+cd-.90f);
                        if(!Clear(p))continue;
                        string id="f"+f+"/r"+j+"c"+i+"/corner";
                        var t=Tag(res.Root,"Safe floor loot "+id,p);
                        res.LootSockets.Add(new RadtownLootSocket(t,id,"Storage"));found=true;
                    }
                }
            }

            void Stairs(FloorMesh m,int f)
            {
                float y=f*H,half=H*.5f,mid=Mid(ax,bx),width=(bx-ax)*.5f-.035f;
                float left=Mid(ax,mid),right=Mid(mid,bx),dz=z2-z1;
                int n=Mathf.CeilToInt(half/.175f);
                if(f==0){res.StairRoute.Add(new Vector3(left,y,z1-.55f));res.FloorLandings.Add(res.StairRoute[0]);}
                for(int side=0;side<2;side++)
                {
                    float xx=side==0?left:right,start=side==0?z1:z2,end=side==0?z2:z1,bottom=y+side*half;
                    for(int t=0;t<n;t++){
                        float a=(float)t/n,b=(t+1f)/n,top=bottom+half*b;
                        float za=Mathf.Lerp(start,end,a),zb=Mathf.Lerp(start,end,b);
                        m.Box(new Vector3(xx,top-.10f,Mid(za,zb)),new Vector3(width,.20f,Mathf.Abs(zb-za)+.002f),0,false);
                    }
                    // One continuous physical wedge per flight; no controller snagging on individual tread noses.
                    m.Ramp(xx,width,start,end,bottom,bottom+half);
                    res.StairRoute.Add(new Vector3(xx,bottom,start));
                    res.StairRoute.Add(new Vector3(xx,bottom+half*.5f,Mid(start,end)));
                    res.StairRoute.Add(new Vector3(xx,bottom+half,end));
                    if(side==0){res.StairRoute.Add(new Vector3(left,bottom+half,z2+.55f));res.StairRoute.Add(new Vector3(right,bottom+half,z2+.55f));}
                    // Original steel stringer and central handrail; no collision on the rail.
                    Vector3 a0=new Vector3(mid,bottom+.86f,start),b0=new Vector3(mid,bottom+half+.86f,end);
                    m.Beam(a0,b0,.046f,1);
                    for(int k=0;k<3;k++){float t=(k+.5f)/3;
                        m.Box(new Vector3(mid,bottom+t*half+.43f,Mathf.Lerp(start,end,t)),new Vector3(.033f,.86f,.033f),1,false);}
                }
                m.Box(new Vector3(mid,y+half-.09f,Mid(z2,z3)),new Vector3(bx-ax,.18f,z3-z2+.024f),0,true);
                var landing=new Vector3(right,(f+1)*H,z1-.55f);res.StairRoute.Add(landing);res.FloorLandings.Add(landing);
                if(f<F-1)res.StairRoute.Add(new Vector3(left,(f+1)*H,z1-.55f));
            }
            void Bridge(FloorMesh m,int f)
            {
                float x0=X+(bLeft+1)*cw,x1=X+bRight*cw,y=f*H,z=Z+(bRow+.5f)*cd;
                float len=x1-x0;
                m.Box(new Vector3(Mid(x0,x1),y-.10f,z),new Vector3(len+.12f,.20f,1.82f),0,true);
                m.Box(new Vector3(Mid(x0,x1),y+2.55f,z),new Vector3(len,.14f,1.94f),1,false);
                for(int d=-1;d<=1;d+=2){
                    m.Box(new Vector3(Mid(x0,x1),y+.48f,z+d*.86f),new Vector3(len,.96f,.11f),0,true);
                    int n=Mathf.Max(2,Mathf.CeilToInt(len/2.5f));
                    for(int k=0;k<=n;k++)m.Box(new Vector3(Mathf.Lerp(x0,x1,k/(float)n),y+1.73f,z+d*.86f),new Vector3(.09f,1.57f,.09f),1,false);
                }
            }
            void RoofHouse(FloorMesh m)
            {
                float y=H*F,mid=Mid(ax,bx),zz=Mid(z0,z3),width=bx-ax;
                for(int i=-1;i<=1;i+=2)m.Box(new Vector3(mid,y+1.29f,i<0?z0:z3),new Vector3(width+.22f,2.58f,.13f),0,true);
                m.Box(new Vector3(ax-.04f,y+1.29f,zz),new Vector3(.13f,2.58f,z3-z0),0,true);
                float doorMid=Mid(z0,z1),clear=Mathf.Min(z1-z0-.03f,s.ExactDoorways?1.2f:1.24f),a=doorMid-clear*.5f,b=doorMid+clear*.5f;
                if(a>z0+.001f)m.Box(new Vector3(bx+.03f,y+1.29f,Mid(a,z0)),new Vector3(.13f,2.58f,a-z0),0,true);
                if(z3>b)m.Box(new Vector3(bx+.03f,y+1.29f,Mid(b,z3)),new Vector3(.13f,2.58f,z3-b),0,true);
                float openingHeight=s.ExactDoorways?2.2f:2.32f;float lintel=2.58f-openingHeight; m.Box(new Vector3(bx+.03f,y+openingHeight+lintel*.5f,doorMid),new Vector3(.13f,lintel,clear),0,true);
                m.Box(new Vector3(mid,y+2.65f,zz),new Vector3(width+.38f,.14f,z3-z0+.22f),1,true);
                if(s.ExactDoorways)res.Doorways.Add(new RadtownDoorway(new Vector3(bx+.03f,y,doorMid),90,clear,openingHeight,"roof"));
                res.RoofAccess=Tag(res.Root,"Roof access | headhouse",new Vector3(bx+.55f,y+.022f,doorMid));
                res.StairRoute.Add(res.RoofAccess.localPosition);
                if(res.LootSockets.Count==0){
                    var t=Tag(res.Root,"Loot roof cache",new Vector3(bx+.73f,y+.04f,z2));
                    res.LootSockets.Add(new RadtownLootSocket(t,"roof/cache","Maintenance"));}
            }
        }
        // Assemble medium-scale strips once per level rather than spawning colliders or
        // renderers per module. The collision stream only contains structural geometry.
        sealed class FloorMesh
        {
            readonly Geometry visible=new Geometry(),physical=new Geometry();
            readonly List<CombineInstance>[] groups={new List<CombineInstance>(),new List<CombineInstance>(),new List<CombineInstance>(),new List<CombineInstance>()};
            readonly List<CombineInstance> hits=new List<CombineInstance>();
            readonly List<Mesh> scratch=new List<Mesh>();
            public void Box(Vector3 p,Vector3 scale,int slot,bool solid,Quaternion? rotation=null)
            {var q=rotation??Quaternion.identity;visible.Box(p,scale,q,slot);if(solid)physical.Box(p,scale,q,0);}
            public void Beam(Vector3 a,Vector3 b,float thick,int slot)
            {Vector3 dir=b-a;Box((a+b)*.5f,new Vector3(thick,thick,dir.magnitude),slot,false,Quaternion.LookRotation(dir));}
            public void Ramp(float x,float w,float z0,float z1,float y0,float y1)
            {
                Vector3 a=new Vector3(x-w*.5f,y0,z0),b=new Vector3(x-w*.5f,y1,z1),
                    c=new Vector3(x+w*.5f,y1,z1),d=new Vector3(x+w*.5f,y0,z0);
                if(z1<z0){var t=b;b=d;d=t;}
                var v=Vector3.up*.16f;physical.Face(a,b,c,d,0);physical.Face(d-v,c-v,b-v,a-v,0);
                physical.Face(a-v,b-v,b,a,0);physical.Face(b-v,c-v,c,b,0);
                physical.Face(c-v,d-v,d,c,0);physical.Face(d-v,a-v,a,d,0);
            }
            public void Module(RadtownModuleResult src,Matrix4x4 transform)
            {
                for(int s=0;s<Mathf.Min(4,src.RenderMesh.subMeshCount);s++)if(src.RenderMesh.GetIndexCount(s)>0)
                    groups[s].Add(new CombineInstance{mesh=src.RenderMesh,subMeshIndex=s,transform=transform});
                if(src.ColliderMesh&&src.ColliderMesh.vertexCount>0)
                    hits.Add(new CombineInstance{mesh=src.ColliderMesh,subMeshIndex=0,transform=transform});
            }
            Mesh Temp(Mesh m){scratch.Add(m);return m;}
            public void Commit(Transform parent,string label,RadtownBuildingMeshLifetime lease,Material[] mats)
            {
                var aux=Temp(visible.Mesh(label+" internal",4));
                for(int s=0;s<4;s++)if(aux.GetIndexCount(s)>0)groups[s].Add(new CombineInstance{mesh=aux,subMeshIndex=s,transform=Matrix4x4.identity});
                var collisionBase=Temp(physical.Mesh(label+" physical",1));
                if(collisionBase.vertexCount>0)hits.Add(new CombineInstance{mesh=collisionBase,transform=Matrix4x4.identity});
                var ordered=new List<CombineInstance>(4);var slotOrder=new List<int>(4);
                for(int s=0;s<4;s++)if(groups[s].Count>0){
                    var bySlot=Temp(new Mesh{name=label+" batch "+s,indexFormat=IndexFormat.UInt32});
                    bySlot.CombineMeshes(groups[s].ToArray(),true,true,false);
                    ordered.Add(new CombineInstance{mesh=bySlot,transform=Matrix4x4.identity});slotOrder.Add(s);}
                if(ordered.Count==0)return;
                Mesh view=new Mesh{name="Radtown "+label+" / visual",indexFormat=IndexFormat.UInt32};lease.Take(view);
                view.CombineMeshes(ordered.ToArray(),false,false,false);
                if(slotOrder.Count<4){
                    var triangles=new int[4][];
                    for(int i=0;i<slotOrder.Count;i++)triangles[slotOrder[i]]=view.GetTriangles(i);
                    view.subMeshCount=4;
                    for(int i=0;i<4;i++)view.SetTriangles(triangles[i]??Array.Empty<int>(),i,false);
                }
                view.RecalculateBounds();
                var go=Tag(parent,label,Vector3.zero).gameObject;go.AddComponent<MeshFilter>().sharedMesh=view;
                go.AddComponent<MeshRenderer>().sharedMaterials=mats;
                if(hits.Count>0){
                    var shape=new Mesh{name="Radtown "+label+" / structure",indexFormat=IndexFormat.UInt32};lease.Take(shape);
                    shape.CombineMeshes(hits.ToArray(),true,true,false);shape.RecalculateBounds();
                    go.AddComponent<MeshCollider>().sharedMesh=shape;go.AddComponent<SurfaceMaterialTag>().Material=RustSurface.Stone;}
            }
            public void Cleanup(){for(int i=0;i<scratch.Count;i++)Free(scratch[i]);}
        }
        sealed class Geometry
        {
            readonly List<Vector3> pos=new List<Vector3>(),norm=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();readonly List<Vector4> tang=new List<Vector4>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<int>[] idx={new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            readonly Vector3[] box=new Vector3[8];
            public void Box(Vector3 center,Vector3 size,Quaternion q,int s){
                for(int i=0;i<8;i++)box[i]=center+q*new Vector3((i%2-.5f)*size.x,((i>>1)%2-.5f)*size.y,((i>>2)%2-.5f)*size.z);
                Face(box[0],box[2],box[3],box[1],s);Face(box[4],box[5],box[7],box[6],s);
                Face(box[0],box[4],box[6],box[2],s);Face(box[1],box[3],box[7],box[5],s);
                Face(box[0],box[1],box[5],box[4],s);Face(box[2],box[6],box[7],box[3],s);}
            public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int s){
                var n=Vector3.Cross(b-a,c-a).normalized;var t=(b-a).normalized;
                int k=pos.Count; pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
                var tan=new Vector4(t.x,t.y,t.z,1);
                for(int i=0;i<4;i++){norm.Add(n);tang.Add(tan);Vector3 v=pos[k+i];
                    float dirt=.10f+.12f*(Mathf.Sin(v.x*.21f+v.z*.24f)*.5f+.5f);
                    byte g=(byte)Mathf.Lerp(217,246,Mathf.Clamp01(n.y*.4f+.58f));
                    colors.Add(new Color32(g,g,g,(byte)(dirt*255)));
                    uv.Add(new Vector2(Vector3.Dot(v,t),Vector3.Dot(v,Vector3.Cross(n,t))));}
                var ids=idx[s];ids.Add(k);ids.Add(k+1);ids.Add(k+2);ids.Add(k);ids.Add(k+2);ids.Add(k+3);}
            public Mesh Mesh(string name,int slots){
                var m=new Mesh{name=name,indexFormat=pos.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};
                m.SetVertices(pos);m.SetNormals(norm);m.SetUVs(0,uv);m.SetTangents(tang);m.SetColors(colors);
                m.subMeshCount=slots;for(int s=0;s<slots;s++)m.SetTriangles(idx[s],s,false);
                m.RecalculateBounds();return m;}
        }
    }
}
