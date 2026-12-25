using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Transform previewBooth,previewBody,previewBag;
        Camera previewCamera;
        RenderTexture previewTexture;
        Texture2D previewShade;
        bool previewReady;

        void DrawPreviewShade(Rect area)
        {
            if(!previewShade){
                previewShade=new Texture2D(96,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                for(int y=0;y<32;y++)for(int x=0;x<96;x++){
                    float a=(x+.5f)/48-1,b=(y+.5f)/16-1;
                    float falloff=Mathf.Max(0,1-a*a-b*b);
                    previewShade.SetPixel(x,y,new Color(.012f,.014f,.012f,falloff*falloff*.76f));
                }
                previewShade.Apply(false,true);
            }
            float height=Mathf.Min(area.height,area.width*560/336);
            float floor=area.center.y+height*.444f;
            GUI.DrawTexture(new Rect(area.center.x-height*.213f,floor-height*.039f,height*.426f,height*.078f),previewShade);
            float yaw=previewAngle*Mathf.Deg2Rad;
            for(int side=-1;side<=1;side+=2){
                float x=area.center.x+height*.058f*side*Mathf.Cos(yaw);
                float y=floor+height*.009f*side*Mathf.Sin(yaw);
                GUI.DrawTexture(new Rect(x-height*.066f,y-height*.013f,height*.132f,height*.026f),previewShade);
            }
        }
        int packPreviewLook=-1;
        float previewAngle=-12,previewVelocity,previewAt;
        bool previewDragging,previewEquipped;

        void DrawPackPreview(Rect area,bool menu=false)
        {
            var e=Event.current;
            if(e.type==EventType.MouseDown && e.button==0 && area.Contains(e.mousePosition))
            {
                previewDragging=true;previewVelocity=0;e.Use();
            }
            if(e.type==EventType.MouseDrag && e.button==0 && previewDragging)
            {
                float drag=e.delta.x*1.08f;
                previewAngle=Mathf.Repeat(previewAngle-drag,360);
                previewVelocity=Mathf.Lerp(previewVelocity,Mathf.Clamp(-drag/Mathf.Max(.008f,Time.unscaledDeltaTime),-920,920),.62f);
                e.Use();
            }
            if(e.type==EventType.MouseUp && e.button==0 && previewDragging){previewDragging=false;e.Use();}
            if(!Input.GetMouseButton(0))previewDragging=false;
            if(e.type!=EventType.Repaint)return;

            // IMGUI is only a compositor. Rendering HDRP from inside Repaint and then
            // immediately disabling that camera/its volume was not a presented frame.
            if(previewReady && previewTexture && previewTexture.IsCreated()){
                DrawPreviewShade(area);
                GUI.DrawTexture(area,previewTexture,ScaleMode.ScaleToFit,true);
            }else{
                var still=menu?(panel==Panel.Intake?intakePhoto:null):packOperative;
                if(still)GUI.DrawTexture(area,still,ScaleMode.ScaleToFit,true);
            }
        }

        void LateUpdate()
        {
            UpdateDropFocus();
            bool menu=panel==Panel.Main || panel==Panel.Intake;
            if(art==null || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null || (!menu && panel!=Panel.Inventory) || (panel==Panel.Inventory && state==null)){
                if(previewBooth && previewBooth.gameObject.activeSelf)previewBooth.gameObject.SetActive(false);
                previewReady=false;previewAt=0;previewDragging=false;
                return;
            }
            if(!menu)RenderPackCanvas();
            int look=menu?(panel==Panel.Intake?LookKey(intakeFace,intakeSkin,intakeHair):DefaultLook):LookKey(state.dFace,state.dSkin,state.dHair);
            if(!previewBooth || packPreviewLook!=look)MakePackPreview(look);
            if(!previewTexture.IsCreated()){previewReady=false;if(!previewTexture.Create())return;}
            if(!previewBooth.gameObject.activeSelf)previewBooth.gameObject.SetActive(true);
            float now=Time.unscaledTime;
            float dt=previewAt>0?Mathf.Clamp(now-previewAt,0,.045f):0;
            if(!previewDragging){
                previewAngle=Mathf.Repeat(previewAngle+previewVelocity*dt,360);
                previewVelocity*=Mathf.Exp(-3.65f*dt);
            }
            previewAt=now;previewEquipped=!menu && BackpackEquipped;
            previewBag.gameObject.SetActive(previewEquipped);
            float breath=Mathf.Sin(now*2.67f),lean=Mathf.Clamp(previewVelocity/185,-4.5f,4.5f);
            previewBody.localScale=new Vector3(1,1+breath*.004f,1+breath*.009f);
            previewBody.localRotation=Quaternion.Euler(.6f*breath,previewAngle+1.6f*Mathf.Sin(now*1.34f),.78f*Mathf.Sin(now*1.47f)-lean);
        }

        void PreviewWasRendered(ScriptableRenderContext context,Camera rendered)
        {
            if(rendered==previewCamera && previewTexture && previewTexture.IsCreated())previewReady=true;
        }

        void MakePackPreview(int look)
        {
            DisposePackPreview();
            packPreviewLook=look;
            const int layer=30;
            previewBooth=IndustrialArt.Group(null,"Примерочная",new Vector3(1840,720,1800));
            UnpackLook(look,out var face,out var skin,out var hair);
            previewBody=ExpeditionSurvivorVisual.Build(art,previewBooth,face,skin,hair).transform;
            previewBag=IndustrialArt.Group(previewBody,"Рюкзак на спине",new Vector3(0,1.20f,-.21f));
            previewBag.localRotation=Quaternion.Euler(0,180,0);
            SurvivalArt.Item(art,previewBag,Supplies.Backpack);
            foreach(var tr in previewBody.GetComponentsInChildren<Transform>())tr.gameObject.layer=layer;
            foreach(var renderer in previewBody.GetComponentsInChildren<Renderer>(true))renderer.renderingLayerMask=SectorCapture.StudioLayer;
            if(!ExpeditionSurvivorVisual.BoundsOf(previewBody,out var bounds))bounds=new Bounds(previewBody.position+Vector3.up*.90f,new Vector3(.65f,1.8f,.42f));
            previewCamera=IndustrialArt.Group(previewBooth,"Камера примерочной",Vector3.zero).gameObject.AddComponent<Camera>();
            previewCamera.transform.position=bounds.center+new Vector3(0,0,4);
            previewCamera.transform.rotation=Quaternion.LookRotation(Vector3.back);
            previewCamera.enabled=false;previewCamera.orthographic=true;previewCamera.aspect=336f/560f;
            previewCamera.useOcclusionCulling=false;previewCamera.depth=-100;
            // Fit the whole turning model, not just its initial vertical silhouette.
            float swingRadius=Mathf.Max(bounds.extents.x,bounds.extents.z);
            if(ExpeditionSurvivorVisual.HasImportedHead(previewBody.gameObject))
                swingRadius=Mathf.Sqrt(bounds.extents.x*bounds.extents.x+bounds.extents.z*bounds.extents.z);
            previewCamera.orthographicSize=Mathf.Max(bounds.extents.y,swingRadius/previewCamera.aspect)*1.12f;
            previewCamera.cullingMask=1<<layer;previewCamera.clearFlags=CameraClearFlags.SolidColor;
            previewCamera.backgroundColor=Color.clear;previewCamera.nearClipPlane=.1f;previewCamera.farClipPlane=12;
            previewCamera.allowHDR=true;SectorCapture.SetupStudio(previewCamera);
            previewTexture=new RenderTexture(336,560,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){name="Персонаж в инвентаре"};
            previewTexture.filterMode=FilterMode.Bilinear;previewTexture.wrapMode=TextureWrapMode.Clamp;
            previewTexture.Create();previewCamera.targetTexture=previewTexture;
            SectorCapture.StudioLamp(art.Lamp(previewBooth,new Vector3(-2,3.8f,3.1f),new Color(1,.92f,.77f),12,3.2f),3.2f).cullingMask=1<<layer;
            SectorCapture.StudioLamp(art.Lamp(previewBooth,new Vector3(2,2,-2.5f),new Color(.73f,.84f,1),12,2.7f),2.7f).cullingMask=1<<layer;
            // This persistent off-screen camera renders once in HDRP's normal render loop,
            // before the player's camera and GUI, not once for every GUI event.
            if(eye)eye.cullingMask &= ~(1<<layer);
            RenderPipelineManager.endCameraRendering+=PreviewWasRendered;
            previewCamera.enabled=true;
        }

        void DisposePackPreview()
        {
            RenderPipelineManager.endCameraRendering-=PreviewWasRendered;
            if(previewCamera){previewCamera.enabled=false;previewCamera.targetTexture=null;}
            if(previewBooth){previewBooth.gameObject.SetActive(false);Destroy(previewBooth.gameObject);}
            previewCamera=null;previewReady=false;
            if(previewTexture!=null){previewTexture.Release();Destroy(previewTexture);}
            if(previewShade)Destroy(previewShade);
            previewBooth=null;previewTexture=null;previewAt=0;previewDragging=false;previewVelocity=0;
        }
    }
}
