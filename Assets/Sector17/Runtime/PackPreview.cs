using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Transform previewBooth,previewBody,previewBag;
        Camera previewCamera;
        RenderTexture previewTexture;
        Texture2D previewShade;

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

            int look=menu?(panel==Panel.Intake?LookKey(intakeFace,intakeSkin,intakeHair):DefaultLook):LookKey(state.dFace,state.dSkin,state.dHair);
            if(previewBooth==null || packPreviewLook!=look)MakePackPreview(look);
            float now=Time.unscaledTime;
            if(previewAt<=0 || now>previewAt)
            {
                float dt=Mathf.Clamp(now-previewAt,0,.045f);
                if(!previewDragging)
                {
                    previewAngle=Mathf.Repeat(previewAngle+previewVelocity*dt,360);
                    previewVelocity*=Mathf.Exp(-3.65f*dt);
                }
                previewAt=now;previewEquipped=!menu && BackpackEquipped;
                previewBag.gameObject.SetActive(previewEquipped);
                float breath=Mathf.Sin(now*2.67f);
                float lean=Mathf.Clamp(previewVelocity/185,-4.5f,4.5f);
                previewBody.localScale=new Vector3(1,1+breath*.004f,1+breath*.009f);
                previewBody.localRotation=Quaternion.Euler(.6f*breath,previewAngle+1.6f*Mathf.Sin(now*1.34f),.78f*Mathf.Sin(now*1.47f)-lean);
                bool fog=RenderSettings.fog;
                try
                {
                    RenderSettings.fog=false;
                    previewBooth.gameObject.SetActive(true);
                    SectorCapture.Render(previewCamera,previewTexture);
                }
                finally
                {
                    previewBooth.gameObject.SetActive(false);
                    RenderSettings.fog=fog;
                }
            }
            if(previewAt>0){
                DrawPreviewShade(area);
                GUI.DrawTexture(area,previewTexture,ScaleMode.ScaleToFit,true);
            }
            else if(packOperative!=null)GUI.DrawTexture(area,packOperative,ScaleMode.ScaleToFit,true);
        }

        void MakePackPreview(int look)
        {
            DisposePackPreview();
            packPreviewLook=look;
            const int layer=30;
            previewBooth=IndustrialArt.Group(null,"Примерочная",new Vector3(1800,720,1800));
            UnpackLook(look,out var face,out var skin,out var hair);
            previewBody=DClassArt.Build(art,previewBooth,face,skin,hair).transform;
            previewBag=IndustrialArt.Group(previewBody,"Рюкзак на спине",new Vector3(0,1.20f,-.21f));
            previewBag.localRotation=Quaternion.Euler(0,180,0);
            SurvivalArt.Item(art,previewBag,Supplies.Backpack);
            foreach(var tr in previewBody.GetComponentsInChildren<Transform>())tr.gameObject.layer=layer;
            foreach(var renderer in previewBody.GetComponentsInChildren<Renderer>(true))renderer.renderingLayerMask=SectorCapture.StudioLayer;
            var bounds=previewBody.GetComponent<Renderer>().bounds;
            previewCamera=IndustrialArt.Group(previewBooth,"Камера примерочной",Vector3.zero).gameObject.AddComponent<Camera>();
            previewCamera.transform.position=bounds.center+new Vector3(0,0,4);
            previewCamera.transform.rotation=Quaternion.LookRotation(Vector3.back);
            previewCamera.enabled=false;previewCamera.orthographic=true;
            previewCamera.orthographicSize=bounds.extents.y*1.12f;
            previewCamera.cullingMask=1<<layer;previewCamera.clearFlags=CameraClearFlags.SolidColor;
            previewCamera.backgroundColor=Color.clear;previewCamera.nearClipPlane=.1f;previewCamera.farClipPlane=12;
            previewCamera.allowHDR=true;SectorCapture.SetupStudio(previewCamera);
            previewTexture=new RenderTexture(336,560,24,RenderTextureFormat.ARGB32){name="Персонаж в инвентаре"};
            previewCamera.targetTexture=previewTexture;
            SectorCapture.StudioLamp(art.Lamp(previewBooth,new Vector3(-2,3.8f,3.1f),new Color(1,.92f,.77f),12,3.2f),3.2f).cullingMask=1<<layer;
            SectorCapture.StudioLamp(art.Lamp(previewBooth,new Vector3(2,2,-2.5f),new Color(.73f,.84f,1),12,2.7f),2.7f).cullingMask=1<<layer;
            previewBooth.gameObject.SetActive(false);
        }

        void DisposePackPreview()
        {
            if(previewBooth!=null)Destroy(previewBooth.gameObject);
            if(previewTexture!=null){previewTexture.Release();Destroy(previewTexture);}
            if(previewShade)Destroy(previewShade);
            previewBooth=null;previewTexture=null;previewAt=0;previewDragging=false;previewVelocity=0;
        }
    }
}
