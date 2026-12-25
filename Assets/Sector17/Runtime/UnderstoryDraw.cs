using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    // One lightweight submission driver per world; no per-plant objects, lights or colliders.
    // Tile ownership controls visibility/unloading, field positions use the original seeded scatter.
    internal sealed class UnderstoryDraw : MonoBehaviour
    {
        internal struct Plant
        {
            internal int Species;
            internal Vector3 Root;
            internal float Scale, Yaw;
        }
        sealed class Page
        {
            internal Transform Owner;
            internal Bounds Bounds;
            internal Plant[] Plants;
            internal Matrix4x4[] World;
            internal Matrix4x4 Basis;
            internal void Refresh(Matrix4x4 basis)
            {
                Basis=basis;
                Bounds=default;
                for(int i=0;i<Plants.Length;i++) {
                    var p=Plants[i];
                    World[i]=basis*Matrix4x4.TRS(p.Root,Quaternion.Euler(0,p.Yaw,0),Vector3.one*p.Scale);
                    Vector3 pos=World[i].GetColumn(3);
                    if(i==0)Bounds=new Bounds(pos,Vector3.zero);else Bounds.Encapsulate(pos);
                }
                // Rooted shrubs are elevated and reach at most 2.4m for the generator's largest scale.
                Bounds.Expand(5.2f);
            }
        }
        const int Capacity=128,Groups=UnderstoryLibrary.Species*3;
        readonly List<Page> pages=new List<Page>(32);
        readonly Matrix4x4[][] buckets=new Matrix4x4[Groups][];
        readonly Bounds[] bounds=new Bounds[Groups];
        readonly int[] fills=new int[Groups];
        readonly Mesh[] meshes=new Mesh[Groups];
        readonly Material[] materials=new Material[Groups];
        readonly Matrix4x4[] importedBasis=new Matrix4x4[Groups];
        internal Mesh MeshAt(int species,int lod)=>meshes[species*3+lod];
        internal Material MaterialAt(int species,int lod)=>materials[species*3+lod];
        internal Matrix4x4 PoseAtLod(Matrix4x4 high,int species,int lod)=>high*importedBasis[species*3].inverse*importedBasis[species*3+lod];
        readonly Plane[] planes=new Plane[6];
        readonly float[] gust=new float[16];
        internal Func<Camera> CameraForWorld;
        internal UnderstoryLibrary Library{get;private set;}
        internal Vector3Int Counts{get;private set;}
        // Test harness only: route one genuine resident plant to an independently maskable
        // layer for A/A/B pixel validation. Null/-1 by default, disabled outside test saves.
        internal const int ProbeLayer=31;
        internal Vector3? PixelProbeFoot;
        internal int PixelProbeSpecies=-1;
        internal int PixelProbeLod{get;private set;}=-1;
        readonly Matrix4x4[] probeBuffer=new Matrix4x4[1];
        int lastFrame=-1;Camera lastCamera;
        bool warned;
        internal void Init(Func<Camera> camera)
        {
            CameraForWorld=camera;
            Library=Resources.Load<UnderstoryLibrary>("Sector17/UnderstoryLibrary");
            for(int i=0;i<Groups;i++)buckets[i]=new Matrix4x4[Capacity];
            if(!Library||!Library.foliage||Library.models.Length!=Groups)
            {
                warned=true; Debug.LogError("Missing or incomplete authored forest library; run Sector 17/Import woodland understory.");return;
            }
            var authored=Fix14VegetationLibrary.Ready;
            for(int s=0;s<UnderstoryLibrary.Species;s++)for(int l=0;l<3;l++){
                int i=s*3+l;meshes[i]=Library.models[i];materials[i]=Library.foliage;importedBasis[i]=Matrix4x4.identity;
                string species=Fix14VegetationLibrary.ShrubName(s);if(!authored||species==null)continue;
                int id=authored.Id(species);if(id<0)continue;
                var level=authored.records[id].levels[l];var part=level.parts[0];
                if(level.parts.Length!=1||part.materials.Length!=1){Debug.LogError("FIX14 unexpected decorative shrub mesh slots: "+species);continue;}
                meshes[i]=part.mesh;materials[i]=part.materials[0];
                importedBasis[i]=Matrix4x4.Translate(Vector3.up*(-level.groundY))*part.local;
            }
        }
        internal void Register(Transform owner,List<Plant> source)
        {
            if(source.Count==0)return;
            var p=new Page{Owner=owner,Plants=source.ToArray(),World=new Matrix4x4[source.Count]};
            p.Refresh(owner.localToWorldMatrix);pages.Add(p);
        }
        internal bool Anchor(int species,out Vector3 foot)
        {
            foot=default;var cam=CameraForWorld?.Invoke(); if(!cam)return false;
            Vector3 eye=cam.transform.position;float best=float.PositiveInfinity;
            foreach(var p in pages){
                if(!p.Owner||!p.Owner.gameObject.activeInHierarchy)continue;
                if(p.Owner.localToWorldMatrix!=p.Basis)p.Refresh(p.Owner.localToWorldMatrix);
                for(int i=0;i<p.Plants.Length;i++)if(p.Plants[i].Species==species){
                    Vector3 pos=p.World[i].GetColumn(3);float d=(pos-eye).sqrMagnitude;
                    if(d<best){best=d;foot=pos;}
                }
            }
            return !float.IsPositiveInfinity(best);
        }
        internal bool TryInstance(int species,Vector3 anchor,out Matrix4x4 pose,out Mesh mesh,out Material material)
        {
            pose=Matrix4x4.identity;mesh=null;material=null;
            if(!Library||(uint)species>=UnderstoryLibrary.Species)return false;
            foreach(var p in pages){
                if(!p.Owner||!p.Owner.gameObject.activeInHierarchy)continue;
                if(p.Owner.localToWorldMatrix!=p.Basis)p.Refresh(p.Owner.localToWorldMatrix);
                for(int i=0;i<p.Plants.Length;i++)if(p.Plants[i].Species==species&&
                    ((Vector3)p.World[i].GetColumn(3)-anchor).sqrMagnitude<.0004f){
                    int id=species*3;pose=SwayedPose(p,i)*importedBasis[id];
                    mesh=meshes[id];material=materials[id];return mesh&&material;
                }
            }
            return false;
        }
        // Three authored mesh levels; the existing slider controls tile residency.
        // HDRP swaps the global QualitySettings.lodBias only while executing camera culling,
        // so a LateUpdate submission cannot read that global as the selected quality tier.
        internal static float EffectiveCameraBias(Camera cam)
        {
            if(cam&&GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset hdrp){
                if(cam.TryGetComponent<HDAdditionalCameraData>(out var data)&&data.customRenderingSettings){
                    var mask=data.renderingPathCustomFrameSettingsOverrideMask.mask;
                    if(mask[(uint)FrameSettingsField.LODBiasMode]&&mask[(uint)FrameSettingsField.LODBias])
                        return data.renderingPathCustomFrameSettings.GetResolvedLODBias(hdrp);
                }
                return HDCamera.GetOrCreate(cam).frameSettings.GetResolvedLODBias(hdrp);
            }
            return QualitySettings.lodBias;
        }
        static float DistanceFactor(Camera cam) {
            float fov=cam.orthographic?1:Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)/.66f;
            // Square-root compression bounds the covered *area* and vertex budget rather
            // than letting a doubled bias create four times as many detailed shrubs.
            float quality=Mathf.Sqrt(Mathf.Max(.01f,EffectiveCameraBias(cam)));
            return Mathf.Clamp(quality/Mathf.Max(.35f,fov),.65f,1.42f);
        }
        static int Select(float d2,float factor)
        {
            float hi=11.5f*factor,mid=35f*factor,far=Mathf.Clamp(72f*factor,60f,102f);
            return d2<hi*hi?0:d2<mid*mid?1:d2<=far*far?2:-1;
        }
        Matrix4x4 SwayedPose(Page p,int i)
        {
            var mat=p.World[i];var sway=gust[(i*3+p.Plants[i].Species)&15];
            mat.m01+=mat.m11*sway;mat.m21+=mat.m11*sway*.58f;return mat;
        }
        internal static int LodAt(Vector3 foot,Camera cam)
        {
            return cam?Select((foot-cam.transform.position).sqrMagnitude,DistanceFactor(cam)):-1;
        }
        void LateUpdate()
        {
            var cam=CameraForWorld?.Invoke();if(cam&&cam.isActiveAndEnabled)Submit(cam);
        }
        internal void Submit(Camera cam)
        {
            if(!cam||warned||!isActiveAndEnabled||(cam.cullingMask&(1<<ZoneWorld.ShrubLayer))==0)return;
            // Each camera must enqueue the instances once per frame, even when a test explicitly renders a disabled eye.
            if(lastFrame==Time.frameCount&&lastCamera==cam)return;
            lastFrame=Time.frameCount;lastCamera=cam;
            PixelProbeLod=-1;
            bool probe=SaveDisk.TestMode&&PixelProbeFoot.HasValue&&(uint)PixelProbeSpecies<UnderstoryLibrary.Species;
            Vector3 probeFoot=PixelProbeFoot.GetValueOrDefault();
            Vector3Int counts=default;Array.Clear(fills,0,Groups);
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            var eye=cam.transform.position;float factor=DistanceFactor(cam),time=Time.time*.97f;
            bool instanced=SystemInfo.supportsInstancing;
            var settings=new RenderParams(Library.foliage){
                layer=ZoneWorld.ShrubLayer,camera=cam,receiveShadows=true,
                lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            for(int k=0;k<gust.Length;k++)gust[k]=.011f*Mathf.Sin(time+k*.91f)+.005f*Mathf.Sin(time*.58f+k*.52f);
            for(int n=pages.Count-1;n>=0;n--){
                var p=pages[n];
                if(!p.Owner){pages.RemoveAt(n);continue;}
                if(!p.Owner.gameObject.activeInHierarchy)continue;
                var basis=p.Owner.localToWorldMatrix;if(p.Basis!=basis)p.Refresh(basis);
                if(!GeometryUtility.TestPlanesAABB(planes,p.Bounds))continue;
                for(int i=0;i<p.Plants.Length;i++){
                    var mat=p.World[i];Vector3 foot=mat.GetColumn(3);
                    if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(foot+Vector3.up*.7f,Vector3.one*5.2f)))continue;
                    int level=Select((foot-eye).sqrMagnitude,factor);
                    if(level<0)continue;
                    int id=p.Plants[i].Species*3+level;
                    mat=SwayedPose(p,i)*importedBasis[id];settings.material=materials[id];
                    if(level==0)counts.x++;else if(level==1)counts.y++;else counts.z++;
                    if(probe&&PixelProbeLod<0&&PixelProbeSpecies==p.Plants[i].Species&&
                        (foot-probeFoot).sqrMagnitude<.0004f){
                        PixelProbeLod=level;probeBuffer[0]=mat;
                        var isolated=settings;isolated.layer=ProbeLayer;
                        isolated.shadowCastingMode=level==0?ShadowCastingMode.On:ShadowCastingMode.Off;
                        isolated.worldBounds=new Bounds(foot,Vector3.one*5.2f);
                        if(instanced)Graphics.RenderMeshInstanced(isolated,meshes[id],0,probeBuffer,1);
                        else Graphics.RenderMesh(isolated,meshes[id],0,mat);
                        continue; // Never submit a duplicate to the normal shrub layer.
                    }
                    if(!instanced){
                        settings.shadowCastingMode=level==0?ShadowCastingMode.On:ShadowCastingMode.Off;
                        settings.worldBounds=new Bounds(foot,Vector3.one*5.2f);
                        Graphics.RenderMesh(settings,meshes[id],0,mat);continue;
                    }
                    int at=fills[id];buckets[id][at]=mat;
                    if(at==0)bounds[id]=p.Bounds;else if(!bounds[id].Contains(foot))bounds[id].Encapsulate(p.Bounds);
                    if(++fills[id]==Capacity)Flush(id,settings);
                }
            }
            for(int i=0;i<Groups;i++)if(fills[i]>0)Flush(i,settings);
            Counts=counts;
        }
        void Flush(int id,RenderParams settings)
        {
            settings.worldBounds=bounds[id];settings.material=materials[id];
            // Only nearby foliage casts shadows. Impostors never cast crossed-plane shadows or enter an RTAS.
            settings.shadowCastingMode=id%3==0?ShadowCastingMode.On:ShadowCastingMode.Off;
            Graphics.RenderMeshInstanced(settings,meshes[id],0,buckets[id],fills[id]);
            fills[id]=0;
        }
    }

    internal sealed partial class ZoneWorld
    {
        // Small shrubs, unlike the dense grass and its focus detail on layer 27, retain
        // their cheap four-triangle silhouette beyond the camera's 48m grass cutoff.
        internal const int ShrubLayer=23;
        UnderstoryDraw understory;
        void BakeUnderstory(Transform owner,List<UnderstoryDraw.Plant> plants)
        {
            if(plants.Count==0)return;
            if(!understory){understory=root.gameObject.AddComponent<UnderstoryDraw>();understory.Init(()=>game.StreamCamera);}
            understory.Register(owner,plants);
        }
        internal bool TryUnderstoryAnchor(int species,out Vector3 worldFoot)
        {
            worldFoot=default;return understory&&understory.Anchor(species,out worldFoot);
        }
        internal bool TryUnderstoryInstance(int species,Vector3 anchor,out Matrix4x4 instance,out Mesh mesh,out Material mat)
        {
            instance=Matrix4x4.identity;mesh=null;mat=null;
            return SaveDisk.TestMode&&understory&&understory.TryInstance(species,anchor,out instance,out mesh,out mat);
        }
        internal int UnderstoryLodAt(int species,Vector3 worldFoot,Camera cam)
        {
            return (uint)species<UnderstoryLibrary.Species&&understory?UnderstoryDraw.LodAt(worldFoot,cam):-1;
        }
        internal Vector3Int UnderstoryViewCounts=>understory?understory.Counts:Vector3Int.zero;
        internal int UnderstoryTriangles(int species,int lod)
        {
            var lib=understory?understory.Library:null;
            if(!lib||(uint)species>=UnderstoryLibrary.Species||(uint)lod>=3)return 0;
            var mesh=understory.MeshAt(species,lod);return mesh?(int)(mesh.GetIndexCount(0)/3):0;
        }
        internal void SubmitUnderstoryForCapture(Camera cam){if(understory)understory.Submit(cam);SubmitFix14Vegetation(cam);}
    }
}
