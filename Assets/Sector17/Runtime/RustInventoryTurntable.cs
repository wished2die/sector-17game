using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    /// <summary>One isolated camera reuses the actual inventory item mesh and materials; no gameplay item is spawned.</summary>
    internal sealed class RustInventoryTurntable : MonoBehaviour
    {
        SectorGame owner;
        Transform stand;
        GameObject item;
        Camera lens;
        RenderTexture target;
        int displayed=-1;float yaw;bool ready,dirty=true;
        internal int RenderedFrames {get;private set;}
        internal RenderTexture TargetForCheck=>target;
        internal static RustInventoryTurntable Attach(SectorGame owner){
            var obj=new GameObject("InventoryItemTurntable");obj.transform.SetParent(owner.transform,false);
            var view=obj.AddComponent<RustInventoryTurntable>();view.owner=owner;return view;
        }
        internal RenderTexture Show(IndustrialArt art,int id){
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null || art==null)return null;
            if(!stand){
                stand=IndustrialArt.Group(null,"Inventory item inspection",new Vector3(1870,720,1800));
                var anchor=IndustrialArt.Group(stand,"Item camera",new Vector3(0,0,4));lens=anchor.gameObject.AddComponent<Camera>();
                lens.enabled=false;anchor.rotation=Quaternion.LookRotation(Vector3.back);
                lens.orthographic=true;lens.orthographicSize=1.23f;lens.aspect=1;lens.depth=-101;
                lens.nearClipPlane=.1f;lens.farClipPlane=8;lens.allowHDR=true;lens.useOcclusionCulling=false;
                lens.cullingMask=1<<30;lens.clearFlags=CameraClearFlags.SolidColor;lens.backgroundColor=Color.clear;
                SectorCapture.SetupStudio(lens);
                target=new RenderTexture(256,256,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){name="Inventory inspected item",filterMode=FilterMode.Bilinear};
                target.Create();lens.targetTexture=target;
                SectorCapture.StudioLamp(art.Lamp(stand,new Vector3(-2,3,2),new Color(1,.93f,.82f),10,3.2f),3.2f).cullingMask=1<<30;
                SectorCapture.StudioLamp(art.Lamp(stand,new Vector3(2,1,-1),new Color(.75f,.86f,1),10,2.4f),2.4f).cullingMask=1<<30;
                SectorCapture.StudioLamp(art.Lamp(stand,new Vector3(1,-2.1f,2.7f),new Color(.84f,.9f,1),10,1.85f),1.85f).cullingMask=1<<30;
                RenderPipelineManager.endCameraRendering+=OnRendered;
            }
            if(!stand.gameObject.activeSelf)stand.gameObject.SetActive(true);
            if(displayed!=id){
                ready=false;dirty=true;displayed=id;yaw=0;
                if(item){item.SetActive(false);Destroy(item);}
                item=IndustrialArt.Group(stand,"Inspected "+Supplies.Id[id],Vector3.zero).gameObject;
                var mesh=IndustrialArt.Group(item.transform,"Model",Vector3.zero);InventoryStudio.CreatePresentation(art,mesh,id);
                foreach(var tr in item.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=30;
                var all=InventoryStudio.VisibleSurfaces(mesh);
                if(all.Length==0){
                    Debug.LogWarning("Sector17 turntable: no active mesh for "+Supplies.Id[id]);
                    item.SetActive(false);Park();return null;
                }
                var bounds=all[0].bounds;
                InventoryStudio.PrepareItem(all);
                foreach(var renderer in all)bounds.Encapsulate(renderer.bounds);
                mesh.position-=bounds.center-item.transform.position;
                float scale=1f/Mathf.Max(.005f,bounds.extents.magnitude);item.transform.localScale=Vector3.one*scale;
                Turn(0);
            }
            // Missing model for this selection: keep the inventory's photographed
            // icon fallback until a different selection is made.
            if(!item||!item.activeSelf){Park();return null;}
            // The inspected object is static until Turn or a different selection.
            // Reuse the last valid texture instead of rendering a redundant HDRP camera
            // every frame; recover from a released/lost graphics render target.
            if(!target){Park();return null;}
            if(!target.IsCreated()){
                ready=false;dirty=true;
                if(!target.Create()){Park();return null;}
            }
            lens.enabled=dirty;
            return ready?target:null;
        }
        internal bool ShowsAuthored(string key)=>item && item.transform.Find("Model/Authored089_"+key);
        internal void Turn(float delta){
            yaw=Mathf.Repeat(yaw-delta*1.1f,360);
            if(item){
                item.transform.localRotation=Quaternion.Euler(-14,28+yaw,-7);
                dirty=true;
            }
        }
        void OnRendered(ScriptableRenderContext ctx,Camera cam){
            if(cam==lens&&target&&target.IsCreated()){
                ready=true;dirty=false;RenderedFrames++;
            }
        }
        void LateUpdate(){if(!owner || !owner.RustInventoryVisible)Park();}
        internal void Park(){
            if(!stand || !stand.gameObject.activeSelf)return;
            lens.enabled=false;stand.gameObject.SetActive(false);ready=false;dirty=true;
        }
        void OnDestroy(){
            RenderPipelineManager.endCameraRendering-=OnRendered;
            if(lens){lens.enabled=false;lens.targetTexture=null;}
            if(stand){stand.gameObject.SetActive(false);Destroy(stand.gameObject);}
            if(target){target.Release();Destroy(target);}
        }
    }
}
