using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // Visual-only renderer for Blender-authored grass and survey-distance tree impostors.
    // Tile residency/harvest identifiers remain independent of visibility. No per-plant GameObjects.
    internal sealed class Fix14VegetationDraw : MonoBehaviour
    {
        internal struct Plant {
            internal string Species, Key;
            internal Vector3 Root;
            internal float Scale,Yaw;
            internal bool FarTree;
        }
        struct Instance {
            internal int Id;
            internal Plant Plant;
            internal Vector3 WorldFoot;
        }
        sealed class Page {
            internal Transform Owner;
            internal Instance[] Plants;
            internal Matrix4x4 Basis;
            internal Bounds Bounds;
            internal bool HasFarTrees;
            internal void Refresh(){
                Basis=Owner.localToWorldMatrix;bool first=true;
                for(int i=0;i<Plants.Length;i++){
                    var e=Plants[i];var point=Basis.MultiplyPoint3x4(e.Plant.Root);
                    Plants[i].WorldFoot=point;
                    HasFarTrees|=e.Plant.FarTree;
                    var b=new Bounds(point,Vector3.one*(e.Plant.FarTree?28f:1.55f)*Mathf.Max(1f,e.Plant.Scale));
                    if(first){first=false;Bounds=b;}else Bounds.Encapsulate(b);
                }
            }
        }
        struct Candidate {
            internal float D2;internal int Group,Index;internal Page Page;internal bool Far;
        }
        sealed class Order : IComparer<Candidate> {
            public int Compare(Candidate a,Candidate b)=>a.D2.CompareTo(b.D2);
        }
        const int Capacity=128,Levels=4;
        // A shared cap for all four grasses, not a per-species multiplication.
        static readonly int[] GrassBudget={320,900,2000};
        readonly int[] used=new int[3];
        int[] grassSpeciesBits;
        readonly List<Page> pages=new List<Page>(32);
        readonly List<Candidate> visible=new List<Candidate>(4096);
        readonly Plane[] planes=new Plane[6];
        readonly Matrix4x4[] submit=new Matrix4x4[Capacity];
        readonly Order order=new Order();
        readonly Dictionary<int,int> submitted=new Dictionary<int,int>();
        List<Matrix4x4>[] groups;
        Fix14VegetationLibrary library;
        internal Func<Camera> CameraForWorld;
        internal Func<string,bool> Harvested;
        internal int GrassDrawn{get;private set;}
        internal int TreeDrawn{get;private set;}
        internal int GrassSpeciesMask{get;private set;}
        internal Vector3Int GrassLods{get;private set;}
        internal void Init(Func<Camera> camera,Func<string,bool> harvested){
            CameraForWorld=camera;Harvested=harvested;library=Fix14VegetationLibrary.Ready;
            if(!library)return;
            grassSpeciesBits=new int[library.records.Length];
            for(int i=0;i<grassSpeciesBits.Length;i++){
                int bit=Array.IndexOf(Fix14VegetationLibrary.Grass,library.records[i].species);
                grassSpeciesBits[i]=bit<0?0:1<<bit;
            }
            groups=new List<Matrix4x4>[library.records.Length*Levels];
            for(int i=0;i<groups.Length;i++)groups[i]=new List<Matrix4x4>(Capacity);
        }
        internal void Register(Transform owner,List<Plant> plants){
            if(!library||plants.Count==0)return;
            var valid=new List<Instance>(plants.Count);
            foreach(var p in plants){
                int id=library.Id(p.Species);if(id>=0)valid.Add(new Instance{Id=id,Plant=p});
            }
            if(valid.Count==0)return;
            var page=new Page{Owner=owner,Plants=valid.ToArray()};page.Refresh();pages.Add(page);
        }
        internal bool Anchor(out Vector3 foot){
            foot=default;var cam=CameraForWorld?.Invoke();if(!cam)return false;
            float best=float.PositiveInfinity;var eye=cam.transform.position;
            foreach(var page in pages){
                if(!page.Owner||!page.Owner.gameObject.activeInHierarchy)continue;
                if(page.Basis!=page.Owner.localToWorldMatrix)page.Refresh();
                foreach(var e in page.Plants){if(e.Plant.FarTree)continue;var pos=page.Basis.MultiplyPoint3x4(e.Plant.Root);
                    float d=(pos-eye).sqrMagnitude;if(d<best){best=d;foot=pos;}}
            }
            return !float.IsPositiveInfinity(best);
        }
        // QA inspects exactly the authored instances registered for drawing,
        // not a fabricated Unity Terrain detail layer. No runtime polling.
        internal void VisitGrassAnchors(Action<Vector3> visit){
            if(!SaveDisk.TestMode || visit==null)return;
            foreach(var page in pages){
                if(!page.Owner||!page.Owner.gameObject.activeInHierarchy)continue;
                var basis=page.Owner.localToWorldMatrix;
                foreach(var e in page.Plants)
                    if(!e.Plant.FarTree&&Array.IndexOf(Fix14VegetationLibrary.Grass,e.Plant.Species)>=0)
                        visit(basis.MultiplyPoint3x4(e.Plant.Root));
            }
        }
        void LateUpdate(){var cam=CameraForWorld?.Invoke();if(cam&&cam.isActiveAndEnabled)Submit(cam);}
        internal void Submit(Camera cam){
            if(!library||!cam||groups==null||!isActiveAndEnabled)return;
            int cid=cam.GetInstanceID();if(submitted.TryGetValue(cid,out int frame)&&frame==Time.frameCount)return;
            if(submitted.Count>32)submitted.Clear();submitted[cid]=Time.frameCount;
            bool grassVisible=(cam.cullingMask&(1<<ZoneWorld.UnderstoryLayer))!=0;
            bool treesVisible=(cam.cullingMask&1)!=0;
            GrassDrawn=TreeDrawn=0;GrassSpeciesMask=0;GrassLods=Vector3Int.zero;
            if(!grassVisible&&!treesVisible)return;
            GeometryUtility.CalculateFrustumPlanes(cam,planes);visible.Clear();Array.Clear(used,0,used.Length);
            foreach(var group in groups)group.Clear();
            bool orthographic=cam.orthographic;
            float orthoSpan=orthographic?Mathf.Max(.1f,2*cam.orthographicSize):0f;
            float windTime=Time.time*.93f;
            float fov=orthographic?1f:Mathf.Max(.08f,Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f));
            float bias=Mathf.Clamp(Mathf.Sqrt(Mathf.Max(.1f,UnderstoryDraw.EffectiveCameraBias(cam))),.75f,1.35f);
            Vector3 eye=cam.transform.position;
            for(int n=pages.Count-1;n>=0;n--){
                var pg=pages[n];if(!pg.Owner){pages.RemoveAt(n);continue;}
                if(!pg.Owner.gameObject.activeInHierarchy)continue;
                if(pg.Basis!=pg.Owner.localToWorldMatrix)pg.Refresh();
                // Page bounds contain every root. A distant page cannot contain a grass
                // candidate; trees retain their original unbounded distance policy.
                bool grassInRange=grassVisible&&pg.Bounds.SqrDistance(eye)<=3601f;
                if(!grassInRange&&(!treesVisible||!pg.HasFarTrees))continue;
                var pageTest=pg.Bounds;
                pageTest.Expand(8f);
                if(!GeometryUtility.TestPlanesAABB(planes,pageTest))continue;
                for(int i=0;i<pg.Plants.Length;i++){
                    ref var entry=ref pg.Plants[i];
                    var p=entry.Plant;var rec=library.records[entry.Id];
                    if(p.FarTree?!treesVisible:!grassInRange)continue;
                    if(p.FarTree&&!string.IsNullOrEmpty(p.Key)&&Harvested!=null&&Harvested(p.Key))continue;
                    Vector3 foot=entry.WorldFoot;float d2=(foot-eye).sqrMagnitude;
                    if(!p.FarTree&&d2>3600f)continue; // Same range gate, before per-plant frustum work.
                    // Plant bounds conservatively include wind sway. Existing physics/streaming is never disabled.
                    var test=new Bounds(foot+Vector3.up*(rec.levels[0].height*p.Scale*.5f),Vector3.one*(p.FarTree?22f:1.25f)*p.Scale);
                    if(!GeometryUtility.TestPlanesAABB(planes,test))continue;
                    int level=rec.levels.Length-1;
                    if(!p.FarTree){
                        float screen=rec.levels[0].height*p.Scale*bias/(orthographic?orthoSpan:Mathf.Max(.12f,2*fov*Mathf.Sqrt(d2)));
                        level=-1;for(int l=0;l<rec.levels.Length;l++)if(screen>=rec.levels[l].threshold){level=l;break;}
                        if(level<0)continue;
                    }
                    visible.Add(new Candidate{D2=d2,Group=entry.Id*Levels+level,Page=pg,Index=i,Far=p.FarTree});
                }
            }
            visible.Sort(order);
            foreach(var item in visible){
                int tier=item.Group%Levels,id=item.Group/Levels;
                if(!item.Far){
                    if(tier>=3||used[tier]>=GrassBudget[tier])continue;
                    used[tier]++;GrassDrawn++;var n=GrassLods;n[tier]++;GrassLods=n;
                    GrassSpeciesMask|=grassSpeciesBits[id];
                }else TreeDrawn++;
                // Compute identical poses only for survivors of the original sorted budget.
                var p=item.Page.Plants[item.Index].Plant;
                var level=library.records[id].levels[tier];
                var pose=item.Page.Basis*Matrix4x4.TRS(p.Root+Vector3.up*(-level.groundY*p.Scale),Quaternion.Euler(0,p.Yaw,0),Vector3.one*p.Scale);
                if(!item.Far){
                    float sway=.013f*Mathf.Sin(windTime+p.Root.x*.62f+p.Root.z*.41f);
                    pose.m01+=pose.m11*sway;pose.m21+=pose.m11*sway*.55f;
                }
                groups[item.Group].Add(pose);
            }
            for(int k=0;k<groups.Length;k++){
                var poses=groups[k];if(poses.Count==0)continue;
                var rec=library.records[k/Levels];var lod=rec.levels[k%Levels];
                bool trees=Fix14VegetationLibrary.TreeName(0)==rec.species||rec.species=="PineB"||rec.species=="Birch";
                int layer=trees?0:ZoneWorld.UnderstoryLayer;
                foreach(var part in lod.parts){
                    if(!part.mesh)continue;
                    for(int sub=0;sub<part.materials.Length;sub++){
                        var mat=part.materials[sub];if(!mat)continue;
                        var settings=new RenderParams(mat){camera=cam,layer=layer,receiveShadows=true,
                            shadowCastingMode=!trees&&k%Levels<2?ShadowCastingMode.On:ShadowCastingMode.Off,lightProbeUsage=LightProbeUsage.Off,
                            reflectionProbeUsage=ReflectionProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                        for(int first=0;first<poses.Count;first+=Capacity){
                            int count=Mathf.Min(Capacity,poses.Count-first);
                            Bounds bounds=default;
                            for(int j=0;j<count;j++){
                                submit[j]=poses[first+j]*part.local;
                                var pos=(Vector3)poses[first+j].GetColumn(3);
                                if(j==0)bounds=new Bounds(pos,Vector3.zero);else bounds.Encapsulate(pos);
                            }
                            // The matrices share one tight-enough batch, which Unity may camera/occlusion-cull.
                            bounds.Expand(trees?35f:3f);settings.worldBounds=bounds;
                            if(SystemInfo.supportsInstancing)Graphics.RenderMeshInstanced(settings,part.mesh,sub,submit,count);
                            else for(int j=0;j<count;j++)Graphics.RenderMesh(settings,part.mesh,sub,submit[j]);
                        }
                    }
                }
            }
        }
    }

    internal sealed partial class ZoneWorld
    {
        Fix14VegetationDraw fix14VegetationDraw;
        void BakeFix14Vegetation(Transform owner,List<Fix14VegetationDraw.Plant> plants){
            if(plants.Count==0||!Fix14VegetationLibrary.Ready)return;
            if(!fix14VegetationDraw){fix14VegetationDraw=root.gameObject.AddComponent<Fix14VegetationDraw>();fix14VegetationDraw.Init(()=>game.StreamCamera,key=>game.Harvested(key));}
            fix14VegetationDraw.Register(owner,plants);
        }
        internal int Fix14GrassRendered=>fix14VegetationDraw?fix14VegetationDraw.GrassDrawn:0;
        internal int Fix14FarTreesRendered=>fix14VegetationDraw?fix14VegetationDraw.TreeDrawn:0;
        internal int Fix14GrassSpeciesMask=>fix14VegetationDraw?fix14VegetationDraw.GrassSpeciesMask:0;
        internal Vector3Int Fix14GrassLods=>fix14VegetationDraw?fix14VegetationDraw.GrassLods:Vector3Int.zero;
        internal bool TryFix14GrassAnchor(out Vector3 foot){foot=default;return fix14VegetationDraw&&fix14VegetationDraw.Anchor(out foot);}
        internal void VisitFix14GrassAnchors(Action<Vector3> visit){if(fix14VegetationDraw)fix14VegetationDraw.VisitGrassAnchors(visit);}
        void SubmitFix14Vegetation(Camera cam){if(fix14VegetationDraw)fix14VegetationDraw.Submit(cam);}
    }
}
