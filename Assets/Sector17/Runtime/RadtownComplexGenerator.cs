using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Sector17
{
    public enum RadtownComplexKind { Microdistrict, Factory, Military, Railway }

    public sealed class RadtownComplexResult
    {
        public Transform Root;
        public Bounds LocalBounds;
        public readonly List<RadtownBuildingResult> Buildings=new List<RadtownBuildingResult>();
        // Typed authored hooks are distinct from the real persistent inventory nodes below.
        public readonly List<Transform> ReservedContentMarkers=new List<Transform>();
        public readonly List<Transform> LootMarkers=new List<Transform>();
        public readonly List<Vector3> ApproachLocal=new List<Vector3>();
    }

    // Center, Size, Gate and Contains live in the original 48-metre chunk's local XZ frame.
    // No GameObject is created by planning. Capture the accepted plan once in the chunk cache,
    // use exactly that rectangle for woodland exclusion/RT entries, then materialise on stream-in.
    internal struct RadtownAnnexPlan
    {
        public Vector2 Center,Size,Gate; public float BaseY;public RadtownComplexKind Kind;
        public int Seed;public string Key;
        public bool Contains(Vector2 cellLocal,float margin=0f)
        { var d=cellLocal-Center;return Mathf.Abs(d.x)<=Size.x*.5f+margin&&Mathf.Abs(d.y)<=Size.y*.5f+margin; }
    }

    public static class RadtownComplexGenerator
    {
        static readonly Vector3 R=Vector3.right,U=Vector3.up,F=Vector3.forward;
        static uint Mix(int s,int x,int z,int salt){
            unchecked{uint a=(uint)s ^ (uint)x*0x85ebca6bu ^ (uint)z*0xc2b2ae35u ^ (uint)salt*0x27d4eb2du;
                a^=a>>16;a*=0x7feb352du;a^=a>>15;a*=0x846ca68bu;return a^(a>>16);}
        }
        static float N(int seed,int i,int salt)=>(Mix(seed,i,0,salt)&0xffffff)/16777216f;
        internal static string Label(RadtownComplexKind k){switch(k){case RadtownComplexKind.Factory:return "Промышленный двор";case RadtownComplexKind.Military:return "Тыловые склады";case RadtownComplexKind.Railway:return "Вагоноремонтное депо";default:return "Заброшенный микрорайон";}}
        static Transform Child(Transform p,string name,Vector3 position){var t=new GameObject(name).transform;t.SetParent(p,false);t.localPosition=position;return t;}
        static Vector3 Point(Vector2 p,float h)=>new Vector3(p.x,h,p.y);
        static Vector2 Flat(Vector3 p)=>new Vector2(p.x,p.z);
        static RadtownBuildingKind Family(RadtownArchetype a){switch(a){case RadtownArchetype.Factory:return RadtownBuildingKind.Industrial;case RadtownArchetype.Railway:return RadtownBuildingKind.Depot;case RadtownArchetype.Military:return RadtownBuildingKind.Military;case RadtownArchetype.Administration:return RadtownBuildingKind.Administrative;default:return RadtownBuildingKind.Residential;}}
        static int Storeys(RadtownArchetype a,int seed){switch(a){case RadtownArchetype.Residential5:return 5;case RadtownArchetype.Residential9:return 9;case RadtownArchetype.Administration:return 2+(int)(Mix(seed,8,7,9)%3u);default:return a==RadtownArchetype.Factory&&N(seed,3,111)>.7f?2:1;}}
        static RadtownFootprint Footprint(float w,float d,int seed,RadtownArchetype a){
            if(w<13.2f||d<13.2f)return RadtownFootprint.Rectangle;
            int k=(int)(Mix(seed,9,13,7)%6u);if(a==RadtownArchetype.Railway||a==RadtownArchetype.Military)return k<4?RadtownFootprint.Rectangle:RadtownFootprint.L;
            if(k==0&&w>=18&&d>=19)return RadtownFootprint.Courtyard;
            if(k==1&&w>=17)return RadtownFootprint.U;if(k==2&&d>=16)return RadtownFootprint.T;
            return k==3||k==4?RadtownFootprint.L:RadtownFootprint.Rectangle;
        }
        static RadtownBuildingResult House(Transform host,RadtownArchetype arche,float w,float d,int seed,Material[] materials){
            var s=new RadtownBuildingSettings{Seed=seed,Width=w,Depth=d,Floors=Storeys(arche,seed),Decay=Mathf.Lerp(.26f,.80f,N(seed,11,333)),
                Shape=Footprint(w,d,seed,arche),Kind=Family(arche),Archetype=arche,OverheadBridge=w>=19&&d>=18&&N(seed,2,43)>.57f};
            return RadtownBuildingGenerator.Build(host,s,materials);
        }
        // Existing urban lots keep their persistent addresses, rotations, crate keys and directory markers.
        // Narrow lots, shops, known quest entrances and rubble retain their old bespoke generation.
        internal static bool IsRadtownLot(UrbanLot lot,int worldSeed){
            if(lot.Kind==UrbanBuildingKind.Rubble||lot.Dungeon||lot.Size.x<12||lot.Size.y<12)return false;
            int roll=(int)(Mix(worldSeed,lot.City,lot.Id,lot.Style)%100u);
            return roll<(lot.Kind==UrbanBuildingKind.PanelTower?40:lot.Kind==UrbanBuildingKind.Workshop?46:23);
        }
        internal static bool TryBuildUrbanLot(Transform building,UrbanLot lot,int worldSeed,IndustrialArt art,out Vector3 contents){
            contents=Vector3.zero;if(!building||!IsRadtownLot(lot,worldSeed))return false;
            uint h=Mix(worldSeed,lot.City,lot.Id,lot.Style);
            RadtownArchetype arche;
            switch(lot.Kind){
                case UrbanBuildingKind.PanelTower:arche=(lot.Floors>=7||(h&0x400)!=0)?RadtownArchetype.Residential9:RadtownArchetype.Residential5;break;
                case UrbanBuildingKind.Apartment:case UrbanBuildingKind.RowHouse:arche=RadtownArchetype.Residential5;break;
                case UrbanBuildingKind.Office:case UrbanBuildingKind.School:arche=RadtownArchetype.Administration;break;
                case UrbanBuildingKind.Workshop:arche=((h>>10)%5u)==0?RadtownArchetype.Railway:RadtownArchetype.Factory;break;
                default:arche=((h>>12)&3)==0?RadtownArchetype.Military:RadtownArchetype.Administration;break;
            }
            var b=House(building,arche,lot.Size.x-.40f,lot.Size.y-.40f,unchecked((int)h),RadtownMaterialGenerator.GetMaterials());
            if(b==null||!b.Root)return false;
            Transform target=null;float low=float.MaxValue;
            if(b.LootSockets!=null)foreach(var s in b.LootSockets){if(!s.Marker)continue;var pt=building.InverseTransformPoint(s.Marker.position);
                if(pt.y<low){low=pt.y;target=s.Marker;}}
            contents=target?building.InverseTransformPoint(target.position):new Vector3(0,.1f,-lot.Size.y*.5f+2.7f);return true;
        }

        static bool KindFor(SketchPlace place,out RadtownComplexKind kind){
            switch(place){case SketchPlace.Power:kind=RadtownComplexKind.Factory;return true;
                case SketchPlace.Station:case SketchPlace.Halt:kind=RadtownComplexKind.Railway;return true;
                case SketchPlace.Refuge:kind=RadtownComplexKind.Military;return true;
                case SketchPlace.Village:kind=RadtownComplexKind.Microdistrict;return true;
                default:kind=default;return false;}
        }
        // Retain every original preferred cell, in its original order, before searching farther.
        // The caller accepts exactly one fully surveyed parcel for this site and persists its cell key.
        internal const int AnnexSearchRadius=36;
        const int AnnexTownEdge=19;
        static IEnumerable<Vector2Int> SurveyRing(Vector2Int center,int ring,int count,int seed,int salt)
        {
            int edge=2*ring, perimeter=8*ring, n=Mathf.Min(perimeter,count);
            uint spin=Mix(seed,center.x,center.y,ring*79+salt);
            int origin=(int)(spin%(uint)perimeter),direction=(spin&512u)==0?1:-1;
            for(int j=0;j<n;j++)
            {
                int t=(origin+direction*(j*perimeter/n)+perimeter)%perimeter,side=t/edge,step=t%edge;
                Vector2Int delta=side==0?new Vector2Int(-ring+step,-ring):side==1?new Vector2Int(ring,-ring+step):
                    side==2?new Vector2Int(ring-step,ring):new Vector2Int(-ring,ring-step);
                yield return center+delta;
            }
        }
        internal static IEnumerable<Vector2Int> AnnexCandidates(SketchPoint site,int seed,SketchPoint[] regionSites=null)
        {
            if(!KindFor(site.Place,out var k))yield break;
            bool village=k==RadtownComplexKind.Microdistrict; int x=village?6:1,z=village?4:1;
            int first=(int)(Mix(seed,site.Cell.x,site.Cell.y,287)%4u);
            var seen=new HashSet<Vector2Int>();
            for(int n=0;n<2;n++)
            {
                int d=(first+2*n)%4;var v=site.Cell+
                    (d==0?new Vector2Int(x,0):d==1?new Vector2Int(0,z):d==2?new Vector2Int(-x,0):new Vector2Int(0,-z));
                if(seen.Add(v))yield return v;
            }
            for(int ring=village?3:1;ring<=6;ring++)
                foreach(var c in SurveyRing(site.Cell,ring,12,seed,917))if(seen.Add(c))yield return c;

            // Sample all directions first: a wet, reserved or steep peninsula will not stall
            // startup on thousands of adjacent unusable cells before reaching the next dry valley.
            for(int ring=2;ring<=AnnexSearchRadius;ring+=2)
                foreach(var c in SurveyRing(site.Cell,ring,32,seed,1649))if(seen.Add(c))yield return c;

            var towns=new List<Vector2Int>(3);
            if(regionSites!=null)
            {
                foreach(var p in regionSites)if(SketchSites.IsCity(p.Place))towns.Add(p.Cell);
                towns.Sort((a,b)=>{
                    int compare=(a-site.Cell).sqrMagnitude.CompareTo((b-site.Cell).sqrMagnitude);
                    if(compare!=0)return compare;compare=a.x.CompareTo(b.x);return compare!=0?compare:a.y.CompareTo(b.y);
                });
            }
            // An inaccessible home site has a reserved search fallback, not a reserved parcel:
            // first inspect nearby city outskirts, still through the SAME full lot/terrain tests.
            // Every anchor comes from this generated world's site plan, never reference-map pixels.
            foreach(var town in towns)
                for(int ring=5;ring<=AnnexTownEdge;ring+=2)
                    foreach(var c in SurveyRing(town,ring,16,seed,2393+(int)k*379))
                        if(c!=site.Cell&&seen.Add(c))yield return c;

            // Last resort: exhaustive Chebyshev rings, no skipped orientations or random redrawing.
            for(int ring=1;ring<=AnnexSearchRadius;ring++)
                foreach(var c in SurveyRing(site.Cell,ring,8*ring,seed,1987))if(seen.Add(c))yield return c;
            foreach(var town in towns)
                for(int ring=3;ring<=AnnexTownEdge;ring++)
                    foreach(var c in SurveyRing(town,ring,8*ring,seed,2131+(int)k*283))
                        if(c!=site.Cell&&seen.Add(c))yield return c;
        }
        // Candidate ownership hint only; the accepted survey/cache, never this query, drives spawning.
        internal static bool TryAnnexSite(SketchPoint[] points,Vector2Int cell,int seed,out SketchPoint site)
        {
            if(points!=null)foreach(var p in points) {
                if(!KindFor(p.Place,out _)||p.Cell==cell)continue;
                var d=cell-p.Cell;
                if(Mathf.Abs(d.x)<=AnnexSearchRadius&&Mathf.Abs(d.y)<=AnnexSearchRadius){site=p;return true;}
            }
            site=default;return false;
        }
        internal static bool TryPlanAnnex(SketchPoint site,Vector2Int cell,int worldSeed,Func<Vector2,bool> allowed,Func<Vector2,float> localHeight,out RadtownAnnexPlan plan){
            plan=default;if(cell==site.Cell||allowed==null||localHeight==null||!KindFor(site.Place,out var kind))return false;
            int seed=unchecked((int)Mix(worldSeed,cell.x,cell.y,6124+(int)kind));var h=localHeight;
            float w=kind==RadtownComplexKind.Railway?40:38;
            // Each candidate is wholly inside its streamed chunk. Check full parcel and entrance,
            // not only the building center; fail closed on water/roads/rails/steep ground.
            for(int j=0;j<3;j++){
                float sx=w-j*3,sz=37-j*2;
                var c=new Vector2(24+(N(seed,j,66)-.5f)*(j==0?2:7),24+(N(seed,j,67)-.5f)*(j==0?2:6));
                float lo=float.MaxValue,hi=float.MinValue;bool ok=true;var previous=new float[7];float last=0;
                for(int iz=0;iz<=6&&ok;iz++)for(int ix=0;ix<=6;ix++){
                    var q=c+new Vector2((ix/6f-.5f)*(sx+1.6f),(iz/6f-.5f)*(sz+1.6f));
                    if(!allowed(q)){ok=false;break;}float y=h(q);if(float.IsNaN(y)||float.IsInfinity(y)){ok=false;break;}lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
                    if(hi-lo>3.25f||(ix>0&&Mathf.Abs(y-last)>1.12f)||(iz>0&&Mathf.Abs(y-previous[ix])>1.12f)){ok=false;break;}last=y;previous[ix]=y;}
                var gate=c-new Vector2(0,sz*.5f+1.15f);if(!ok||!allowed(gate))continue;
                plan=new RadtownAnnexPlan{Center=c,Size=new Vector2(sx,sz),BaseY=h(c),Gate=gate,Kind=kind,Seed=seed,
                    Key="radtown-v4/"+kind+"/"+cell.x+"_"+cell.y};return true;
            }return false;
        }
        internal static RadtownComplexResult BuildPlannedAnnex(Transform district,RadtownAnnexPlan plan,Func<Vector2,float> localHeight,Action<Transform,Vector3,string,int> placeCrate){
            var anchor=Child(district,"RT V4 • "+Label(plan.Kind),Point(plan.Center,plan.BaseY));
            Func<Vector2,float> relative=q=>localHeight!=null?localHeight(q+plan.Center)-plan.BaseY:0f;
            return BuildCore(anchor,plan.Kind,plan.Seed,plan.Size,relative,placeCrate,plan.Key);
        }
        internal static bool TryBuildDistrictParcel(Transform district,SketchPoint site,Vector2Int cell,int worldSeed,Func<Vector2,bool> allowed,Func<Vector2,float> localHeight,Action<Transform,Vector3,string,int> placeCrate){
            if(!TryPlanAnnex(site,cell,worldSeed,allowed,localHeight,out var p))return false;BuildPlannedAnnex(district,p,localHeight,placeCrate);return true;
        }
        public static RadtownComplexResult Build(Transform parent,RadtownComplexKind kind,int seed,Vector2 size,Func<Vector2,float> localHeight=null,Action<Transform,Vector3,string,int> placeCrate=null){
            if(!parent)throw new ArgumentNullException(nameof(parent));
            if(size.x<29||size.y<29||size.x>160||size.y>160)throw new ArgumentOutOfRangeException(nameof(size),"Yard dimensions must be 29..160 metres.");
            return BuildCore(Child(parent,"RT V4 • "+Label(kind),Vector3.zero),kind,seed,size,localHeight??(q=>0f),placeCrate,"radtown-v4/standalone/"+kind+"/"+seed);
        }


        static RadtownComplexResult BuildCore(Transform root,RadtownComplexKind kind,int seed,Vector2 size,Func<Vector2,float> h,Action<Transform,Vector3,string,int> placeCrate,string prefix)
        {
            try{return BuildCoreContents(root,kind,seed,size,h,placeCrate,prefix);}
            catch{
                // Failed streamed generation must not leave partial geometry or its
                // per-building native mesh leases alive at a world address.
                if(root){root.gameObject.SetActive(false);RadtownBuildingGenerator.Free(root.gameObject);}
                throw;
            }
        }
        static RadtownComplexResult BuildCoreContents(Transform root,RadtownComplexKind kind,int seed,Vector2 size,Func<Vector2,float> h,Action<Transform,Vector3,string,int> placeCrate,string prefix)
        {
            var result=new RadtownComplexResult{Root=root};var materials=RadtownMaterialGenerator.GetMaterials();
            var mesh=new YardMesh();float w=size.x,d=size.y,front=-d*.5f+.9f,back=d*.5f-.95f,left=-w*.5f+1,right=w*.5f-1;
            float streetZ=-d*.292f;var gate=new Vector2(0,front);float H(Vector2 p)=>h(p);
            Vector3 Surface(Vector2 p,float lift=0)=>Point(p,H(p)+lift);
            int hash=unchecked((int)Mix(seed,71,6,(int)kind));float jitter=N(hash,4,0)-.5f;
            void Way(Vector2 p){result.ApproachLocal.Add(Surface(p,.075f));}
            void Road(Vector2 a,Vector2 b,float width){
                Vector2 line=b-a;if(line.sqrMagnitude<.02f)return;var side=new Vector2(-line.y,line.x).normalized*(width*.5f);
                int n=Mathf.Clamp(Mathf.CeilToInt(line.magnitude/2.95f),1,60);
                for(int j=0;j<n;j++){Vector2 s=Vector2.Lerp(a,b,j/(float)n),e=Vector2.Lerp(a,b,(j+1)/(float)n);
                    var p=Surface(s-side,.042f);var q=Surface(s+side,.042f);var r=Surface(e-side,.042f);var t=Surface(e+side,.042f);
                    mesh.Walk(p,q,r,t); // continuous collision; draw little joints, not physical cracks.
                    if(j>0){var seam=Surface(s,.060f);mesh.Rod(seam-new Vector3(side.x,0,side.y)*.95f,seam+new Vector3(side.x,0,side.y)*.95f,.010f,1,4,159);}
                    if((j+seed)%4==0){var c=Surface(s+side*.35f,.064f);
                        mesh.Rod(c,c+new Vector3(side.x*.36f,0,side.y*.36f)+new Vector3(line.x,0,line.y).normalized*.41f,.013f,1,3,118);}}
            }
            void Pad(Vector2 c,float bw,float bd,float top){
                Vector2[] q={c+new Vector2(-bw,-bd)*.5f,c+new Vector2(bw,-bd)*.5f,c+new Vector2(bw,bd)*.5f,c+new Vector2(-bw,bd)*.5f};
                for(int j=0;j<4;j++){var a=q[j];var b=q[(j+1)%4];mesh.Q(Point(b,Mathf.Min(top-.12f,H(b)-.13f)),Point(a,Mathf.Min(top-.12f,H(a)-.13f)),Point(b,top),Point(a,top),0,100,.88f);}
                mesh.Walk(Point(q[0],top),Point(q[1],top),Point(q[3],top),Point(q[2],top),142);
            }
            RadtownBuildingResult PlaceHouse(int ix,Vector2 c,Vector2 wh,RadtownArchetype arche,float yaw){
                float top=H(c);for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
                    top=Mathf.Max(top,H(c+new Vector2(i*wh.x*.51f,j*wh.y*.51f)));top+=.12f;
                Pad(c,wh.x+.55f,wh.y+.55f,top);var host=Child(root,"Секция "+(ix+1)+" • "+arche,Point(c,top+.011f));host.localRotation=Quaternion.Euler(0,yaw,0);
                var b=House(host,arche,wh.x,wh.y,unchecked((int)Mix(seed,ix,19,707)),materials);
                if(b==null||!b.Root)return null;result.Buildings.Add(b);
                var e=b.Entrances!=null&&b.Entrances.Count>0&&b.Entrances[0]?root.InverseTransformPoint(b.Entrances[0].position):Point(c-new Vector2(0,wh.y*.5f),top);
                // Public gate → transverse street → measured doorway of this exact section.
                // Keep a 2.4m structural ramp in the clear strip; don't block it with farm or yard props.
                var entry=Flat(e);var mouth=new Vector2(entry.x,ix==2?entry.y-2.6f:streetZ);var near=entry-new Vector2(0,.15f);
                if(ix==2)Road(new Vector2(0,mouth.y),mouth,2.4f);
                var line=near-mouth;var side=new Vector2(1.25f,0);
                if(line.sqrMagnitude>.04f){mesh.Walk(Surface(mouth-side,.067f),Surface(mouth+side,.067f),Point(near-side,top+.026f),Point(near+side,top+.026f),168);}
                // A separate truck-height loading platform beside, never in front of, the public entrance.
                if(ix==0 && (arche==RadtownArchetype.Factory||arche==RadtownArchetype.Military||arche==RadtownArchetype.Railway)){
                    float lx=c.x-wh.x*.5f+.45f,rx=c.x+wh.x*.5f-.45f;
                    int dir=entry.x-lx>rx-entry.x?-1:1;
                    float far=dir<0?lx:rx,span=Mathf.Abs(far-entry.x)-1.65f;
                    float startX=entry.x+dir*1.65f,cz=c.y-wh.y*.5f-.79f,half=.60f;
                    if(span>=3.55f && cz-half>streetZ+2.10f){
                        float run=Mathf.Min(3.75f,span*.59f),deckWidth=Mathf.Min(3.25f,span-run);
                        float joint=startX+dir*run,outer=joint+dir*deckWidth;
                        Vector2 toeA=new Vector2(startX,cz-half),toeB=new Vector2(startX,cz+half);
                        float ya=H(toeA),yb=H(toeB),deckMid=(joint+outer)*.5f,y=H(new Vector2(deckMid,cz))+.94f;
                        if(y-Mathf.Min(ya,yb)<run*.48f && y-Mathf.Max(ya,yb)>.20f){
                            mesh.Box(new Vector3(deckMid,y-.12f,cz),new Vector3(deckWidth,.24f,half*2),0,Quaternion.identity,168,.62f,true);
                            mesh.Walk(Surface(toeA,.056f),Surface(toeB,.056f),new Vector3(joint,y,cz-half),new Vector3(joint,y,cz+half),164);
                            for(int qi=0;qi<2;qi++){
                                float post=Mathf.Lerp(joint,outer,qi==0?.19f:.81f),baseY=H(new Vector2(post,cz));
                                mesh.Box(new Vector3(post,(baseY+y-.24f)*.5f,cz),new Vector3(.26f,Mathf.Max(.08f,y-.24f-baseY),.77f),0,Quaternion.identity,128,.71f);
                                mesh.Box(new Vector3(post,y-.13f,cz-half-.027f),new Vector3(.36f,.15f,.06f),1,Quaternion.identity,131,.66f);
                            }
                        }
                    }
                }
                Way(mouth);result.ApproachLocal.Add(Point(near,top+.046f));return b;
            }
            // A straight service lane is usable when the side lots stream independently. Dramatic
            // multi-wing buildings are composed by the architecture generator, not by overlapping boxes.
            Road(gate,new Vector2(0,back-2.1f),kind==RadtownComplexKind.Microdistrict?3.5f:4.15f);
            Road(new Vector2(left+1,streetZ),new Vector2(right-1,streetZ),4.15f);Way(gate);Way(new Vector2(0,streetZ));
            RadtownArchetype primary,secondary;
            switch(kind){
                case RadtownComplexKind.Factory:primary=RadtownArchetype.Factory;secondary=N(seed,2,9)<.52f?RadtownArchetype.Administration:RadtownArchetype.Factory;break;
                case RadtownComplexKind.Military:primary=RadtownArchetype.Military;secondary=N(seed,2,11)<.55f?RadtownArchetype.Military:RadtownArchetype.Administration;break;
                case RadtownComplexKind.Railway:primary=RadtownArchetype.Railway;secondary=N(seed,2,13)<.58f?RadtownArchetype.Factory:RadtownArchetype.Railway;break;
                default:primary=N(seed,2,15)<.53f?RadtownArchetype.Residential9:RadtownArchetype.Residential5;secondary=N(seed,2,17)<.66f?RadtownArchetype.Residential5:RadtownArchetype.Administration;break;
            }
            int mirror=(hash&1)==0?1:-1;float roomX=Mathf.Min(28,w*.371f),roomZ=Mathf.Min(32,d*(kind==RadtownComplexKind.Railway?.52f:.475f));
            PlaceHouse(0,new Vector2(-mirror*w*.255f,d*(.07f+.025f*jitter)),new Vector2(roomX,roomZ),primary,0);
            PlaceHouse(1,new Vector2(mirror*w*.253f,d*(.065f-.038f*jitter)),new Vector2(Mathf.Min(25,w*(.327f+.025f*N(hash,12,17))),Mathf.Min(27,d*(.385f+.046f*N(hash,3,11)))),secondary,0);
            // The optional third wing belongs to genuinely large regions only (not the 48m streamed cells).
            if(w>=68&&d>=62){var c=new Vector2(mirror*w*.26f,d*.336f);PlaceHouse(2,c,new Vector2(Mathf.Min(22,w*.29f),Mathf.Min(15,d*.17f)),RadtownArchetype.Administration,0);}
            void Fence(Vector2 from,Vector2 to,bool wire){
                var delta=to-from;int steps=Mathf.Max(1,Mathf.RoundToInt(delta.magnitude/4f));var nn=delta.normalized;var tangent=new Vector3(nn.x,0,nn.y);
                var outward=Vector3.Cross(U,tangent);float yaw=Mathf.Atan2(tangent.x,tangent.z)*Mathf.Rad2Deg-90;var rot=Quaternion.Euler(0,yaw,0);
                for(int i=0;i<steps;i++){
                    Vector2 sa=from+delta*(i/(float)steps),sb=from+delta*((i+1)/(float)steps);var mid=(sa+sb)*.5f;
                    float low=Mathf.Min(H(sa),H(sb))-.075f,high=Mathf.Max(H(sa),H(sb))+(kind==RadtownComplexKind.Military?2.45f:1.9f);
                    var ctr=Point(mid,(low+high)*.5f);float width=(sb-sa).magnitude;
                    mesh.Box(ctr,new Vector3(width-.085f,high-low,.145f),0,rot,137,.64f,true);
                    mesh.Box(Point(mid,high-.09f),new Vector3(width-.055f,.16f,.22f),0,rot,175,.40f);
                    mesh.Box(Point(sa,low+.23f),new Vector3(.42f,.48f,.64f),0,rot,111,.80f);
                    mesh.Box(Point(sa,(high+low)*.5f),new Vector3(.22f,high-low+.21f,.31f),0,rot,159,.38f);
                    // Individual cast diamonds read as a Soviet PO-2 panel even at a glancing camera angle.
                    for(int j=0;j<3;j++){var face=Point(mid,high-.81f)+tangent*((j-1)*width*.295f)+outward*.082f;
                        Vector3 u=tangent*width*.115f,v=U*.24f,peak=face+outward*.066f;
                        mesh.FanDiamond(face,u,v,peak,0);}
                    if(wire){var p=Point(sa,high+.19f);var q=Point(sb,high+.19f);
                        mesh.Rod(p,q,.017f,1,4,115);mesh.Rod(p+U*.20f,q+U*.20f,.016f,1,4,129);
                        mesh.Rod(Point(sa,high-.07f),p+U*.29f,.031f,1,4,130);
                        for(int j=1;j<=4;j++){var f=Vector3.Lerp(p,q,j*.21f);mesh.Rod(f-tangent*.082f-U*.075f,f+tangent*.082f+U*.085f,.014f,1,3,140);}}}
            }
            bool compound=kind!=RadtownComplexKind.Microdistrict;float gateHalf=compound?3.35f:3.85f;
            if(compound){Fence(new Vector2(left,front),new Vector2(-gateHalf,front),true);Fence(new Vector2(gateHalf,front),new Vector2(right,front),true);
                Fence(new Vector2(right,front),new Vector2(right,back),kind==RadtownComplexKind.Military);
                Fence(new Vector2(left,back),new Vector2(left,front),kind==RadtownComplexKind.Military);Fence(new Vector2(right,back),new Vector2(left,back),false);}
            else{Fence(new Vector2(left,back),new Vector2(left,back-d*.28f),false);Fence(new Vector2(right,back),new Vector2(right-w*.28f,back),false);}
            if(compound){
                // Content hook behind the booth's closed service door, not a playable card reader or extra crate.
                var service=new Vector2(-mirror*5.25f,front+1.43f);
                result.ReservedContentMarkers.Add(Child(root,"Reserved | KeycardPuzzle | service-booth/inside-closed-door",Point(service,H(service)+.07f)));
            }
            YardProps(mesh,kind,seed,size,H,mirror);
            // A uniform marker/callback interface for gameplay. Markers stay in the scene even if the
            // underlying saved crate is empty, so a streamer never invents a second loot position.
            void Socket(Transform parent,Vector3 local,string socketType,string suffix,int mix){
                var t=Child(parent,"Loot | "+socketType+" | "+suffix,local);result.LootMarkers.Add(t);
                if(placeCrate!=null)placeCrate(parent,local,prefix+"/"+suffix,unchecked((int)Mix(seed,mix,977,5)));
            }
            for(int bi=0;bi<result.Buildings.Count;bi++){
                var house=result.Buildings[bi];if(house.LootSockets==null||house.LootSockets.Count==0)continue;
                int ground=-1,roof=-1;float gy=float.MaxValue,ry=float.MinValue;
                for(int j=0;j<house.LootSockets.Count;j++){var socket=house.LootSockets[j];if(!socket.Marker)continue;
                    float y=house.Root.InverseTransformPoint(socket.Marker.position).y;
                    if(y<gy){ground=j;gy=y;}if(y>ry){roof=j;ry=y;}}
                void Bind(int idx,int ord){if(idx<0)return;var s=house.LootSockets[idx];var label=string.IsNullOrEmpty(s.Kind)?"room":s.Kind;
                    string role=label=="Supply"?"MilitaryCrate":label=="Maintenance"?"RoofCache":"WoodCrate";
                    Socket(s.Marker,Vector3.zero,label+" | "+role,"section-"+bi+"/"+(string.IsNullOrEmpty(s.Id)?"s"+idx:s.Id),59+bi*9+ord);}
                // Keep actual saved crate positions and keys. Reserve a real roof spot beside the
                // stair headhouse, out of the doorway, when normal room sockets would otherwise win.
                if(bi==0 && house.RoofAccess)
                    result.ReservedContentMarkers.Add(Child(house.RoofAccess,"Reserved | RoofCache | section-0/roof",new Vector3(.18f,.018f,2.1f)));
                Bind(ground,0);if(bi==0&&roof!=ground&&ry>gy+2&&house.RoofAccess)Bind(roof,1);
            }
            Vector2 roadside=new Vector2(mirror*(w*.24f),front+1.6f);
            Socket(root,Surface(roadside,.045f),kind==RadtownComplexKind.Military?"military-supply | MilitaryCrate":"roadside-drum | RedBarrel","roadside",221);
            var meshBounds=mesh.Finish(root,materials);result.LocalBounds=meshBounds;
            foreach(var house in result.Buildings){if(!house.Root)continue;var bounds=house.LocalBounds;
                for(int k=0;k<8;k++){Vector3 q=bounds.center+Vector3.Scale(bounds.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1));
                    var b=result.LocalBounds;b.Encapsulate(root.InverseTransformPoint(house.Root.TransformPoint(q)));result.LocalBounds=b;}}
            return result;
        }


        static void YardProps(YardMesh mesh,RadtownComplexKind kind,int seed,Vector2 size,Func<Vector2,float> h,int mirror)
        {
            float w=size.x,d=size.y,front=-d*.5f+.9f,back=d*.5f-1.10f,side=w*.5f-1.0f;var id=Quaternion.identity;
            Vector3 At(float x,float z,float y=0)=>new Vector3(x,h(new Vector2(x,z))+y,z);
            void Box(Vector3 p,float x,float y,float z,int m,byte light=171)=>mesh.Box(p,new Vector3(x,y,z),m,id,light,.52f);
            void Pole(float x,float z,float tall){
                var p=At(x,z);mesh.Radial(p,p+U*tall,.119f,.079f,0,7,160,.59f);
                Box(p+U*(tall-.47f),1.44f,.14f,.15f,1);
                for(int j=-1;j<=1;j++){var a=p+U*(tall-.32f)+R*(j*.51f);mesh.Radial(a,a+U*.16f,.068f,.093f,0,6,193,.25f);}
            }
            void Lattice(Vector3 p){
                // Silhouette only: a low-poly abandoned yard tower, emitted into the shared mesh.
                Vector3 Corner(int ring,int k){
                    float rad=ring==0?.78f:ring==1?.59f:ring==2?.39f:.22f;
                    float y=ring==0?0:ring==1?3.15f:ring==2?6.0f:8.25f;
                    return p+U*y+R*((k==0||k==3)?-rad:rad)+F*((k<2)?-rad:rad);
                }
                for(int r=0;r<3;r++)for(int k=0;k<4;k++){
                    var a=Corner(r,k);var b=Corner(r+1,k);var next=Corner(r+1,(k+1)%4);
                    mesh.Rod(a,b,.055f,1,5,158);mesh.Rod(b,next,.038f,1,4,138);
                    mesh.Rod(a,next,.030f,1,4,155);
                }
                Box(p+U*8.15f,2.68f,.13f,.19f,1,174);
                for(int k=-1;k<=1;k+=2){var tip=p+U*8.18f+R*k*1.13f;
                    mesh.Rod(tip,p+U*7.42f,.047f,1,4,143);mesh.Radial(tip,tip+U*.21f,.085f,.11f,0,6,197,.21f);}
            }
            void Bench(Vector3 p,float len){
                for(int j=-1;j<=1;j+=2)Box(p+R*(len*.34f*j)+U*.24f,.22f,.48f,.46f,0);
                for(int j=-1;j<=1;j++)Box(p+U*.50f+F*(j*.14f),len,.067f,.125f,2,179);
                Box(p+U*.82f+F*.22f,len,.22f,.07f,2);}
            void Tanks(Vector3 p,float length,float rad,int count){
                for(int n=0;n<count;n++){var a=p+R*(n*(2*rad+.24f));var b=a+F*length;
                    mesh.Radial(a,b,rad,rad,1,12,164,.69f);mesh.Radial(a-F*.14f,a,rad*.81f,rad,1,12,128,.75f);mesh.Radial(b,b+F*.14f,rad,rad*.81f,1,12,145,.65f);
                    for(int j=0;j<3;j++){var q=Vector3.Lerp(a,b,.12f+j*.38f);mesh.Radial(q,q+F*.07f,rad+.032f,rad+.032f,1,12,123,.71f);if(j!=1)Box(q-U*(rad+.26f),rad*1.35f,.48f,.31f,0);}
                    var cap=Vector3.Lerp(a,b,.37f)+U*rad;mesh.Radial(cap,cap+U*.13f,.20f,.22f,1,8,190,.43f);}
            }
            void CratePallet(Vector3 p){for(int j=-1;j<=1;j++)Box(p+F*(j*.29f)+U*.078f,1.22f,.14f,.13f,2);
                for(int j=0;j<6;j++)Box(p+R*((j-2.5f)*.21f)+U*.18f,.155f,.068f,.88f,2,190);}
            void Barrel(Vector3 p){mesh.Radial(p,p+U*.91f,.278f,.278f,1,12,161,.68f);
                mesh.Radial(p+U*.19f,p+U*.225f,.29f,.29f,1,12,125,.65f);mesh.Radial(p+U*.69f,p+U*.727f,.29f,.29f,1,12,139,.55f);}
            // The roadside socket is beside these dressing pieces, not inside them.
            var rs=At(mirror*(w*.24f),front+1.6f);Barrel(rs+R*.94f);if((seed&1)==0)Barrel(rs+R*1.55f+F*.24f);
            Pole(-side+.55f,back-.3f,7.1f);Pole(side-.55f,back-.3f,7.1f);
            var pa=At(-side+.55f,back-.3f,6.93f);var pb=At(side-.55f,back-.3f,6.93f);
            void Sag(Vector3 a,Vector3 b){var prior=a;for(int i=1;i<=6;i++){float t=i/6f;
                var next=Vector3.Lerp(a,b,t)-U*(.56f*Mathf.Sin(t*Mathf.PI));mesh.Rod(prior,next,.018f,1,4,125);prior=next;}}
            bool lattice=kind==RadtownComplexKind.Factory||kind==RadtownComplexKind.Railway;
            var mast=At(side*.43f,back-2.02f);if(lattice)Lattice(mast);
            for(int j=-1;j<=1;j+=2){var a=pa+R*(j*.49f);var b=pb+R*(j*.49f);
                if(!lattice){Sag(a,b);continue;}var tip=mast+U*8.39f+R*(j*1.13f);Sag(a,tip);Sag(tip,b);}
            if(kind==RadtownComplexKind.Microdistrict){
                Bench(At(-side+2.25f,front+1.21f),2.08f);Bench(At(side-2.48f,front+1.41f),2.24f);
                var drying=At(mirror*(side-2.15f),back-1.55f);for(int i=0;i<2;i++){var pt=drying-R*i*2.15f;mesh.Rod(pt,pt+U*2.04f,.043f,1,5,148);mesh.Rod(pt-F*.62f+U*1.96f,pt+F*.62f+U*1.96f,.035f,1,5,154);}
                for(int j=-1;j<=1;j++){var p=drying+U*1.94f+F*j*.39f;mesh.Rod(p,p-R*2.15f,.012f,1,3,121);}
                var frame=At(0,back-2.16f);for(int j=-1;j<=1;j+=2){var p=frame+R*j*1.34f;mesh.Rod(p-F*.61f,p+U*2.17f,.051f,1,6,152);mesh.Rod(p+F*.61f,p+U*2.17f,.051f,1,6,141);}
                mesh.Rod(frame-R*1.38f+U*2.16f,frame+R*1.38f+U*2.16f,.057f,1,7,168);var seat=frame+U*.52f;
                Box(seat,.63f,.08f,.27f,2);for(int j=-1;j<=1;j+=2)mesh.Rod(seat+R*j*.26f,frame+U*2.12f+R*j*.32f,.016f,1,4,128);
            }else{
                // Small closed service booth is on the apron OUTSIDE the clear gate. Its front
                // window faces arrivals; the shut rear door is not part of any walkable route.
                var booth=At(-mirror*5.25f,front+1.43f);
                mesh.Box(booth+U*.10f,new Vector3(1.63f,.20f,1.44f),0,id,155,.70f,true);
                mesh.Box(booth+U*.61f,new Vector3(1.54f,.91f,1.32f),0,id,150,.54f,true);
                for(int sx=-1;sx<=1;sx+=2)for(int sz=-1;sz<=1;sz+=2)
                    Box(booth+R*sx*.71f+F*sz*.61f+U*1.52f,.095f,.95f,.095f,1,139);
                Box(booth+U*1.52f-F*.612f,1.29f,.83f,.029f,3,200);
                for(int k=-1;k<=1;k+=2)Box(booth+R*(k*.72f)+U*1.52f,.028f,.82f,1.10f,3,199);
                Box(booth+U*1.05f+F*.624f,1.45f,1.88f,.075f,2,146);
                Box(booth+U*.99f+F*.675f,.79f,1.67f,.065f,1,165);
                Box(booth+.29f*R+U*1.0f+F*.723f,.12f,.034f,.046f,1,179);
                Box(booth+U*2.07f,1.83f,.16f,1.63f,1,154);
                // Failed-open boom leans away from gate: no invisible wall across the public approach.
                var pp=At(3.43f,front+.10f);Box(pp+U*.35f,.57f,.70f,.51f,0);var axis=pp+U*.79f;
                mesh.Rod(axis,axis+U*2.9f+R*.68f,.074f,1,6,182);
                CratePallet(At(-mirror*(side-1.9f),front+1.65f));CratePallet(At(-mirror*(side-3.4f),front+1.65f));
                if(kind==RadtownComplexKind.Factory){
                    Tanks(At(-mirror*(side-2.3f),back-3.9f,1.19f),2.85f,.73f,2);
                    var p=At(mirror*(side-2.24f),back-1.61f);mesh.Radial(p,p+U*1.24f,.85f,.79f,0,12,171,.72f);
                    mesh.Radial(p+U*1.24f,p+U*8.34f,.52f,.28f,1,12,150,.61f);mesh.Radial(p+U*8.15f,p+U*8.41f,.34f,.32f,1,12,118,.57f);
                    // Raised heating main follows the rear service strip; human-clear headroom beneath.
                    Vector3 last=default;for(int j=0;j<5;j++){float x=Mathf.Lerp(-side+2.2f,side-2.2f,j*.25f);var o=At(x,back-1f);var a=o+U*3.35f;
                        Box(o+U*1.48f,.28f,2.96f,.34f,0);Box(a-U*.27f,.41f,.21f,1.23f,1);
                        if(j>0){mesh.Rod(last,a,.176f,1,9,167);mesh.Rod(last+F*.48f,a+F*.48f,.11f,1,8,157);var coupling=Vector3.Lerp(last,a,.60f);mesh.Rod(coupling,coupling+R*.092f,.203f,1,9,120);}last=a;}
                }else if(kind==RadtownComplexKind.Military){
                    // Weathered maintenance/watch post; all ornament, no combat or targeting behaviour.
                    var t=At(mirror*(side-2f),back-1.9f);float deck=3.85f;
                    for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){var leg=t+R*(i*.87f)+F*(j*.78f);Box(leg+U*deck*.5f,.14f,deck,.14f,1);
                        mesh.Rod(leg+U*.61f,leg-R*i*1.74f+U*(deck-.21f),.044f,1,5,125);}
                    Box(t+U*deck,2.29f,.16f,2.16f,2);Box(t+U*(deck+1.9f),2.48f,.14f,2.39f,1);
                    for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)Box(t+R*i*.97f+F*j*.88f+U*(deck+.9f),.075f,1.8f,.075f,1);
                    Box(t+U*(deck+.39f)+F*.94f,2.06f,.78f,.11f,2);Box(t+U*(deck+.39f)-R*1.02f,.11f,.78f,1.88f,2);
                    var lamp=t+U*(deck+1.77f)-F*1.2f;mesh.Rod(lamp,lamp-F*.24f,.143f,1,8,141);mesh.Radial(lamp-F*.24f,lamp-F*.249f,.12f,.12f,3,8,210,.05f);
                    Tanks(At(-mirror*(side-1.55f),back-3.8f,1),2.67f,.55f,1);
                }else{
                    // Disused servicing siding INSIDE the lot, never replacing operating rail geometry.
                    float railX=mirror*(side-1.22f),z0=front+1.25f,z1=back-1.05f;
                    int count=Mathf.Max(6,Mathf.FloorToInt((z1-z0)/1.12f));for(int i=0;i<count;i++){float z=Mathf.Lerp(z0,z1,i/(float)(count-1));Box(At(railX,z,.071f),1.97f,.11f,.22f,2,131);}
                    for(int i=-1;i<=1;i+=2){var a=At(railX+i*.64f,z0,.17f);for(int j=1;j<=8;j++){var b=At(railX+i*.64f,Mathf.Lerp(z0,z1,j/8f),.17f);mesh.Rod(a,b,.055f,1,6,152);a=b;}}
                    var stop=At(railX,z1-1f);Box(stop+U*.58f,1.89f,.21f,.31f,2);for(int j=-1;j<=1;j+=2)mesh.Rod(stop+R*.65f*j+F*.60f,stop+R*.65f*j+U*.64f,.09f,1,5,173);
                    var t=At(-mirror*(side-1.85f),back-1.73f);for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)mesh.Rod(t+R*i*.75f+F*j*.75f,t+U*3.12f+R*i*.63f+F*j*.63f,.083f,1,6,143);
                    mesh.Radial(t+U*3.05f,t+U*3.57f,.78f,1.06f,1,13,163,.58f);mesh.Radial(t+U*3.57f,t+U*5.13f,1.06f,1.06f,1,13,143,.67f);mesh.Radial(t+U*5.13f,t+U*5.52f,1.12f,.09f,1,13,170,.40f);
                }
            }
        }


        // One independent indexed buffer per finish, never one GameObject per panel or pipe.
        // On completion each populated buffer becomes a submesh of a single renderer; collision
        // is baked from plain foundations/panels only, not from wires, broken props or fine cracks.
        sealed class YardMesh
        {
            sealed class Part
            {
                public readonly List<Vector3> P=new List<Vector3>(),N=new List<Vector3>();
                public readonly List<Color32> C=new List<Color32>();public readonly List<Vector2> UV=new List<Vector2>();public readonly List<int> I=new List<int>();
                public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool quad,byte shade,float dirt){
                    Vector3 n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<.0000001f)return;n.Normalize();
                    int start=P.Count;float floor=Mathf.Min(a.y,Mathf.Min(b.y,Mathf.Min(c.y,quad?d.y:c.y)));
                    void V(Vector3 p,int j){P.Add(p);N.Add(n);UV.Add(new Vector2(p.x+p.z*.29f,p.y+p.z*.71f));
                        float exposure=(Mathf.Abs(n.y)<.69f&&p.y<=floor+.016f)?.82f:1f;
                        byte value=(byte)Mathf.Clamp(Mathf.RoundToInt(shade*exposure),0,255);float soil=Mathf.Clamp01(dirt+((p.y<=floor+.016f&&n.y<.60f)?.16f:0));
                        C.Add(new Color32(value,value,value,(byte)Mathf.RoundToInt(soil*255f)));}
                    V(a,0);V(b,1);V(c,2);I.Add(start);I.Add(start+1);I.Add(start+2);
                    if(quad){V(d,3);I.Add(start+1);I.Add(start+3);I.Add(start+2);}
                }
                public Mesh Bake(string name){var m=new Mesh{name=name};
                    try{if(P.Count>65534)m.indexFormat=IndexFormat.UInt32;
                        m.SetVertices(P);m.SetNormals(N);m.SetUVs(0,UV);m.SetColors(C);m.SetTriangles(I,0);m.RecalculateBounds();m.RecalculateTangents();return m;}
                    catch{Release(m);throw;}}
            }
            readonly Part[] parts={new Part(),new Part(),new Part(),new Part()};
            readonly List<Vector3> cv=new List<Vector3>();readonly List<int> ci=new List<int>();
            void CQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){int k=cv.Count;cv.Add(a);cv.Add(b);cv.Add(c);cv.Add(d);ci.Add(k);ci.Add(k+1);ci.Add(k+2);ci.Add(k+1);ci.Add(k+3);ci.Add(k+2);}
            public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat,byte shade,float dirt)=>parts[mat].Face(a,b,c,d,true,shade,dirt);
            void T(Vector3 a,Vector3 b,Vector3 c,int mat,byte shade,float dirt)=>parts[mat].Face(a,b,c,c,false,shade,dirt);
            public void Walk(Vector3 a,Vector3 b,Vector3 c,Vector3 d,byte shade=160){
                if(Vector3.Cross(b-a,c-a).y<0){Vector3 t=b;b=c;c=t;}Q(a,b,c,d,0,shade,.60f);CQuad(a,b,c,d);
            }
            public void Box(Vector3 p,Vector3 size,int mat,Quaternion rot,byte shade,float dirt,bool solid=false){
                Vector3 x=rot*R*(size.x*.5f),y=rot*U*(size.y*.5f),z=rot*F*(size.z*.5f);
                void Side(Vector3 normal,Vector3 a,Vector3 b){var q=p+normal;
                    var aa=q-a-b;var bb=q+a-b;var cc=q-a+b;var dd=q+a+b;Q(aa,bb,cc,dd,mat,shade,dirt);if(solid)CQuad(aa,bb,cc,dd);}
                Side(x,y,z);Side(-x,z,y);Side(y,z,x);Side(-y,x,z);Side(z,x,y);Side(-z,y,x);
            }
            public void FanDiamond(Vector3 face,Vector3 h,Vector3 v,Vector3 peak,int mat){
                T(face-h,face+v,peak,mat,194,.37f);T(face+v,face+h,peak,mat,177,.48f);T(face+h,face-v,peak,mat,138,.70f);T(face-v,face-h,peak,mat,153,.61f);
            }
            public void Rod(Vector3 a,Vector3 b,float r,int mat,int count,byte shade)=>Radial(a,b,r,r,mat,count,shade,.56f);
            public void Radial(Vector3 a,Vector3 b,float ra,float rb,int mat,int count,byte shade,float dirt){
                var delta=b-a;if(delta.sqrMagnitude<.000001f)return;var axis=delta.normalized;
                var x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?R:U).normalized;var y=Vector3.Cross(axis,x);
                var prior=x;for(int i=1;i<=count;i++){float angle=i*(Mathf.PI*2/count);var next=x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
                    Q(a+prior*ra,a+next*ra,b+prior*rb,b+next*rb,mat,shade,dirt);
                    T(a,a+next*ra,a+prior*ra,mat,shade,dirt);T(b,b+prior*rb,b+next*rb,mat,shade,dirt);prior=next;}
            }
            static void Release(Object o){if(!o)return;if(Application.isPlaying)Object.Destroy(o);else Object.DestroyImmediate(o);}
            public Bounds Finish(Transform root,Material[] materials){
                var node=Child(root,"RT | combined yard • pavement / cast panels / service plant",Vector3.zero).gameObject;
                var own=node.AddComponent<RadtownYardMeshOwner>();var temp=new List<Mesh>();var ci2=new List<CombineInstance>();
                try{
                    var used=new List<Material>();for(int i=0;i<4;i++){if(parts[i].P.Count==0)continue;var m=parts[i].Bake("RT yard buffer "+i);temp.Add(m);
                        ci2.Add(new CombineInstance{mesh=m,subMeshIndex=0,transform=Matrix4x4.identity});used.Add(materials[i]);}
                    // Register ownership before Unity calls that may throw.
                    var all=own.Rendered=new Mesh{name="Radtown | one combined courtyard"};int n=0;foreach(var p in parts)n+=p.P.Count;if(n>65534)all.indexFormat=IndexFormat.UInt32;
                    all.CombineMeshes(ci2.ToArray(),false,false);all.RecalculateBounds();
                    node.AddComponent<MeshFilter>().sharedMesh=all;var mr=node.AddComponent<MeshRenderer>();mr.sharedMaterials=used.ToArray();mr.shadowCastingMode=ShadowCastingMode.On;
                    if(ci.Count>0){var c=own.Collision=new Mesh{name="Radtown | structural walk surfaces & fence"};if(cv.Count>65534)c.indexFormat=IndexFormat.UInt32;c.SetVertices(cv);c.SetTriangles(ci,0);c.RecalculateBounds();
                        var solid=Child(node.transform,"RT | simplified site colliders",Vector3.zero).gameObject;solid.layer=8;solid.AddComponent<MeshCollider>().sharedMesh=c;}
                    return all.bounds;
                }finally{foreach(var m in temp)Release(m);}
            }
        }
    }

    // Runtime scene/stream ownership: releases generated mesh allocations when a streamed chunk unloads.
    internal sealed class RadtownYardMeshOwner:MonoBehaviour
    {
        internal Mesh Rendered,Collision;
        void OnDestroy(){if(Application.isPlaying){if(Rendered)Destroy(Rendered);if(Collision)Destroy(Collision);}
            else{if(Rendered)DestroyImmediate(Rendered);if(Collision)DestroyImmediate(Collision);}}
    }
}
