using UnityEngine;

namespace Sector17
{
    internal static partial class FactionVisuals
    {
        // These are catalogue IDs, not stand-ins. The same definition supplies the model, audio and game stats.
        static class IssueTable
        {
            static readonly string[] codes={"rifle_issued","smg_modern","rifle_marksman","smg_compact",
                "rifle_salvage","shotgun_pump","crossbow_field","crossbow_mini"};
            internal static readonly RangedItem[] Weapons=Resolve();
            static RangedItem[] Resolve(){
                var result=new RangedItem[codes.Length];
                for(int i=0;i<codes.Length;i++){
                    foreach(var item in RangedCatalog.All)if(item.Code==codes[i]){result[i]=item;break;}
                    if(string.IsNullOrEmpty(result[i].Code))throw new System.InvalidOperationException("Missing field issue: "+codes[i]);
                }
                return result;
            }
        }
        internal static RangedItem Issue(FactionId side,int variant)=>IssueTable.Weapons[2*(int)side+(variant&1)];
    }

    internal sealed partial class FactionNpcRig
    {
        internal RangedItem Weapon {get; private set;}
        internal FieldWeaponRig Held {get; private set;}
        internal Transform Muzzle => Held?Held.Front:null;
        Vector3 visualTarget;float lastShot=-999f,lastPhase;bool lastMoving;
        static readonly Vector3 PalmOffset=new Vector3(0,-.279f,.033f);
        internal void Equip(IndustrialArt art,RangedItem item){
            Weapon=item;
            var mount=IndustrialArt.Group(transform,"Issued / "+item.Code,Vector3.zero);
            // Uses the same exterior meshes, moving joints and authored sockets as the player's inventory.
            RangedArt.Build(art,mount,item);
            Held=mount.GetComponent<FieldWeaponRig>();
            mount.localScale=Vector3.one*(item.Family==RangedFamily.Smg?.93f:.84f);
            PoseHeld(0,false);
        }

        // Imported bodies use a separate cosmetic display. Keep the existing authored rig,
        // its transform, its markers and all original animated child transforms intact.
        // This is a renderer-only scale; the gameplay reference is deliberately not resized.
        Transform importedHeldDisplay,displayOriginalFront,displayOriginalFrontParent;
        MeshRenderer[] displaySource,displayProxy;
        Vector3 displayOriginalScale,displayOriginalFrontLocal;
        float importedDisplayFactor=1f;
        internal float ImportedDisplayFactor=>importedDisplayFactor;
        internal bool ImportedDisplayAnchorsIntact=>!importedHeldDisplay||
            (Held&&Held.Front==displayOriginalFront&&Held.Front&&Held.Front.parent==displayOriginalFrontParent&&
             (Held.Front.localPosition-displayOriginalFrontLocal).sqrMagnitude<.0000001f&&
             (Held.transform.localScale-displayOriginalScale).sqrMagnitude<.0000001f);

