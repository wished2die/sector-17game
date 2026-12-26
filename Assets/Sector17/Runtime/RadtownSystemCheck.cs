using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyRadtownSystem()
        {
            var suite=RadtownSystemCheck.VerifyFrames((ok,msg)=>Check(ok,"Radtown: "+msg));
            while(suite.MoveNext())yield return suite.Current;
        }
    }

    /// <summary>Exercises the actual production factories, owned mesh buffers and physical surfaces.</summary>
    public static class RadtownSystemCheck
    {
        static void Drop(Object o){if(!o)return;if(Application.isPlaying)Object.Destroy(o);else Object.DestroyImmediate(o);}
        static bool Fin(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static void Run(Action<bool,string> check,string name,Action a){try{a();}catch(Exception e){check(false,name+" exception: "+e);}}
        public static void Verify(Action<bool,string> check)
        {
            var suite=VerifyFrames(check);while(suite.MoveNext()){} // immediate editor/API use
        }
        public static IEnumerator VerifyFrames(Action<bool,string> check)
        {
            if(check==null)throw new ArgumentNullException(nameof(check));
            Run(check,"facades",()=>Facades(check));Run(check,"presets",()=>Presets(check));
            yield return null;
            foreach(var suite in new[]{Buildings(check),Compounds(check)}){
                while(true){bool running;try{running=suite.MoveNext();}catch(Exception e){check(false,"generator fixture exception: "+e);running=false;}
                    if(!running)break;yield return null;}
            }
        }

        static ulong Mix(ulong h,int i){unchecked{return (h^(uint)i)*1099511628211UL;}}
        static ulong Signature(Mesh m)
        {
            ulong h=14695981039346656037UL;
            foreach(var v in m.vertices){h=Mix(h,v.x.GetHashCode());h=Mix(h,v.y.GetHashCode());h=Mix(h,v.z.GetHashCode());}
            foreach(var uv in m.uv){h=Mix(h,uv.x.GetHashCode());h=Mix(h,uv.y.GetHashCode());}
            foreach(var n in m.normals){h=Mix(h,n.x.GetHashCode());h=Mix(h,n.y.GetHashCode());h=Mix(h,n.z.GetHashCode());}
            foreach(var k in m.colors32){h=Mix(h,k.r);h=Mix(h,k.g);h=Mix(h,k.b);h=Mix(h,k.a);}
            for(int i=0;i<m.subMeshCount;i++){h=Mix(h,i);foreach(var t in m.GetIndices(i))h=Mix(h,t);}
            return h;
        }
        static bool Streams(Mesh m)
        {
            var v=m.vertices;var uv=m.uv;var n=m.normals;var c=m.colors32;
            if(v.Length<24 || uv.Length!=v.Length||n.Length!=v.Length||c.Length!=v.Length)return false;
            byte lo=255,hi=0;float minU=uv[0].x,maxU=minU;
            for(int i=0;i<v.Length;i++){if(!Fin(v[i].x)||!Fin(v[i].y)||!Fin(v[i].z)||!Fin(uv[i].x)||!Fin(uv[i].y)||!Fin(n[i].sqrMagnitude)||Mathf.Abs(n[i].sqrMagnitude-1f)>.04f)return false;
                lo=Math.Min(lo,c[i].a);hi=Math.Max(hi,c[i].a);minU=Mathf.Min(minU,uv[i].x);maxU=Mathf.Max(maxU,uv[i].x);}
            return hi>lo && maxU-minU>.25f;
        }
        static bool Triangles(Mesh m)
        {
            var v=m.vertices;for(int s=0;s<m.subMeshCount;s++){if(m.GetTopology(s)!=MeshTopology.Triangles)return false;var ix=m.GetIndices(s);
                if(ix.Length%3!=0)return false;for(int i=0;i<ix.Length;i+=3){int a=ix[i],b=ix[i+1],c=ix[i+2];
                    if((uint)a>=(uint)v.Length||(uint)b>=(uint)v.Length||(uint)c>=(uint)v.Length||Vector3.Cross(v[b]-v[a],v[c]-v[a]).sqrMagnitude<1e-14f)return false;}}
            return true;
        }
        // Orthographic +Z ray/triangle XY barycentrics; ignores backface settings, renderers and other scene colliders.
        static bool ZBlocked(Mesh m,float x,float y)
        {
            var verts=m.vertices;var t=m.triangles;var p=new Vector2(x,y);
            for(int i=0;i<t.Length;i+=3){Vector2 a=verts[t[i]],b=verts[t[i+1]],c=verts[t[i+2]];
                float ab=(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);if(Mathf.Abs(ab)<1e-7f)continue;
                float u=((p.x-a.x)*(c.y-a.y)-(p.y-a.y)*(c.x-a.x))/ab;
                float v=((b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x))/ab;
                if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f)return true;}
            return false;
        }
        static void Facades(Action<bool,string> check)
        {
            var settings=new RadtownModuleSettings{Width=4.2f,Height=3.35f,WallThickness=.42f,Seed=175,Decay=.62f,Canopy=false,FireEscape=false,Utility=false,EdgeDamage=false};
            var states=new HashSet<ulong>();ulong baseSig=0;
            foreach(RadtownWindowState window in Enum.GetValues(typeof(RadtownWindowState))){
                settings.WindowState=window;settings.BalconyKind=RadtownBalconyKind.None;
                var r=RadtownModuleBuilder.BuildMesh(settings);
                try{var v=r.RenderMesh;var c=r.ColliderMesh;check(v.subMeshCount==4&&r.CollisionMesh==c,"four stable slots and shared collider alias, "+window);
                    check(Streams(v)&&Triangles(v)&&Triangles(c),"complete UV/normal/AO streams; non-degenerate triangles, "+window);
                    check(c.triangles.Length*2<v.triangles.Length&&c.vertexCount<v.vertexCount,"simpler structural collision, "+window);
                    var w=r.WindowOpening;bool open=w.width>.6f&&w.height>.6f;
                    for(int i=1;i<=3;i++)for(int j=1;j<=3;j++)open&=!ZBlocked(c,w.xMin+w.width*i/4,w.yMin+w.height*j/4);
                    bool jamb=ZBlocked(c,Mathf.Lerp(-settings.Width*.5f,w.xMin,.5f),w.center.y)&&ZBlocked(c,Mathf.Lerp(w.xMax,settings.Width*.5f,.5f),w.center.y);
                    check(open&&jamb&&ZBlocked(c,w.center.x,w.yMin*.5f),"nine clear aperture samples, two solid jambs and sill, "+window);
                    var sig=Signature(v);states.Add(sig);if(window==RadtownWindowState.Open)baseSig=sig;
                }finally{Drop(r.RenderMesh);Drop(r.ColliderMesh);}
            }
            check(states.Count==4,"intact, shards, boards and open produce different meshes");
            settings.WindowState=RadtownWindowState.Open;
            var verify=RadtownModuleBuilder.BuildMesh(settings);
            try{check(Signature(verify.RenderMesh)==baseSig,"repeated seed reproduces vertex streams and index buffers");}
            finally{Drop(verify.RenderMesh);Drop(verify.ColliderMesh);}
            settings.Decay=.05f;var clean=RadtownModuleBuilder.BuildMesh(settings);
            try{check(Signature(clean.RenderMesh)!=baseSig,"changing decay modifies the rendered streams");}
            finally{Drop(clean.RenderMesh);Drop(clean.ColliderMesh);}
            var balconies=new HashSet<ulong>();
            foreach(RadtownBalconyKind k in Enum.GetValues(typeof(RadtownBalconyKind))){
                settings.BalconyKind=k;settings.Decay=.62f;var r=RadtownModuleBuilder.BuildMesh(settings);
                try{balconies.Add(Signature(r.RenderMesh));check(Triangles(r.RenderMesh)&&Triangles(r.ColliderMesh),"valid "+k+" balcony topology");}
                finally{Drop(r.RenderMesh);Drop(r.ColliderMesh);}
            }
            check(balconies.Count==6,"six physically distinct facade silhouettes and variants");
        }
        static void Presets(Action<bool,string> check)
        {
            var signatures=new HashSet<string>();
            foreach(RadtownArchetype a in Enum.GetValues(typeof(RadtownArchetype))){
                var p=RadtownArchetypePreset.For(a);var counts=new int[4];int worn=0,newer=0;
                for(int seed=0;seed<256;seed++){counts[(int)p.WindowFor(seed,p.Decay)]++;if(p.WindowFor(seed,1)==RadtownWindowState.Intact)worn++;if(p.WindowFor(seed,0)==RadtownWindowState.Intact)newer++;}
                int distinct=0;foreach(int count in counts)if(count>0)distinct++;
                check(p.Archetype==a&&p.Floors(54)>=p.FloorMin&&p.Floors(54)<=p.FloorMax&&distinct>=3&&newer>worn,"seeded "+a+" architectural profile + decay distribution");
                signatures.Add(string.Join(",",counts));}
            check(signatures.Count==6,"all archetypes have differentiated window distributions");
        }

        static Transform T(Object o)=>o is GameObject go?go.transform:o is Component c?c.transform:null;
        static bool Hit(Collider[] cs,Vector3 start,Vector3 dir,float distance,out RaycastHit nearest)
        {
            nearest=default;bool hit=false;var ray=new Ray(start,dir);
            foreach(var c in cs){if(!c||!c.enabled||c.isTrigger||!c.gameObject.activeInHierarchy||!c.bounds.IntersectRay(ray,out float d)||d>distance)continue;
                if(c.Raycast(ray,out var h,distance)&&(!hit||h.distance<nearest.distance)){nearest=h;hit=true;}}
            return hit;
        }
        static bool Support(Collider[] cs,Vector3 at,float allowance=.38f)
        {
            return Hit(cs,at+Vector3.up*(allowance+.07f),Vector3.down,2*allowance+.14f,out var h)
                &&Mathf.Abs(h.point.y-at.y)<=allowance&&h.normal.y>=.60f;
        }
        static bool Clearance(Collider[] cs,Vector3 feet)
            =>!Hit(cs,feet+Vector3.up*.39f,Vector3.up,1.26f,out _);
        internal static void WalkRoute(Action<bool,string> check,RadtownBuildingResult result,Transform root,Collider[] cs,string label)
        {
            bool supports=true,head=true,pass=true;var route=result.StairRoute;int samples=0;string first="";
            for(int i=1;i<route.Count;i++){
                Vector3 a=root.TransformPoint(route[i-1]),b=root.TransformPoint(route[i]);int n=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.48f));
                for(int j=0;j<=n;j++){var foot=Vector3.Lerp(a,b,j/(float)n);bool on=Support(cs,foot),free=Clearance(cs,foot);
                    if((!on||!free)&&first.Length==0) first=" (first near "+root.InverseTransformPoint(foot).ToString("F2")+")";
                    supports&=on;head&=free;samples++;}
                var delta=b-a;if(delta.sqrMagnitude>.0001f)pass&=!Hit(cs,a+Vector3.up*.90f,delta.normalized,delta.magnitude,out _);
            }
            check(samples>=result.FloorCount*4&&supports&&head&&pass,label+" supported, unobstructed stair path and standing headroom"+first);
            bool landings=result.FloorLandings.Count>=result.FloorCount+1;
            foreach(var foot in result.FloorLandings)landings&=Support(cs,root.TransformPoint(foot));
            check(landings,label+" actual supporting surface at each floor landing and roof");
            var roof=T(result.RoofAccess);check(roof&&Support(cs,roof.position,.45f)&&Clearance(cs,roof.position),label+" traversable roof exit on solid floor");
            bool doors=result.Entrances.Count>0;
            foreach(var d in result.Entrances){var tr=T(d);if(!tr){doors=false;continue;}var ray=tr.forward;
                doors&=!Hit(cs,tr.position+Vector3.up*.90f-ray*.65f,ray,1.30f,out _)
                    &&!Hit(cs,tr.position+Vector3.up*1.55f-ray*.65f,ray,1.30f,out _);}
            check(doors,label+" door path clear at torso and head height");
        }
        static HashSet<string> LootKeys(RadtownBuildingResult r,Transform root)
        {
            var set=new HashSet<string>(StringComparer.Ordinal);foreach(var l in r.LootSockets){
                if(l.Marker&& !string.IsNullOrEmpty(l.Id)){var p=root.InverseTransformPoint(l.Marker.position);
                    set.Add(l.Id+"|"+l.Kind+"|"+Mathf.RoundToInt(p.x*100)+","+Mathf.RoundToInt(p.y*100)+","+Mathf.RoundToInt(p.z*100));}}
            return set;
        }
        static int HullMask(RadtownBuildingResult r,Transform root,Collider[] cs,float width,float depth,out string mask)
        {
            float y=root.InverseTransformPoint(T(r.RoofAccess).position).y;
            int count=0;var sb=new System.Text.StringBuilder(81);
            for(int iz=0;iz<9;iz++)for(int ix=0;ix<9;ix++){
                var foot=root.TransformPoint(new Vector3((ix-4)*width*.107f,y,(iz-4)*depth*.107f));
                var ok=Support(cs,foot,.5f);if(ok)count++;sb.Append(ok?'1':'0');}
            mask=sb.ToString();return count;
        }
        static IEnumerator Buildings(Action<bool,string> check)
        {
            var mats=RadtownMaterialGenerator.GetMaterials();
            var palette=RadtownMaterialGenerator.GetMaterials();bool shared=mats!=null&&palette!=null&&mats.Length==4&&palette.Length==4;
            if(shared)for(int slot=0;slot<4;slot++)shared&=mats[slot]&&mats[slot]==palette[slot]&&mats[slot].shader&&mats[slot].shader.name!="Hidden/InternalErrorShader";
            check(shared,"four live shared non-error materials are reused between buildings");
            var silhouettes=new HashSet<string>();var shapes=new[]{RadtownFootprint.L,RadtownFootprint.U,RadtownFootprint.T};
            var floors=new[]{2,5,9};HashSet<string> reference=null;
            for(int i=0;i<4;i++){var ix=i==3?0:i;var s=new RadtownBuildingSettings{Width=28f,Depth=23f,Floors=floors[ix],Seed=8765,Decay=.56f,Shape=shapes[ix],Kind=RadtownBuildingKind.Residential};
                var holder=new GameObject("QA building "+i);try{
                    var r=RadtownBuildingGenerator.Build(holder.transform,s,mats);var root=T(r.Root);var cs=root.GetComponentsInChildren<Collider>();
                    var label=shapes[ix]+" "+floors[ix]+" floors";Physics.SyncTransforms();
                    var keys=LootKeys(r,root);if(i==3){check(reference!=null&&reference.SetEquals(keys),"repeated building seed: same loot IDs, types, centimetre coordinates");continue;}
                    if(i==0)reference=keys;
                    check(r.FloorCount==floors[ix]&&keys.Count==r.LootSockets.Count&&keys.Count>0,label+" floors and unique loot socket keys");
                    WalkRoute(check,r,root,cs,label);
                    var y=HullMask(r,root,cs,s.Width,s.Depth,out var mask);check(y>10&&y<81,label+" actual mixed roof floor and open footprint samples");silhouettes.Add(mask);
                    int vertices=0,triangles=0,draws=0;foreach(var f in root.GetComponentsInChildren<MeshFilter>()){var mesh=f.sharedMesh;if(!mesh)continue;vertices+=mesh.vertexCount;draws+=mesh.subMeshCount;
                        for(int k=0;k<mesh.subMeshCount;k++)triangles+=(int)(mesh.GetIndexCount(k)/3);}
                    check(vertices>50&&triangles>40&&vertices<80000+140000*r.FloorCount&&draws<100+95*r.FloorCount&&cs.Length<220+90*r.FloorCount,
                        label+" bounded geometry: "+vertices+" vertices, "+draws+" draw slots, "+cs.Length+" colliders");
                }finally{holder.SetActive(false);Drop(holder);}yield return null;}
            check(silhouettes.Count==3,"L, U, T footprints are geometrically distinct, not labels");
        }
        static IEnumerator Compounds(Action<bool,string> check)
        {
            var names=new HashSet<string>();
            var seen=new Dictionary<RadtownComplexKind,string>();var sequence=new List<RadtownComplexKind>();foreach(RadtownComplexKind type in Enum.GetValues(typeof(RadtownComplexKind)))sequence.Add(type);sequence.Add(RadtownComplexKind.Factory);
            foreach(RadtownComplexKind k in sequence){
                var holder=new GameObject("QA compound "+k);try{
                    var r=RadtownComplexGenerator.Build(holder.transform,k,15053,new Vector2(108,96));var root=T(r.Root);
                    check(root&&r.Buildings.Count>0&&r.ApproachLocal.Count>0&&r.LootMarkers.Count>0,"authored buildings, loot, arrival points: "+k);
                    var keys=new HashSet<string>(StringComparer.Ordinal);
                    foreach(var l in r.LootMarkers){var tr=T(l);if(tr)keys.Add(tr.name);}
                    check(keys.Count>0&&r.LocalBounds.size.x>10f&&r.LocalBounds.size.z>10f,"nonempty marker keys and spatial extent: "+k);
                    string signature="";foreach(var b in r.Buildings)signature+=b.FloorCount+":"+Mathf.RoundToInt(b.LocalBounds.size.x)+":"+Mathf.RoundToInt(b.LocalBounds.size.z)+",";
                    names.Add(signature);var positions=new List<string>();foreach(var l in r.LootMarkers){var tr=T(l);if(!tr)continue;var p=root.InverseTransformPoint(tr.position);positions.Add(tr.name+"|"+Mathf.RoundToInt(p.x*100)+","+Mathf.RoundToInt(p.y*100)+","+Mathf.RoundToInt(p.z*100));}
                    positions.Sort(StringComparer.Ordinal);signature+=";"+string.Join(";",positions);
                    if(seen.TryGetValue(k,out var original))check(original==signature,"identical compound seed reproduces buildings and loot marker keys/locations");else seen.Add(k,signature);
                }finally{holder.SetActive(false);Drop(holder);}yield return null;}
            check(names.Count==4,"four complex types produce different arrangements and scales");
            // A crate callback may fail after several real building meshes already
            // belong to the incomplete site. Verify transactional cleanup at the
            // actual factory entrypoint, not by manually destroying its children.
            var failed=new GameObject("QA intentionally aborted compound");
            var meshes=new HashSet<Mesh>();
            var forced=new InvalidOperationException("FIX15 injected crate failure");bool thrown=false;
            try{
                try{
                    RadtownComplexGenerator.Build(failed.transform,RadtownComplexKind.Factory,15053,new Vector2(70,70),
                        null,(parent,pos,key,salt)=>{
                            foreach(var mf in failed.GetComponentsInChildren<MeshFilter>(true))
                                if(mf.sharedMesh&&mf.sharedMesh.name.StartsWith("Radtown ",StringComparison.Ordinal))meshes.Add(mf.sharedMesh);
                            throw forced;
                        });
                }catch(InvalidOperationException ex){thrown=object.ReferenceEquals(ex,forced);}
                bool inactive=true;
                foreach(Transform child in failed.transform)if(child.gameObject.activeSelf)inactive=false;
                check(thrown&&meshes.Count>0&&inactive,"FIX15 actual failed compound releases its root instead of leaving active partial construction");
                int frame=Time.frameCount;yield return null;yield return null;
                if(!Application.isPlaying||Time.frameCount!=frame){
                    bool released=true;foreach(var m in meshes)if(m)released=false;
                    check(failed.transform.childCount==0&&released,"FIX15 aborted compound's owned Unity meshes are destroyed");
                }
            }finally{Drop(failed);}
        }
    }
}
