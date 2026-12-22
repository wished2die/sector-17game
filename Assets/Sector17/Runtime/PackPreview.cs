using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Transform previewBooth,previewBody,previewBag;
        Camera previewCamera;
        RenderTexture previewTexture;
        int packPreviewLook=-1;
        float previewAngle=-12,previewVelocity,previewAt;
        bool previewDragging,previewEquipped;

        void DrawPackPreview(Rect area)
        {
            var e=Event.current;
            if(e.type==EventType.MouseDown && e.button==0 && area.Contains(e.mousePosition))
            {
                previewDragging=true;previewVelocity=0;e.Use();
            }
            if(e.type==EventType.MouseDrag && e.button==0 && previewDragging)
            {
                float drag=e.delta.x*.72f;
                previewAngle=Mathf.Repeat(previewAngle-drag,360);
                previewVelocity=Mathf.Clamp(-drag*36,-540,540);
                e.Use();
            }
            if(e.type==EventType.MouseUp && e.button==0 && previewDragging){previewDragging=false;e.Use();}
            if(!Input.GetMouseButton(0))previewDragging=false;
            if(e.type!=EventType.Repaint)return;

            int look=LookKey(state.dFace,state.dSkin,state.dHair);
            if(previewBooth==null || packPreviewLook!=look)MakePackPreview(look);
            float now=Time.unscaledTime;
            bool redraw=previewEquipped!=BackpackEquipped || previewDragging || Mathf.Abs(previewVelocity)>.25f || previewAt<=0;
            if(redraw && now-previewAt>=.024f)
            {
                float dt=Mathf.Clamp(now-previewAt,0,.045f);
                if(!previewDragging)
                {
                    previewAngle=Mathf.Repeat(previewAngle+previewVelocity*dt,360);
                    previewVelocity*=Mathf.Exp(-6.5f*dt);
                }
                previewAt=now;previewEquipped=BackpackEquipped;
                previewBag.gameObject.SetActive(previewEquipped);
                previewBody.localRotation=Quaternion.Euler(0,previewAngle,0);
                bool fog=RenderSettings.fog;
                try
                {
                    RenderSettings.fog=false;
                    previewBooth.gameObject.SetActive(true);
                    previewCamera.Render();
                }
                finally
                {
                    previewBooth.gameObject.SetActive(false);
                    RenderSettings.fog=fog;
                }
            }
            if(previewAt>0)GUI.DrawTexture(area,previewTexture,ScaleMode.ScaleToFit,true);
            else if(packOperative!=null)GUI.DrawTexture(area,packOperative,ScaleMode.ScaleToFit,true);
        }

        void MakePackPreview(int look)
        {
            DisposePackPreview();
            packPreviewLook=look;
            const int layer=30;
            previewBooth=IndustrialArt.Group(null,"Примерочная",new Vector3(1800,720,1800));
            previewBody=DClassArt.Build(art,previewBooth,state.dFace,state.dSkin,state.dHair).transform;
            previewBag=IndustrialArt.Group(previewBody,"Рюкзак на спине",new Vector3(0,1.20f,-.21f));
            previewBag.localRotation=Quaternion.Euler(0,180,0);
            SurvivalArt.Item(art,previewBag,Supplies.Backpack);
            foreach(var tr in previewBody.GetComponentsInChildren<Transform>())tr.gameObject.layer=layer;
            var bounds=previewBody.GetComponent<Renderer>().bounds;
            previewCamera=IndustrialArt.Group(previewBooth,"Камера примерочной",Vector3.zero).gameObject.AddComponent<Camera>();
            previewCamera.transform.position=bounds.center+new Vector3(0,0,4);
            previewCamera.transform.rotation=Quaternion.LookRotation(Vector3.back);
            previewCamera.enabled=false;previewCamera.orthographic=true;
            previewCamera.orthographicSize=bounds.extents.y*1.12f;
            previewCamera.cullingMask=1<<layer;previewCamera.clearFlags=CameraClearFlags.SolidColor;
            previewCamera.backgroundColor=Color.clear;previewCamera.nearClipPlane=.1f;previewCamera.farClipPlane=12;
            previewCamera.allowHDR=false;
            previewTexture=new RenderTexture(336,560,24,RenderTextureFormat.ARGB32){name="Персонаж в инвентаре"};
            previewCamera.targetTexture=previewTexture;
            art.Lamp(previewBooth,new Vector3(-2,3.8f,3.1f),new Color(1,.92f,.77f),12,3.2f).cullingMask=1<<layer;
            art.Lamp(previewBooth,new Vector3(2,2,-2.5f),new Color(.73f,.84f,1),12,2.7f).cullingMask=1<<layer;
            previewBooth.gameObject.SetActive(false);
        }

        void DisposePackPreview()
        {
            if(previewBooth!=null)Destroy(previewBooth.gameObject);
            if(previewTexture!=null){previewTexture.Release();Destroy(previewTexture);}
            previewBooth=null;previewTexture=null;previewAt=0;previewDragging=false;previewVelocity=0;
        }
    }
}