        void ConfigureImportedHeldDisplay()
        {
            if(!HasImportedVisual||!Held||!Held.Front||importedHeldDisplay)return;
            var mount=Held.transform;
            // Measured cosmetic shell dimensions, not catalog/physical characteristics.
            var source=mount.GetComponentsInChildren<MeshRenderer>(true);
            var active=new System.Collections.Generic.List<MeshRenderer>(source.Length);
            var inverse=Quaternion.Inverse(mount.rotation);Bounds box=default;bool first=true;
            foreach(var renderer in source){
                if(!renderer||!renderer.enabled)continue;
                var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                active.Add(renderer);
                var b=filter.sharedMesh.bounds;var m=filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++){
                    var corner=b.center+Vector3.Scale(b.extents,new Vector3(
                        (i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var v=inverse*(m.MultiplyPoint3x4(corner)-mount.position);
                    if(first){box=new Bounds(v,Vector3.zero);first=false;}else box.Encapsulate(v);
                }
            }
            if(first||active.Count==0)return;
            float metres=Mathf.Max(box.size.x,Mathf.Max(box.size.y,box.size.z));
            const float BodyMetres=1.8f,Fraction=.62f;
            float limit=BodyMetres*Mathf.Abs(transform.lossyScale.y)*Fraction;
            float ratio=Mathf.Min(1f,limit/Mathf.Max(.001f,metres));
            if(ratio>=.999f)return; // retain already compact visual shells unchanged
            displayOriginalFront=Held.Front;displayOriginalFrontParent=Held.Front.parent;
            displayOriginalFrontLocal=Held.Front.localPosition;displayOriginalScale=mount.localScale;
            var node=IndustrialArt.Group(mount,"Imported NPC / cosmetic item display",Vector3.zero);
            node.localScale=Vector3.one*ratio;
            var copies=new MeshRenderer[active.Count];
            try{
                for(int i=0;i<active.Count;i++){
                    var original=active[i];var originalFilter=original.GetComponent<MeshFilter>();
                    var child=IndustrialArt.Group(node,"Cosmetic "+original.name,Vector3.zero);
                    child.gameObject.layer=original.gameObject.layer;
                    child.gameObject.AddComponent<MeshFilter>().sharedMesh=originalFilter.sharedMesh;
                    var rr=copies[i]=child.gameObject.AddComponent<MeshRenderer>();
                    rr.sharedMaterials=original.sharedMaterials;
                    rr.shadowCastingMode=original.shadowCastingMode;rr.receiveShadows=original.receiveShadows;
                    rr.lightProbeUsage=original.lightProbeUsage;rr.reflectionProbeUsage=original.reflectionProbeUsage;
                    rr.renderingLayerMask=original.renderingLayerMask;
                    rr.motionVectorGenerationMode=original.motionVectorGenerationMode;
                    rr.allowOcclusionWhenDynamic=original.allowOcclusionWhenDynamic;
                    rr.sortingLayerID=original.sortingLayerID;rr.sortingOrder=original.sortingOrder;
                }
                importedHeldDisplay=node;displaySource=active.ToArray();displayProxy=copies;importedDisplayFactor=ratio;
                SyncImportedHeldDisplay();
                foreach(var renderer in displaySource)renderer.enabled=false;
                if(SaveDisk.TestMode)Debug.Log($"Faction NPC cosmetic {VisualRole}: original span={metres:F4} display factor={ratio:F4} limit={limit:F4} unchanged anchor={ImportedDisplayAnchorsIntact}");
            }catch(System.Exception e){
                // Failed cosmetic setup keeps the original visually and functionally intact.
                foreach(var renderer in active)if(renderer)renderer.enabled=true;
                node.gameObject.SetActive(false);Destroy(node.gameObject);
                importedHeldDisplay=null;displaySource=null;displayProxy=null;importedDisplayFactor=1;
                Debug.LogWarning("Faction NPC cosmetic display failed: "+e.Message);
            }
        }

        // Copy only visual transforms from the original rig after its normal pose evaluation.
        // The source transforms remain where gameplay put them. No allocations per frame.
        void SyncImportedHeldDisplay()
        {
            if(!importedHeldDisplay||displaySource==null||displayProxy==null)return;
            var mount=Held.transform;var inverse=Quaternion.Inverse(mount.rotation);var ms=mount.lossyScale;
            for(int i=0;i<displaySource.Length;i++){
                var original=displaySource[i];var proxy=displayProxy[i];if(!original||!proxy)continue;
                var a=original.transform;var b=proxy.transform;var scale=a.lossyScale;
                b.localPosition=mount.InverseTransformPoint(a.position);
                b.localRotation=inverse*a.rotation;
                b.localScale=new Vector3(scale.x/ms.x,scale.y/ms.y,scale.z/ms.z);
                bool visible=a.gameObject.activeInHierarchy;
                if(proxy.enabled!=visible)proxy.enabled=visible;
            }
        }

        Vector3 ImportedDisplayHandPoint(Vector3 source)=>importedHeldDisplay?
            importedHeldDisplay.TransformPoint(Held.transform.InverseTransformPoint(source)):source;

        // Visual presentation only. Hit authority, targets, timing and damage stay with the simulation.
        internal void PresentShot(Vector3 worldTarget){
            if(!Held)return;
            lastShot=Time.time;visualTarget=worldTarget;
            var face=Vector3.ProjectOnPlane(worldTarget-transform.position,Vector3.up);
            if(face.sqrMagnitude>.0001f)transform.rotation=Quaternion.LookRotation(face);
            PoseHeld(lastPhase,lastMoving);
        }
        void PoseHeld(float phase,bool moving){
            lastPhase=phase;lastMoving=moving;if(!Held)return;
            var mount=Held.transform;float elapsed=Mathf.Max(0,Time.time-lastShot),wave=Mathf.Sin(phase);
            float aim=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.75f,elapsed));
            float kick=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.145f));
            var chest=joints[1];var home=new Vector3(.112f,.157f+(moving?.009f*wave:0),.223f);
            var ready=new Vector3(.104f,.319f,.18f);
            mount.position=chest.TransformPoint(Vector3.Lerp(home,ready,aim));
            var carried=transform.rotation*Quaternion.Euler(17+wave*(moving?2.3f:.6f),-26,-8);
            mount.rotation=carried;
            if(aim>0){
                Vector3 ray=visualTarget-mount.position;
                if(ray.sqrMagnitude>.02f){
                    var sight=Quaternion.LookRotation(ray,Vector3.up);
                    mount.rotation=sight;
                    if(Muzzle){
                        Vector3 line=visualTarget-Muzzle.position;
                        if(line.sqrMagnitude>.01f)sight=Quaternion.FromToRotation(mount.forward,line.normalized)*sight;
                    }
                    mount.rotation=Quaternion.Slerp(carried,sight,aim);
                }
            }
            mount.position-=mount.forward*(.035f*kick);
            mount.rotation*=Quaternion.Euler(-2.2f*kick,0,.7f*kick);
            bool cross=Weapon.Family==RangedFamily.Crossbow;
            float cycle=Mathf.Clamp01(elapsed/Mathf.Max(.08f,Weapon.Interval));
            float load=cross&&elapsed<Weapon.Interval?Mathf.Clamp01(elapsed/Weapon.Interval):0;
            Held.Animate(cycle,kick,load,0,cross&&load>0&&load<.64f?0:Weapon.Capacity,Time.deltaTime);
            // Original support socket follows the pump/cord. Skin hands, not the gun shell, follow the sockets.
            SyncImportedHeldDisplay();
            PoseArm(5,ImportedDisplayHandPoint(mount.TransformPoint(new Vector3(.014f,-.044f,-.022f))),1);
            PoseArm(3,ImportedDisplayHandPoint(Held.Support?Held.Support.position:mount.TransformPoint(new Vector3(-.045f,.021f,.23f))),-1);
        }
        void PoseArm(int index,Vector3 hand,float side){
            var upper=joints[index];var fore=joints[index+1];var chest=joints[1];
            upper.localRotation=Quaternion.identity;fore.localRotation=Quaternion.identity;
            Vector3 shoulder=upper.position,rest=fore.position-shoulder,dist=hand-shoulder;
            if(dist.sqrMagnitude<.00001f)return;
            float a=rest.magnitude,b=fore.TransformVector(PalmOffset).magnitude;
            float len=Mathf.Clamp(dist.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);var dir=dist.normalized;
            Vector3 pole=Vector3.ProjectOnPlane(chest.right*side*.75f-chest.up*.85f-chest.forward*.14f,dir);
            if(pole.sqrMagnitude<.00001f)pole=Vector3.ProjectOnPlane(chest.forward,dir);
            float along=(a*a-b*b+len*len)/(2*len);
            var elbow=shoulder+dir*along+pole.normalized*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(rest,elbow-shoulder)*upper.rotation;
            Vector3 target=shoulder+dir*len-fore.position;
            if(target.sqrMagnitude>.000001f)fore.rotation=Quaternion.FromToRotation(fore.TransformVector(PalmOffset),target)*fore.rotation;
        }
    }
}
