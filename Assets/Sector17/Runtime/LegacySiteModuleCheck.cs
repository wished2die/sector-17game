using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using System.IO;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string LegacyModuleProof="Legacy Site modules: ";
        const int LegacyModuleSolidMask=1<<8;
        static readonly float[] ModuleProbeU={-.498f,-.41f,-.21f,0,.16f,.37f,.498f};
        static readonly float[] ModuleProbeV={-.498f,-.23f,.23f,.498f};
        static string Fmt(float f)=>f.ToString("R",CultureInfo.InvariantCulture);
        static string Fmt(Vector3 p)=>Fmt(p.x)+"/"+Fmt(p.y)+"/"+Fmt(p.z);
        static string Fmt(Quaternion p)=>Fmt(p.x)+"/"+Fmt(p.y)+"/"+Fmt(p.z)+"/"+Fmt(p.w);
        static string ModulePath(Transform root,Transform node)
        {
            var list=new List<int>();for(var p=node;p&&p!=root;p=p.parent)list.Add(p.GetSiblingIndex());
            list.Reverse();return string.Join(".",list);
        }
        static string TransformModuleKey(Transform root,Transform t)=>ModulePath(root,t)+"|"+t.name+"|"+
            Fmt(t.localPosition)+"|"+Fmt(t.localRotation)+"|"+Fmt(t.localScale)+"|"+t.gameObject.layer+"|"+t.gameObject.activeSelf;
        static string ModuleColliderKey(Transform root,Collider c)
        {
            string s=TransformModuleKey(root,c.transform)+"|"+c.GetType().Name+"|"+c.enabled+"|"+c.isTrigger+"|"+c.gameObject.layer;
            if(c is BoxCollider b)s+="|"+Fmt(b.center)+"|"+Fmt(b.size);
            else if(c is CapsuleCollider cap)s+="|"+Fmt(cap.center)+"|"+Fmt(cap.radius)+"|"+Fmt(cap.height)+"|"+cap.direction;
            else if(c is SphereCollider sphere)s+="|"+Fmt(sphere.center)+"|"+Fmt(sphere.radius);
            else if(c is MeshCollider m)s+="|"+m.convex+"|"+(m.sharedMesh?m.sharedMesh.name+"|"+m.sharedMesh.vertexCount+"|"+m.sharedMesh.GetIndexCount(0):"null");
            return s;
        }
        static string[] ModuleColliderSnapshot(Transform root)=>root.GetComponentsInChildren<Collider>(true)
            .Select(c=>ModuleColliderKey(root,c)).OrderBy(v=>v,StringComparer.Ordinal).ToArray();
        static string[] ModuleInteractionSnapshot(Transform root)=>root.GetComponentsInChildren<Interaction>(true)
            .Select(i=>TransformModuleKey(root,i.transform)+"|"+i.Kind+"|"+i.Key+"|"+i.Variant+"|"+i.Label+"|"+i.Item+"|"+i.Code+"|"+Fmt(i.Hold))
            .OrderBy(v=>v,StringComparer.Ordinal).ToArray();
        static string[] ModuleAudioSnapshot(Transform root)
        {
            var keys=new List<string>();
            foreach(var a in root.GetComponentsInChildren<BuildingInteriorAudio>(true))
            {
                string key=TransformModuleKey(root,a.transform)+"|box audio|"+a.Wooden+"|"+a.Metallic;
                foreach(var p in new[]{new Vector3(0,1.2f,0),new Vector3(1,1.2f,1),new Vector3(8,1.5f,-5)})
                    key+="|"+Fmt(a.Coverage(root.TransformPoint(p)));
                keys.Add(key);
            }
            foreach(var a in root.GetComponentsInChildren<SurfaceMaterialTag>(true))
                keys.Add(TransformModuleKey(root,a.transform)+"|surface audio|"+a.Material);
            foreach(var a in root.GetComponentsInChildren<PropAudioBinder>(true))
                keys.Add(TransformModuleKey(root,a.transform)+"|prop audio|"+a.Kind+"|"+a.Powered);
            return keys.OrderBy(v=>v,StringComparer.Ordinal).ToArray();
        }
        static string[] ModuleHierarchySnapshot(Transform root)=>root.GetComponentsInChildren<Transform>(true).Where(t=>t!=root)
            .Select(t=>TransformModuleKey(root,t)).OrderBy(v=>v,StringComparer.Ordinal).ToArray();

        // Compare physical local values rather than round-trip formatted quaternion strings.
        // Keep the entire node inventory, exact node/shape/type/tag state, and a 20 micrometre
        // spatial tolerance (well below existing 1.5mm ray tolerances) to allow Unity's
        // float round trips at different fixture world origins; q and -q represent the same
        // rotation. Any real mismatch remains a rejection, with paths and values logged.
        static bool ModuleNear(float a,float b)=>Mathf.Abs(a-b)<=.00002f;
        static bool ModuleNear(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<=.00002f*.00002f;
        static bool ModuleSameRotation(Quaternion a,Quaternion b)
        {
            float x=a.x-b.x,y=a.y-b.y,z=a.z-b.z,w=a.w-b.w;
            float xx=a.x+b.x,yy=a.y+b.y,zz=a.z+b.z,ww=a.w+b.w;
            return Mathf.Min(x*x+y*y+z*z+w*w,xx*xx+yy*yy+zz*zz+ww*ww)<=.000002f*.000002f;
        }
        static bool ModuleSameTransform(Transform a,Transform b,bool root=false)
        {
            return a.name==b.name&&a.gameObject.layer==b.gameObject.layer&&a.gameObject.activeSelf==b.gameObject.activeSelf&&
                (root||ModuleNear(a.localPosition,b.localPosition))&&ModuleNear(a.localScale,b.localScale)&&
                ModuleSameRotation(a.localRotation,b.localRotation);
        }
        static bool ModuleSameMesh(Mesh a,Mesh b)
        {
            if(a==b)return true;
            if(!a||!b||a.name!=b.name||a.vertexCount!=b.vertexCount||a.subMeshCount!=b.subMeshCount||
                !a.isReadable||!b.isReadable)return false;
            var av=a.vertices;var bv=b.vertices;
            for(int i=0;i<av.Length;i++)if(!ModuleNear(av[i],bv[i]))return false;
            for(int i=0;i<a.subMeshCount;i++)
                if(a.GetTopology(i)!=b.GetTopology(i)||!a.GetIndices(i).SequenceEqual(b.GetIndices(i)))return false;
            return true;
        }
        static bool ModuleSameCenter(Transform t,Vector3 a,Vector3 b,ref float maxError,ref float maxAllowance,ref int rounded)
        {
            // Unity auto-fits new Capsule/Box colliders to float world renderer bounds
            // and then inverts that transform. A local error on a thin rotated pipe can
            // look large in normalized coordinates but physically is only a single float
            // world-position ULP. Compare the actual physical vector without subtracting
            // two rounded world points. Two ULPs cover the two independent world fits;
            // this bound is never above 1mm even at the world map extremes.
            var p=t.position;
            float magnitude=Mathf.Max(1f,Mathf.Max(Mathf.Abs(p.x),Mathf.Max(Mathf.Abs(p.y),Mathf.Abs(p.z))));
            float ulp=Mathf.Pow(2f,Mathf.Floor(Mathf.Log(magnitude,2f))-23f);
            float allowance=Mathf.Min(.001f,Mathf.Max(.00002f,2*ulp));
            float error=t.TransformVector(a-b).magnitude;
            maxError=Mathf.Max(maxError,error);maxAllowance=Mathf.Max(maxAllowance,allowance);
            if(!ModuleNear(a,b))rounded++;
            return error<=allowance;
        }
        static bool ModuleSameCollider(Collider a,Collider b,ref float maxCenterError,ref float maxCenterAllowance,ref int rounded)
        {
            if(a.GetType()!=b.GetType()||a.enabled!=b.enabled||a.isTrigger!=b.isTrigger||
                a.gameObject.layer!=b.gameObject.layer||a.sharedMaterial!=b.sharedMaterial||
                !ModuleNear(a.contactOffset,b.contactOffset))return false;
            if(a is BoxCollider ab&&b is BoxCollider bb)return ModuleSameCenter(a.transform,ab.center,bb.center,ref maxCenterError,ref maxCenterAllowance,ref rounded)&&ModuleNear(ab.size,bb.size);
            if(a is CapsuleCollider ac&&b is CapsuleCollider bc)return ModuleSameCenter(a.transform,ac.center,bc.center,ref maxCenterError,ref maxCenterAllowance,ref rounded)&&
                ModuleNear(ac.radius,bc.radius)&&ModuleNear(ac.height,bc.height)&&ac.direction==bc.direction;
            if(a is SphereCollider asp&&b is SphereCollider bsp)return ModuleSameCenter(a.transform,asp.center,bsp.center,ref maxCenterError,ref maxCenterAllowance,ref rounded)&&ModuleNear(asp.radius,bsp.radius);
            if(a is MeshCollider am&&b is MeshCollider bm)return am.convex==bm.convex&&am.cookingOptions==bm.cookingOptions&&
                ModuleSameMesh(am.sharedMesh,bm.sharedMesh);
            // Do not silently skip a future collider type that this audit cannot verify.
            return false;
        }
        static void ModuleDifference(string label,string name,string[] live,string[] baseline)
        {
            Debug.Log(label+name+" raw inventories live="+live.Length+" original="+baseline.Length);
            foreach(var key in live.Except(baseline,StringComparer.Ordinal).Take(6))Debug.Log(label+name+" live only: "+key);
            foreach(var key in baseline.Except(live,StringComparer.Ordinal).Take(6))Debug.Log(label+name+" original only: "+key);
        }
        static bool ModuleSameHierarchyAndColliders(Transform actual,Transform baseline,string label)
        {
            var a=actual.GetComponentsInChildren<Transform>(true).ToDictionary(t=>ModulePath(actual,t));
            var b=baseline.GetComponentsInChildren<Transform>(true).ToDictionary(t=>ModulePath(baseline,t));
            bool equalNodes=a.Count==b.Count;
            foreach(var pair in a)
            {
                if(!b.TryGetValue(pair.Key,out var old)||!ModuleSameTransform(pair.Value,old))
                {
                    if(equalNodes)Debug.Log(label+"first differing node path="+pair.Key+" live="+TransformModuleKey(actual,pair.Value)+
                        " original="+(old?TransformModuleKey(baseline,old):"<missing>"));
                    equalNodes=false;
                }
            }
            string ColliderPath(Transform root,Collider c)=>ModulePath(root,c.transform)+"|"+c.GetType().FullName;
            var ca=actual.GetComponentsInChildren<Collider>(true).GroupBy(c=>ColliderPath(actual,c)).ToDictionary(g=>g.Key,g=>g.ToArray());
            var cb=baseline.GetComponentsInChildren<Collider>(true).GroupBy(c=>ColliderPath(baseline,c)).ToDictionary(g=>g.Key,g=>g.ToArray());
            bool equalShapes=ca.Count==cb.Count;
            float maxCenterError=0,maxCenterAllowance=0;int roundedCenters=0;
            foreach(var pair in ca)
            {
                if(!cb.TryGetValue(pair.Key,out var old)||old.Length!=pair.Value.Length)
                {
                    if(equalShapes)Debug.Log(label+"first differing collider inventory="+pair.Key);
                    equalShapes=false;continue;
                }
                for(int i=0;i<old.Length;i++)
                {
                    if(ModuleSameCollider(pair.Value[i],old[i],ref maxCenterError,ref maxCenterAllowance,ref roundedCenters))continue;
                    if(equalShapes)Debug.Log(label+"first differing collider "+pair.Key+" live="+ModuleColliderKey(actual,pair.Value[i])+
                        " original="+ModuleColliderKey(baseline,old[i]));
                    equalShapes=false;
                }
            }
            var ha=ModuleHierarchySnapshot(actual);var hb=ModuleHierarchySnapshot(baseline);
            var sa=ModuleColliderSnapshot(actual);var sb=ModuleColliderSnapshot(baseline);
            if(!ha.SequenceEqual(hb))ModuleDifference(label,"hierarchy",ha,hb);
            if(!sa.SequenceEqual(sb))ModuleDifference(label,"colliders",sa,sb);
            Debug.Log(label+"structured A/B nodes "+a.Count+"/"+b.Count+" groups "+ca.Count+"/"+cb.Count+
                " equal="+equalNodes+"/"+equalShapes+" centers beyond 20um normalized="+roundedCenters+
                " max physical center error="+maxCenterError.ToString("R",CultureInfo.InvariantCulture)+
                " m; max two-world-ULP allowance="+maxCenterAllowance.ToString("R",CultureInfo.InvariantCulture)+" m");
            return equalNodes&&equalShapes;
        }

        sealed class ModuleMeshProbe
        {
            internal MeshFilter Filter;
            internal BoxCollider Collider;
            internal Vector3[] Points;
            internal int[] Indices;
            internal bool Ray(Vector3 start,Vector3 direction,out float nearest)
            {
                nearest=float.PositiveInfinity;
                for(int i=0;i<Indices.Length;i+=3)
                {
                    Vector3 a=Points[Indices[i]],ab=Points[Indices[i+1]]-a,ac=Points[Indices[i+2]]-a;
                    Vector3 q=Vector3.Cross(direction,ac);float determinant=Vector3.Dot(ab,q);
                    if(Mathf.Abs(determinant)<1e-10f)continue;
                    float reciprocal=1f/determinant;Vector3 s=start-a;
                    float u=Vector3.Dot(s,q)*reciprocal;if(u<-.00001f||u>1.00001f)continue;
                    Vector3 p=Vector3.Cross(s,ab);float v=Vector3.Dot(direction,p)*reciprocal;
                    if(v<-.00001f||u+v>1.00001f)continue;
                    float t=Vector3.Dot(ac,p)*reciprocal;if(t>=0&&t<nearest)nearest=t;
                }
                return !float.IsPositiveInfinity(nearest);
            }
            internal bool WorldRay(Ray ray,float reach,out float nearest)=>
                Ray(Filter.transform.InverseTransformPoint(ray.origin),Filter.transform.InverseTransformVector(ray.direction),out nearest)&&nearest<=reach;
        }

        static bool ModuleEnvelopeProof(ModuleMeshProbe p,out float difference,int axis)
        {
            difference=0;
            var t=p.Filter.transform;
            Vector3 n=axis==0?Vector3.forward:axis==1?Vector3.right:Vector3.up;
            Vector3 u=axis==0?Vector3.right:Vector3.forward;
            Vector3 v=axis==2?Vector3.right:Vector3.up;
            bool nonflat=false;
            foreach(float a in ModuleProbeU)foreach(float b in ModuleProbeV)for(int side=-1;side<=1;side+=2)
            {
                // In the actual MeshFilter visual envelope, on both exterior and interior faces.
                Vector3 p0=a*u+b*v+side*.75f*n;
                Vector3 p1=p0-side*1.5f*n;
                var from=t.TransformPoint(p0);var dir=(t.TransformPoint(p1)-from).normalized;
                var ray=new Ray(from,dir);
                if(!p.Collider.Raycast(ray,out var solid,2)||!p.WorldRay(ray,2,out float visual))return false;
                float delta=visual-solid.distance;
                if(delta<-.0015f||delta>.035f)return false;
                nonflat|=delta>.004f;
                difference=Mathf.Max(difference,Mathf.Abs(delta));
            }
            return nonflat;
        }
        static float ModuleBodyHit(Transform root,float depth,float x)
        {
            const float radius=.32f,height=1.70f,baseY=.14f;
            Vector3 lower=root.TransformPoint(new Vector3(x,baseY+radius,-depth*.5f-1.55f));
            Vector3 upper=root.TransformPoint(new Vector3(x,baseY+height-radius,-depth*.5f-1.55f));
            var hits=Physics.CapsuleCastAll(lower,upper,radius,root.forward,2.35f,LegacyModuleSolidMask,QueryTriggerInteraction.Ignore);
            float best=-1f;
            foreach(var hit in hits)if(hit.collider&&hit.collider.transform.IsChildOf(root)&&(best<0||hit.distance<best))best=hit.distance;
            return best;
        }

        Transform ModuleActualRoot(Vector2Int cell,ActionKind action)
        {
            string key="zone/"+WorldLayout.Key(cell.x,cell.y);
            return Object.FindObjectsByType<Interaction>(FindObjectsSortMode.None)
                .FirstOrDefault(i=>i&&i.isActiveAndEnabled&&i.Kind==action&&i.Key==key)?.transform.parent;
        }

        IEnumerator VerifyOneLegacySiteModule(SiteKind kind,bool home)
        {
            Vector3 center=home?world.SiteCenter(0,0):world.Nearest(world.Post,kind);
            Vector2Int cell=world.Coordinate(center);
            ActionKind action=home?ActionKind.Workbench:kind==SiteKind.Store||kind==SiteKind.Factory?ActionKind.Enter:ActionKind.Supply;
            // Streaming is driven by the real pawn. Merely prewarming a far parcel and
            // yielding allowed Update to retire it around the unmoved pawn before lookup.
            // Use the existing test teleport to a dry ground approach inside the real parcel;
            // keep the actual physical sector active throughout the A/B checks and capture.
            var approach=center+Vector3.back*(kind==SiteKind.Factory?15.3f:13.3f);
            approach.y=world.Height(approach.x,approach.z)+.24f;
            TransportAt(approach);yield return null;Physics.SyncTransforms();
            var actual=ModuleActualRoot(cell,action);
            string label=LegacyModuleProof+(home?"Home":kind.ToString())+" seed="+state.seed+" "+cell+" ";
            bool inCell=world.Coordinate(PlayerPosition)==cell&&world.StreamHasChunk(cell);
            if(!actual||!inCell)Debug.Log(label+"stream lookup failures player="+PlayerPosition+" planned center="+center+
                " streamed="+world.StreamHasChunk(cell)+" pawn cell="+world.Coordinate(PlayerPosition)+
                " planned site kind="+(world.IsSketch?world.SketchSite(cell.x,cell.y).ToString():kind.ToString()));
            Check(inCell&&actual&&Vector3.Distance(actual.position,center)<.25f,label+"actual streamed production site and stable interaction");
            if(!actual)yield break;
            var modules=actual.GetComponentsInChildren<MeshFilter>(true)
                .Where(m=>IndustrialArt.IsSiteModule(m.sharedMesh)).OrderBy(m=>ModulePath(actual,m.transform),StringComparer.Ordinal).ToArray();
            int triangles=modules.Sum(m=>(int)m.sharedMesh.GetIndexCount(0)/3);
            Check(modules.Length==8&&art.LegacySiteModuleCount==16&&triangles>5000&&triangles<=14280&&
                modules.All(m=>m.gameObject.activeInHierarchy&&m.GetComponent<MeshRenderer>().enabled&&m.sharedMesh.isReadable&&
                    m.sharedMesh.vertexCount>16&&m.sharedMesh.subMeshCount==1&&m.sharedMesh.GetTopology(0)==MeshTopology.Triangles&&
                    m.GetComponent<MeshRenderer>().sharedMaterial.name.StartsWith("Rust Architecture | CorrugatedRust | ",StringComparison.Ordinal)),
                label+"eight real renderer modules, "+triangles+" triangles; pre-existing PBR material");
            if(modules.Length!=8)yield break;

            // Recreate the same parent-chain arithmetic, not just its rounded world pose.
            // Production builds under chunk holder -> local site center; an absolute-position
            // fixture with a zero local site offset changed Unity's renderer-bound inverses.
            // Clone only the holder transform, in the same grandparent, with the original
            // local site offset. No physics step/yield while the fixtures overlap.
            var liveHolder=actual.parent;
            var fixture=new GameObject("QA only | Legacy Site original shell A-B");
            fixture.transform.SetParent(liveHolder.parent,false);
            fixture.transform.localPosition=liveHolder.localPosition;
            fixture.transform.localRotation=liveHolder.localRotation;
            fixture.transform.localScale=liveHolder.localScale;
            try
            {
                var old=world.LegacySiteAuditReference(fixture.transform,cell,actual.localPosition,kind,home);
                Check(old&&!old.GetComponentsInChildren<MeshFilter>(true).Any(m=>IndustrialArt.IsSiteModule(m.sharedMesh)),
                    label+"A/B isolated real unchanged producer");
                if(!old)yield break;
                bool sameOrigin=ModuleNear(old.position,actual.position)&&ModuleSameRotation(old.rotation,actual.rotation)&&
                    ModuleNear(old.lossyScale,actual.lossyScale)&&ModuleNear(old.localPosition,actual.localPosition)&&
                    fixture.transform.parent==liveHolder.parent&&ModuleNear(fixture.transform.localPosition,liveHolder.localPosition)&&
                    ModuleNear(fixture.transform.localScale,liveHolder.localScale)&&ModuleSameRotation(fixture.transform.localRotation,liveHolder.localRotation);
                bool samePhysicalContract=ModuleSameHierarchyAndColliders(actual,old,label);
                var localBeforeIsolation=ModuleColliderSnapshot(old);
                fixture.transform.position+=Vector3.up*160f;Physics.SyncTransforms();
                var localAfterIsolation=ModuleColliderSnapshot(old);
                Check(sameOrigin&&localBeforeIsolation.SequenceEqual(localAfterIsolation),
                    label+"original colliders initialized under identical holder transform/local site offset, then isolated by +160m with local shapes unchanged");
                Check(samePhysicalContract,
                    label+"A/B identical hierarchy, all solid/trigger collider dimensions, layers, enabled flags and rotations");
                Check(ModuleInteractionSnapshot(actual).SequenceEqual(ModuleInteractionSnapshot(old))&&
                    ModuleAudioSnapshot(actual).SequenceEqual(ModuleAudioSnapshot(old))&&actual.GetComponentsInChildren<Light>(true).Length==
                        old.GetComponentsInChildren<Light>(true).Length,
                    label+"A/B identical interaction addresses, keys, trigger transforms, audio selectors and light count");
                var referenceByPath=old.GetComponentsInChildren<MeshFilter>(true).ToDictionary(m=>ModulePath(old,m.transform),m=>m);
                bool onlyPanels=actual.GetComponentsInChildren<MeshFilter>(true).Length==referenceByPath.Count;
                foreach(var m in actual.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!referenceByPath.TryGetValue(ModulePath(actual,m.transform),out var before)||!before.sharedMesh||!m.sharedMesh){onlyPanels=false;continue;}
                    bool isPanel=IndustrialArt.IsSiteModule(m.sharedMesh);
                    var r=m.GetComponent<MeshRenderer>();var rb=before.GetComponent<MeshRenderer>();
                    onlyPanels&=((r&&rb&&r.sharedMaterial==rb.sharedMaterial)||(!r&&!rb))&&
                        (isPanel?!IndustrialArt.IsSiteModule(before.sharedMesh):m.sharedMesh.name==before.sharedMesh.name&&
                            m.sharedMesh.vertexCount==before.sharedMesh.vertexCount);
                }
                Check(onlyPanels,label+"only eight existing MeshFilters changed; material and all non-shell meshes retained");

                var probes=new List<ModuleMeshProbe>(8);
                var fronts=new List<ModuleMeshProbe>(3);
                float depth=kind==SiteKind.Factory?13f:9f,maxRecess=0;
                bool physicalVisual=true;
                foreach(var m in modules)
                {
                    var p=new ModuleMeshProbe{Filter=m,Collider=m.GetComponent<BoxCollider>(),Points=m.sharedMesh.vertices,Indices=m.sharedMesh.triangles};
                    probes.Add(p);
                    var scale=m.transform.localScale;
                    int axis=scale.x<.4f?1:scale.y<.4f?2:0;
                    float delta=0;bool matched=p.Collider&&ModuleEnvelopeProof(p,out delta,axis);
                    if(!p.Collider){physicalVisual=false;continue;}
                    if(matched)maxRecess=Mathf.Max(maxRecess,delta);
                    physicalVisual&=matched&&(m.sharedMesh.bounds.size-Vector3.one).sqrMagnitude<.0000001f;
                    if(axis==0&&Mathf.Abs(m.transform.localPosition.z+depth*.5f)<.001f&&Mathf.Abs(scale.z-.36f)<.001f)fronts.Add(p);
                }
                Check(physicalVisual,label+"448 actual rendered/Collider face ray samples; maximum inward relief "+maxRecess.ToString("F4")+" m");
                bool aperture=fronts.Count==3;
                int apertureRays=0;
                foreach(float x in new[]{-1.37f,-1.135f,-1.105f,-.82f,-.31f,0,.31f,.82f,1.105f,1.135f,1.37f})
                    foreach(float y in new[]{.22f,1.00f,1.72f,2.35f,2.39f,2.56f})
                    {
                        bool visible=false,baseline=false;
                        var r=new Ray(actual.TransformPoint(new Vector3(x,y,-depth*.5f-1)),actual.forward);
                        var r0=new Ray(old.TransformPoint(new Vector3(x,y,-depth*.5f-1)),old.forward);
                        foreach(var p in fronts)
                        {
                            visible|=p.WorldRay(r,1.8f,out _);
                            if(referenceByPath.TryGetValue(ModulePath(actual,p.Filter.transform),out var refPanel))
                                baseline|=refPanel.GetComponent<BoxCollider>().Raycast(r0,out _,1.8f);
                            else aperture=false;
                        }
                        bool nominal=Mathf.Abs(x)>1.12f||y>2.37f;
                        aperture&=visible==baseline&&visible==nominal;apertureRays++;
                    }
                Check(aperture,label+apertureRays+" front aperture rays agree with exact original jamb/lintel collider; no fake or closed openings");
                bool passage=true;
                foreach(float x in new[]{-.58f,0,.58f})
                {
                    float oldHit=ModuleBodyHit(old,depth,x),newHit=ModuleBodyHit(actual,depth,x);
                    passage&=Mathf.Abs(oldHit-newHit)<.003f;
                    if(x==0)passage&=action==ActionKind.Enter?newHit>=0:newHit<0;
                }
                Check(passage,label+"actual .32m player capsule path agrees (F-entry airlock remains solid, open access remains open)");
            }
            finally{fixture.SetActive(false);Destroy(fixture);}
            yield return null;
            if(home && Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-legacy-site-capture")>=0
                && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null
                && verifying && SaveDisk.TestMode)
                yield return CaptureLegacyHome(actual);
        }

        // Opt-in evidence from the original streamed home, never a reconstructed gallery.
        // This disabled secondary camera uses the gameplay HDRP volume and actual lights.
        // For legible inspection: real 13:00 clear daylight, plus explicit private camera
        // EV 7.5 on the interior photograph only. No added light or gameplay exposure.
        IEnumerator CaptureLegacyHome(Transform actual)
        {
            const int w=1280,h=720;
            string folder=Path.Combine(Path.GetTempPath(),"Sector17-LegacySite-"+SystemInfo.graphicsDeviceType);
            Directory.CreateDirectory(folder);
            var lens=new GameObject("QA legacy site | offscreen photo camera");
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            float priorClock=clock;int priorWeather=weatherOverride;bool priorCapture=captureWeaponPose;
            GameObject meter=null;VolumeProfile photoProfile=null;
            try
            {
                captureWeaponPose=true;clock=ShiftLength*(13f/24f);weatherOverride=1;UpdateAmbience();
                var cam=lens.AddComponent<Camera>();cam.CopyFrom(eye);cam.enabled=false;
                cam.cullingMask &= ~(1<<HoldLayer);cam.allowHDR=true;cam.allowDynamicResolution=false;
                cam.orthographic=false;cam.usePhysicalProperties=false;cam.aspect=(float)w/h;
                cam.fieldOfView=54;cam.nearClipPlane=.07f;cam.farClipPlane=180f;cam.useOcclusionCulling=false;
                cam.targetTexture=rt;cam.ResetProjectionMatrix();
                var hd=SectorCapture.Data(cam);SectorCapture.Data(eye).CopyTo(hd);
                hd.volumeAnchorOverride=cam.transform;hd.allowDynamicResolution=false;hd.dithering=false;
                hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;
                // Private diagnostic exposure only for this opt-in offscreen camera.
                // The normal gameplay mask is verified disjoint before adding the volume.
                const int photoLayer=24;const int photoMask=1<<photoLayer;
                int worldMask=hd.volumeLayerMask.value;
                if((worldMask&photoMask)!=0)throw new System.InvalidOperationException("Photo-only exposure layer overlaps gameplay volume mask");
                meter=new GameObject("QA legacy site | interior photo exposure EV 7.5");meter.layer=photoLayer;
                meter.transform.SetParent(lens.transform,false);
                photoProfile=ScriptableObject.CreateInstance<VolumeProfile>();
                photoProfile.hideFlags=HideFlags.HideAndDontSave;
                var exp=photoProfile.Add<Exposure>(true);exp.mode.Override(ExposureMode.Fixed);exp.fixedExposure.Override(7.5f);
                var privateMeter=meter.AddComponent<Volume>();privateMeter.isGlobal=true;privateMeter.priority=100f;
                privateMeter.weight=0;privateMeter.sharedProfile=photoProfile;hd.volumeLayerMask=worldMask|photoMask;
                hd.customRenderingSettings=true;
                foreach(var field in new[]{FrameSettingsField.CustomPass,FrameSettingsField.MotionBlur,FrameSettingsField.DepthOfField})
                {
                    hd.renderingPathCustomFrameSettings.SetEnabled(field,false);
                    hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
                }
                var outside=actual.TransformPoint(new Vector3(-10.8f,4.0f,-15.0f));
                outside.y=Mathf.Max(outside.y,world.Height(outside.x,outside.z)+1.9f);
                var inside=actual.TransformPoint(new Vector3(.06f,1.68f,-3.65f));
                for(int i=0;i<2;i++)
                {
                    string name=i==0?"legacy-home-exterior":"legacy-home-interior";
                    privateMeter.weight=i==0?0:1;
                    Debug.Log("LEGACY SITE EVIDENCE: "+name+" | actual 13:00 clear day; "+(i==0?"gameplay exposure":"camera-only diagnostic EV 7.5"));
                    Vector3 from=i==0?outside:inside;
                    Vector3 to=actual.TransformPoint(i==0?new Vector3(0,2.4f,-1.0f):new Vector3(3.2f,1.62f,3.8f));
                    cam.transform.SetPositionAndRotation(from,Quaternion.LookRotation(to-from,Vector3.up));
                    for(int frame=0;frame<8;frame++){SectorCapture.Render(cam,rt);yield return null;}
                    SectorCapture.Render(cam,rt);
                    try{RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,w,h),0,0,false);image.Apply(false);}
                    finally{RenderTexture.active=previous;}
                    var pixels=image.GetPixels32();var colors=new HashSet<Color32>();
                    for(int p=0;p<pixels.Length;p+=101)colors.Add(pixels[p]);
                    string path=Path.Combine(folder,name+".png");byte[] png=image.EncodeToPNG();
                    File.WriteAllBytes(path,png);
                    Check(png.Length>10240&&colors.Count>100,LegacyModuleProof+name+" actual HDRP frame, "+colors.Count+" sampled colours");
                    Debug.Log("LEGACY SITE EVIDENCE: "+path+" ("+png.Length+" bytes)");
                }
            }
            finally
            {
                var cam=lens.GetComponent<Camera>();if(cam)cam.targetTexture=null;
                if(meter)meter.SetActive(false);
                lens.SetActive(false);Destroy(lens);Destroy(image);if(photoProfile)Destroy(photoProfile);
                RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
                clock=priorClock;weatherOverride=priorWeather;captureWeaponPose=priorCapture;UpdateAmbience();
            }
        }

        IEnumerator VerifyLegacySiteModules()
        {
            bool oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,
                oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;
                Begin(781433,AntiMemory,newWorld:true,respawn:true);yield return null;
                Check(world.WorldLayoutVersion==5&&world.HasHiddenShops,LegacyModuleProof+"real current map version; hidden legacy store still intentionally absent");
                yield return VerifyOneLegacySiteModule(SiteKind.None,true);
                yield return VerifyOneLegacySiteModule(SiteKind.Factory,false);
                yield return VerifyOneLegacySiteModule(SiteKind.Pump,false);
                yield return VerifyOneLegacySiteModule(SiteKind.Outpost,false);
                // A real legacy, pre-sketch world still has the old warehouse/store.
                // This is a new isolated fixture seed, not a mutation to user's slots.
                verifySketchWorld=false;verifyTerrainVersion=1;verifyShopVersion=verifyBridgeStyleVersion=0;
                verifyUrbanStyleVersion=verifyWorldLayoutVersion=0;
                Begin(317809,AntiMemory,newWorld:true,respawn:true);yield return null;
                Check(!world.IsSketch&&state.mapVersion==0,LegacyModuleProof+"original non-sketch save version remains");
                yield return VerifyOneLegacySiteModule(SiteKind.Store,false);
                yield return VerifyOneLegacySiteModule(SiteKind.Factory,false);
                Check(SaveDisk.Write(state)&&SaveDisk.Read(state.seed)?.mapVersion==0,LegacyModuleProof+"isolated checkpoint retains old map version");
                Begin(317809,-1,newWorld:false,respawn:false);yield return null;
                Check(!world.IsSketch&&state.mapVersion==0,LegacyModuleProof+"actual legacy checkpoint reopen still uses original generator");
                yield return VerifyOneLegacySiteModule(SiteKind.Store,false);
            }
            finally
            {
                verifySketchWorld=oldSketch;verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;
                verifyBridgeStyleVersion=oldBridge;verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
            }
        }
    }
}