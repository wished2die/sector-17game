using UnityEngine;

namespace Sector17
{
    // One small photo booth photographs local meshes only. Its props and lights never join the expedition.
    internal static class InventoryStudio
    {
        const int Layer = 30;
        // Test-only visual suppression. An explicit isolated LAN QA flag, disposable save mode,
        // batch mode and an actual Null graphics device must ALL be present. No fake thumbnail.
        internal static bool HeadlessContinuousLanVisuals => SaveDisk.TestMode &&
            Application.isBatchMode && SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null &&
            (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-cover-cpu-only")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-continuous-lan-qa")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-world-cities-lan-qa")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-reclamation-lan-qa")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-expanded-scp-lan-qa")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-freight-terminal-lan-qa")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-storage-depot-lan-qa")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-authored-rail-lan-qa")>=0||
             System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-authored-rail-survey")>=0);
        static bool headlessNotice;

        internal static Texture2D Photograph(IndustrialArt a, int face, int skin, int hair, Texture2D[] items=null)
        {
            if(HeadlessContinuousLanVisuals)
            {
                if(!headlessNotice){headlessNotice=true;Debug.Log("Continuous LAN QA: Null device; only graphical inventory/intake photographs omitted.");}
                return null;
            }
            var captureTime=SaveDisk.TestMode?System.Diagnostics.Stopwatch.StartNew():null;
            Texture2D operative=null;
            var booth=IndustrialArt.Group(null,"Inventory photo booth",new Vector3(1800,720,1800));
            bool fog=RenderSettings.fog;
            var oldRT=RenderTexture.active;
            try
            {
                RenderSettings.fog=false;
                var cam=IndustrialArt.Group(booth,"Studio camera",Vector3.zero).gameObject.AddComponent<Camera>();
                cam.enabled=false; cam.orthographic=true; cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(0,0,0,0); cam.cullingMask=1<<Layer;
                cam.nearClipPlane=.03f; cam.farClipPlane=14; cam.allowHDR=true; cam.allowMSAA=false;SectorCapture.SetupStudio(cam);
                Light Key(Vector3 pos, Color col, float intensity)
                {
                    var light=a.Lamp(booth,pos,col,12,intensity);
                    light.cullingMask=1<<Layer; return SectorCapture.StudioLamp(light,intensity);
                }
                Key(new Vector3(-2,3.8f,3.1f),new Color(1,.92f,.77f),3.2f);
                Key(new Vector3(3.4f,1.9f,2),new Color(.72f,.85f,1),2.4f);
                Key(new Vector3(.3f,3,-2),new Color(.95f,.95f,.75f),2.8f);
                var subject=ExpeditionSurvivorVisual.Build(a,booth,face,skin,hair);
                subject.transform.localRotation=Quaternion.Euler(0,-12,0);
                operative=Shoot(cam,subject.transform,384,720,new Vector3(.045f,.029f,1),1.055f);
                subject.SetActive(false);
                // The portrait has its own lighting. Fill the unlit undersides on item
                // photos only, below the camera and outside the object's silhouette.
                if(items!=null)Key(new Vector3(1,-2.1f,2.7f),new Color(.84f,.90f,1f),1.85f);
                for(int id=0;items!=null && id<items.Length;id++)
                {
                    var prop=IndustrialArt.Group(booth,Supplies.Id[id],Vector3.zero);
                    CreatePresentation(a,prop,id);
                    prop.localRotation=Quaternion.Euler(-3,6, id==1 || id==3 || id==4 || id==9 ? -33 : -9);
                    if(id==Supplies.Workbench) prop.localRotation=Quaternion.Euler(0,164,0);
                    if(id==Supplies.Hatchet) prop.localRotation=Quaternion.Euler(0,-38,-27);
                    if(id==Supplies.Backpack||id==Supplies.Stove||NoiseProps.Kind(id)!=0)
                        prop.localRotation=Quaternion.Euler(0,177,-8);
                    if(id==Supplies.Flashlight||Supplies.Knife(id))prop.localRotation=Quaternion.Euler(0,-46,27);
                    bool longItem=RangedCatalog.IsWeapon(id);
                    if(longItem)prop.localRotation=Quaternion.Euler(0,-29,-24);
                    Vector3 angle=longItem?new Vector3(.91f,.33f,.34f):
                        id==Supplies.Hatchet?new Vector3(.88f,.30f,.38f):new Vector3(.65f,.53f,1);
                    items[id]=Shoot(cam,prop,112,112,angle,longItem?1.09f:1.12f,true);
                    prop.gameObject.SetActive(false);
                }
            }
            catch {if(operative)Object.Destroy(operative); throw;}
            finally
            {
                RenderTexture.active=oldRT; RenderSettings.fog=fog;
                booth.gameObject.SetActive(false); Object.Destroy(booth.gameObject);
            }
            if(captureTime!=null)
                Debug.Log($"Sector17 studio: portrait + {items?.Length??0} items, synchronous total {captureTime.Elapsed.TotalMilliseconds:F1} ms");
            return operative;
        }

        // Studio cameras have no sky or reflection probe. Give polished surfaces a
        // diffuse response here, retaining the actual albedo, mask, detail and normals.
        internal static void PrepareItem(Renderer[] renderers)
        {
            var block=new MaterialPropertyBlock();
            foreach(var r in renderers){
                r.renderingLayerMask=SectorCapture.StudioLayer;
                var materials=r.sharedMaterials;
                for(int slot=0;slot<materials.Length;slot++){
                    var mat=materials[slot];
                    if(!mat||!mat.HasProperty("_Metallic"))continue;
                    r.GetPropertyBlock(block,slot);
                    if(block.isEmpty)r.GetPropertyBlock(block);
                    block.SetFloat("_Metallic",Mathf.Min(.32f,mat.GetFloat("_Metallic")));
                    if(mat.HasProperty("_MetallicRemapMax")){
                        block.SetFloat("_MetallicRemapMax",Mathf.Min(.32f,mat.GetFloat("_MetallicRemapMax")));
                        if(mat.HasProperty("_MetallicRemapMin"))
                            block.SetFloat("_MetallicRemapMin",Mathf.Min(.32f,mat.GetFloat("_MetallicRemapMin")));
                    }
                    r.SetPropertyBlock(block,slot);
                }
            }
        }

        internal static Renderer[] VisibleSurfaces(Transform subject)
        {
            return System.Array.FindAll(subject.GetComponentsInChildren<Renderer>(false),r=>
                r.enabled&&!r.forceRenderingOff&&r.gameObject.activeInHierarchy&&
                (r is SkinnedMeshRenderer skin&&skin.sharedMesh||
                 r is MeshRenderer&&r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh)&&
                r.localBounds.size.sqrMagnitude>1e-12f);
        }

        static Texture2D Shoot(Camera cam,Transform subject,int width,int height,Vector3 facing,float margin,bool item=false)
        {
            foreach(var tr in subject.GetComponentsInChildren<Transform>()) tr.gameObject.layer=Layer;
            var renderers=VisibleSurfaces(subject);
            if(renderers.Length==0){
                // Both inventory UIs already accept null artwork. Keep the correct
                // slot and label, and report a missing asset rather than substituting another ID.
                Debug.LogWarning("Sector17 studio: no active mesh for "+subject.name);
                return null;
            }
            if(item)PrepareItem(renderers);
            else foreach(var renderer in renderers)renderer.renderingLayerMask=SectorCapture.StudioLayer;
            var boxes=new Bounds[renderers.Length];
            for(int i=0;i<renderers.Length;i++)boxes[i]=ExpeditionSurvivorVisual.PortraitBounds(renderers[i]);
            if(!item&&ExpeditionSurvivorVisual.TryPortraitEnvelope(subject,out var envelope)){
                System.Array.Resize(ref boxes,boxes.Length+1);boxes[boxes.Length-1]=envelope;
            }
            var b=boxes[0];for(int i=1;i<boxes.Length;i++)b.Encapsulate(boxes[i]);
            cam.transform.position=b.center+facing.normalized*4;
            cam.transform.rotation=Quaternion.LookRotation(-facing.normalized,Vector3.up);
            // Project local mesh bounds directly. A second world AABB rotation used to
            // leave large empty margins on long or diagonal items.
            Vector2 lo=Vector2.positiveInfinity,hi=Vector2.negativeInfinity;
            for(int i=0;i<boxes.Length;i++){
                var rb=item?renderers[i].localBounds:boxes[i];
                for(int n=0;n<8;n++){
                    var v=rb.center+Vector3.Scale(rb.extents,new Vector3((n&1)==0?-1:1,(n&2)==0?-1:1,(n&4)==0?-1:1));
                    if(item)v=renderers[i].transform.TransformPoint(v);
                    Vector2 q=cam.transform.InverseTransformPoint(v);
                    lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);
                }
            }
            Vector2 ext=(hi-lo)*.5f;
            if(item)cam.transform.position+=cam.transform.TransformVector((Vector3)((lo+hi)*.5f));
            else ext=Vector2.Max(-lo,hi);
            cam.aspect=(float)width/height;
            cam.orthographicSize=Mathf.Max(ext.y,ext.x/cam.aspect)*margin;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
            var previous=RenderTexture.active;
            try
            {
                SectorCapture.Render(cam,rt); RenderTexture.active=rt;
                var tex=new Texture2D(width,height,TextureFormat.RGBA32,item) { name=subject.name, wrapMode=TextureWrapMode.Clamp, filterMode=item?FilterMode.Trilinear:FilterMode.Bilinear, hideFlags=HideFlags.HideAndDontSave };
                try {tex.ReadPixels(new Rect(0,0,width,height),0,0); tex.Apply(item,true); return tex;}
                catch {Object.Destroy(tex);throw;}
            }
            finally {cam.targetTexture=null; RenderTexture.active=previous; RenderTexture.ReleaseTemporary(rt);}
        }

        /// <summary>Inventory-only: the calibrated first-person grip and all original item behaviour remain untouched.</summary>
        internal static void CreatePresentation(IndustrialArt a,Transform t,int id){
            var authored=FieldProp089.For(id);
            if(authored){authored.Draw(t,false);return;}
            CreateItem(a,t,id);
        }

        internal static void CreateItem(IndustrialArt a,Transform t,int id)
        {
            if(id==Supplies.Scp714){Scp714Art.Build(a,t);return;}
            if(id>=Supplies.Leather){SurvivalArt.Item(a,t,id);return;}
            if(RangedCatalog.TryGet(id,out var ranged)){RangedArt.Build(a,t,ranged);return;}
            if(RangedCatalog.IsAmmo(id)){RangedArt.BuildAmmo(a,t,RangedCatalog.AmmoKind(id));return;}
            if(id==Supplies.Workbench){WorkbenchArt.Build(t);return;}
            if(id>=Supplies.Stone && id<=Supplies.Wood) { GatheringArt.Build(a,t,id); return; }
            var cloth=a.Paint("#BAAC8D",.63f,0,Stock.Canvas); var pale=a.Paint("#E2D6AF",.40f); var steel=a.Paint("#919692",.45f);
            var black=a.Paint("#292C2B",.52f,0,Stock.Rubber); var red=a.Paint("#A54634",.50f,0,id==0?Stock.Canvas:Stock.Enamel); var khaki=a.Paint("#777654",.60f,0,id==10 || id==5?Stock.Canvas:Stock.Steel);
            var cyan=a.Paint("#669A99",.25f,0,Stock.Enamel); var copper=a.Paint("#A88153",.52f); var ochre=a.Paint("#AA8845",.65f);
            Transform Box(string name, Vector3 pos, Vector3 size, Material mat) => a.Box(t,name,pos,size,mat).transform;
            Transform Can(Vector3 pos,Vector3 size,Material mat) => a.Facet(t,"Casting",pos,size,mat).transform;
            void B(float x,float y,float z,float w,float h,float d,Material mat) => Box("Plate",new Vector3(x,y,z),new Vector3(w,h,d),mat);
            void C(float x,float y,float z,float w,float h,float d,Material mat) => Can(new Vector3(x,y,z),new Vector3(w,h,d),mat);
            void Strap(float x,float y,float z,float w,float h,float d) => B(x,y,z,w,h,d,black);
            void MedCross(float x,float y,float z,float scale)
            { B(x,y,z,scale,.32f*scale,.011f,pale); B(x,y,z,.32f*scale,scale,.014f,pale); }
            a.FitHardware(t,id);
            switch(id)
            {
                case 0: // Field dressing pouch, brass hardware and a stitched cross.
                    B(0,0,0,.79f,.49f,.31f,red); B(0,.14f,.155f,.74f,.17f,.044f,red);
                    for(int i=-1;i<=1;i+=2){Strap(i*.285f,0,.005f,.068f,.50f,.32f);B(i*.285f,-.025f,.17f,.086f,.06f,.022f,copper);}
                    MedCross(0,-.045f,.168f,.19f); break;
                case 1:
                    C(0,0,0,.37f,.72f,.37f,khaki); C(0,.27f,0,.385f,.14f,.385f,ochre);
                    C(0,.349f,0,.35f,.036f,.35f,steel); C(0,.385f,0,.13f,.051f,.13f,steel); C(0,-.34f,0,.37f,.046f,.37f,black);
                    B(0,.046f,.172f,.19f,.24f,.024f,pale); B(0,.056f,.188f,.111f,.02f,.012f,black); B(0,.056f,.188f,.02f,.102f,.012f,black);break;
                case 2:
                    var roll=Can(Vector3.zero,new Vector3(.45f,.68f,.45f),cloth); roll.localRotation=Quaternion.Euler(0,0,77);
                    for(int k=-3;k<=3;k++){var ring=Can(new Vector3(k*.081f,k*-.018f,0),new Vector3(.459f,.023f,.459f),pale);ring.localRotation=roll.localRotation;}
                    var end=Can(new Vector3(-.337f,.077f,0),new Vector3(.24f,.021f,.24f),khaki);end.localRotation=roll.localRotation;
                    Box("Fold",new Vector3(.034f,-.145f,.14f),new Vector3(.43f,.025f,.32f),pale).localRotation=Quaternion.Euler(6,-14,0);break;
                case 3: case 4: case 9:
                    if(id==4){
                        C(0,0,0,.18f,.43f,.18f,pale);C(0,.30f,0,.057f,.24f,.057f,steel);C(0,.42f,0,.21f,.04f,.21f,red);
                        C(0,-.29f,0,.043f,.19f,.043f,copper); C(0,-.44f,0,.014f,.18f,.014f,steel);
                        for(int k=-2;k<3;k++) B(-.022f,k*.055f,.089f,.075f,.012f,.008f,black);break;}
                    C(0,-.035f,0,.34f,.45f,.34f,id==3?cyan:khaki);C(0,.202f,0,.20f,.1f,.20f,steel);
                    C(0,.276f,0,.237f,.085f,.237f,id==3?red:ochre);
                    B(0,-.03f,.167f,.20f,.157f,.024f,pale);B(0,-.03f,.181f,.115f,.028f,.01f,black);break;
                case 5:
                    B(0,0,0,.63f,.44f,.24f,khaki); B(0,.20f,0,.61f,.06f,.252f,copper); B(0,-.195f,0,.61f,.06f,.252f,copper);
                    B(.01f,.00f,.128f,.40f,.25f,.017f,cloth);for(int k=0;k<3;k++)B(-.045f,.05f-.045f*k,.14f,.22f-.03f*k,.018f,.012f,black);break;
                case 6:
                    for(int k=-1;k<=1;k++){var r=Box("Offcut",new Vector3(k*.115f,k*.043f,0),new Vector3(.46f,.09f,.20f),k==0?copper:steel);
                        r.localRotation=Quaternion.Euler(3,k*37,k*18);}
                    var pipe=Can(new Vector3(.12f,.09f,.09f),new Vector3(.14f,.63f,.14f),copper);pipe.localRotation=Quaternion.Euler(32,7,-54);break;
                case 7:
                    C(0,-.01f,0,.30f,.58f,.30f,cyan);C(0,.28f,0,.33f,.10f,.33f,ochre);C(0,-.28f,0,.30f,.07f,.30f,steel);
                    B(0,-.05f,.148f,.18f,.24f,.015f,cloth);B(.01f,-.05f,.157f,.07f,.06f,.012f,red);break;
                case 8:
                    for(int q=0;q<4;q++)
                    {
                        var shard=IndustrialArt.Group(t,"Осколок",new Vector3((q-1.5f)*.048f,-.175f,(q%2-.5f)*.095f));
                        shard.localRotation=Quaternion.Euler(q%2==0?17:-14,8*q,(1.5f-q)*23);
                        float h=q==1?.46f:q==2?.32f:.217f;
                        var mineral=a.Paint(q%2==0?"#625990":"#9988C8",.12f,.18f,Stock.Enamel);
                        a.Facet(shard,"Грань",Vector3.up*(h*.5f),new Vector3(.133f,h,.143f),mineral);
                        a.Cone(shard,Vector3.up*(h+.056f),new Vector3(.14f,.174f,.15f),
                            a.Paint("#C9BDED",.11f,.27f,Stock.Enamel));
                    }
                    break;
                case 10:
                    a.Round(t,new Vector3(0,.03f,0),new Vector3(.62f,.35f,.57f),khaki);
                    B(0,-.07f,.22f,.51f,.043f,.40f,khaki);B(0,.032f,.255f,.17f,.12f,.017f,cloth);break;
                case Supplies.Flashlight:
                    a.FlashlightBody(t); break;
                default:
                    Box("Handle",Vector3.zero,new Vector3(.25f,.61f,.19f),black).localRotation=Quaternion.Euler(0,0,12);
                    Box("Jaw",new Vector3(-.06f,.31f,0),new Vector3(.25f,.23f,.16f),steel).localRotation=Quaternion.Euler(0,0,20);
                    B(.012f,.44f,0,.09f,.19f,.14f,steel);B(-.15f,.39f,0,.09f,.19f,.14f,steel);B(.03f,-.1f,.104f,.084f,.25f,.014f,copper);break;
            }
        }
    }
}
