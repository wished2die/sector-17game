using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string DepotVisualTag="083-storage-";
        bool DepotVisualStand(Transform owner,Vector3 probe,float reach,out Vector3 feet)
        {
            feet=default;
            if(!owner||!Physics.Raycast(probe,Vector3.down,out var h,reach,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                !h.collider.transform.IsChildOf(owner)||h.collider is CharacterController||h.normal.y<.72f)return false;
            feet=h.point+Vector3.up*.075f;
            float radius=controller.radius+.015f;
            return !Physics.CheckCapsule(feet+Vector3.up*radius,feet+Vector3.up*(controller.height-radius),radius,
                1<<8,QueryTriggerInteraction.Ignore);
        }
        BoxCollider DepotVisualLeaf(StorageDepotAccess gate)
        {
            if(!gate)return null;
            return gate.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c=>c.transform.parent==gate.transform&&
                Mathf.Abs(c.transform.localScale.x-6.4f)<.015f&&Mathf.Abs(c.transform.localScale.y-2.84f)<.015f);
        }
        bool DepotVisualGateReady(StorageDepotAccess gate)
        {
            var leaf=DepotVisualLeaf(gate);
            return gate&&gate.Gate!=null&&gate.Gate.Open&&leaf&&!leaf.enabled&&leaf.transform.localPosition.y>3.94f;
        }
        bool DepotVisualGatePair(StorageDepotAccess gate,Vector3 feet,bool open)
        {
            var leaf=DepotVisualLeaf(gate);if(!leaf||gate.Gate==null||gate.Gate.Open!=open)return false;
            Physics.SyncTransforms();
            var direction=interior.Structure.forward;
            var eyeAt=feet+Vector3.up*1.35f;
            bool ray=Physics.Raycast(eyeAt,direction,out var rayHit,5.2f,1<<8,QueryTriggerInteraction.Ignore);
            float radius=Mathf.Max(.20f,controller.radius-.012f);
            Vector3 low=feet+Vector3.up*(radius+.025f),high=feet+Vector3.up*(controller.height-radius-.025f);
            bool sweep=Physics.CapsuleCast(low,high,radius,direction,out var bodyHit,5.2f,1<<8,QueryTriggerInteraction.Ignore);
            bool correct=open?!leaf.enabled&&!ray&&!sweep:leaf.enabled&&ray&&sweep&&rayHit.collider==leaf&&bodyHit.collider==leaf;
            Debug.Log($"Storage visual paired gate open={open} leafEnabled={leaf.enabled} leafY={leaf.transform.localPosition.y:F3} ray={ray} rayCollider={(ray?rayHit.collider.name:"none")} capsule={sweep} capsuleCollider={(sweep?bodyHit.collider.name:"none")} actualFeet={feet} height={controller.height:F2} radius={radius:F2}");
            return correct;
        }
        // Capture existing game geometry and actual current local light state. No
        // new lights, no camera exposure override, no clock/weather manipulation.
        IEnumerator DepotVisualFrame(string name,Transform owner,Vector3 probe,float reach,Vector3 aim,float expectedEV,
            StorageDepotAccess gate=null,bool open=false)
        {
            Vector3 oldFeet=PlayerPosition;float oldYaw=yaw,oldPitch=pitch,oldClock=clock;
            int oldWeather=weatherOverride,oldMask=eye.cullingMask;bool oldCapture=captureWeaponPose;
            var originalRoom=interior;Texture2D image=null;
            try{
                captureWeaponPose=true;eye.cullingMask=oldMask&~(1<<11);noticeUntil=0;
                Physics.SyncTransforms();
                bool supported=DepotVisualStand(owner,probe,reach,out var feet);
                Check(supported,"Storage visual "+name+": real collider floor and clear standing capsule");
                if(!supported)yield break;
                Teleport(feet,0);ReclamationLook(aim);Physics.SyncTransforms();UpdateAmbience();
                bool actual=controller.enabled&&Vector3.Distance(feet,PlayerPosition)<.20f&&
                    Vector3.Dot(eye.transform.forward,(aim-eye.transform.position).normalized)>.995f&&
                    ReferenceEquals(originalRoom,interior)&&clock==oldClock&&weatherOverride==oldWeather;
                Check(actual,"Storage visual "+name+": real supported gameplay eye and correct aim, unchanged clock/weather");
                if(!actual)yield break;
                bool local=float.IsNaN(expectedEV)?float.IsNaN(s17Lighting.CurrentDepotExposureEV)&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-s17Lighting.CurrentUnadaptedDepotEV)<.075f:
                    StorageDepotActive&&Mathf.Abs(s17Lighting.CurrentDepotExposureEV-expectedEV)<.075f&&
                    Mathf.Abs(s17Lighting.CurrentExposureEV-expectedEV)<.075f;
                Check(local,$"Storage visual {name}: actual local eye exposure {(float.IsNaN(expectedEV)?"outside":expectedEV.ToString("F2"))}; localEV={s17Lighting.CurrentDepotExposureEV:F2}, gameplayEV={s17Lighting.CurrentExposureEV:F2}");
                if(gate){
                    bool correct=DepotVisualGatePair(gate,feet,open);
                    Check(correct,"Storage visual "+name+": same supported eye/standing capsule physically "+(open?"clear through open leaf":"blocked by closed leaf"));
                    if(!correct)yield break;
                }
                string png=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"Clean-views",name+".png");
                var startedUtc=DateTime.UtcNow;
                yield return SaveSettledCleanView(name);
                image=new Texture2D(2,2,TextureFormat.RGB24,false);
                bool decoded=File.Exists(png)&&File.GetLastWriteTimeUtc(png)>=startedUtc.AddSeconds(-1)&&
                    ImageConversion.LoadImage(image,File.ReadAllBytes(png),false)&&image.width==1440&&image.height==810;
                if(!decoded){Check(false,"Storage visual "+name+": fresh actual captured PNG unreadable");yield break;}
                var px=image.GetPixels32();var rank=new int[256];int n=0,readable=0,white=0,pink=0;double sum=0;
                // Same actual 8-bit central ROI thresholds as V8/V9, unmodified.
                for(int yy=40;yy<770;yy+=8)for(int xx=72;xx<1368;xx+=8){
                    var c=px[yy*1440+xx];int l=(54*c.r+183*c.g+19*c.b)/256;
                    rank[l]++;sum+=l;n++;if(l>=12)readable++;
                    if(c.r>=250&&c.g>=250&&c.b>=250)white++;
                    if(c.r>=225&&c.b>=225&&c.g<=25)pink++;
                }
                int p90=0,count=0;for(int i=0;i<256;i++){count+=rank[i];if(count>=n*.9f){p90=i;break;}}
                double mean=sum/Math.Max(1,n);
                Debug.Log($"Storage actual PNG {name} ROI n={n} mean={mean:F2} p90={p90} readable={readable}/{n} near-white={white}/{n} error-magenta={pink}/{n} localEV={s17Lighting.CurrentDepotExposureEV:F2} gameplayEV={s17Lighting.CurrentExposureEV:F2} clock={clock:F2} weather={weatherOverride}");
                Check(n>0&&mean>=8&&p90>=20&&readable>=n*.12f&&white<=n*.15f&&pink<=Math.Max(2,n/1000),
                    "Storage visual "+name+": actual HDRP game frame readable without broad black/white clipping or error-magenta");
            }finally{
                if(image)Destroy(image);eye.cullingMask=oldMask;
                Teleport(oldFeet,oldYaw);pitch=oldPitch;eye.transform.localRotation=Quaternion.Euler(oldPitch,0,0);
                Physics.SyncTransforms();captureWeaponPose=oldCapture;UpdateAmbience();
            }
        }
        IEnumerator DepotVisualSurface(Vector3 center)
        {
            if(!world.DepotSupportParcel(0,out var planned,out float rampX)){Check(false,"Storage visual central parcel plan absent");yield break;}
            world.LoadAround(planned,true);Physics.SyncTransforms();
            var parcel=generated.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="rt_storage_depot_0");
            if(!parcel){Check(false,"Storage visual actual surface vestibule absent");yield break;}
            // Real natural approach just outside the actual chosen ramp; not a
            // floating overview. Stay on the same parcel, before the front edge.
            Vector3 approach=parcel.TransformPoint(new Vector3(rampX,0,-23.65f));
            approach.y=world.Height(approach.x,approach.z)+1.4f;
            yield return DepotVisualFrame(DepotVisualTag+"surface-approach",parcel.parent,approach,3.8f,
                parcel.TransformPoint(new Vector3(0,2.1f,-4.8f)),float.NaN);
            // Second real view from the actual supported slab in front of vestibule.
            yield return DepotVisualFrame(DepotVisualTag+"surface-vestibule",parcel,
                parcel.TransformPoint(new Vector3(0,1.25f,-12)),2.0f,
                parcel.TransformPoint(new Vector3(0,2.0f,-1.7f)),float.NaN);
        }
        IEnumerator DepotVisualGate(Interior room,StorageDepotAccess gate,bool open)
        {
            var t=room.Structure;
            // Precisely the same floor point, view direction and body sweep
            // for before/after. Only actual card/fuse/power/reader progression
            // may change light and gate state.
            yield return DepotVisualFrame(DepotVisualTag+(open?"gate-open":"gate-closed"),t,
                t.TransformPoint(new Vector3(0,1.35f,61.8f)),2.0f,
                t.TransformPoint(new Vector3(0,1.5f,65.6f)),open?4.2f:3.6f,gate,open);
        }
        IEnumerator DepotVisualEmergency(Interior room,StorageDepotAccess device,bool power)
        {
            if(!room.IsStorageDepotTunnels||!device||!device.Use){Check(false,"Storage visual emergency actual device absent");yield break;}
            var t=room.Structure;
            Vector3 local=power?new Vector3(12.5f,1.30f,52):new Vector3(-12.5f,1.30f,15);
            // Camera stands on the ordinary room centre, looking at the same
            // genuine emergency credential / cabinet the real F ray uses.
            yield return DepotVisualFrame(DepotVisualTag+(power?"power-emergency":"card-emergency"),t,
                t.TransformPoint(local),2.0f,device.Use.transform.position+Vector3.up*.18f,3.6f);
        }
        IEnumerator DepotVisualDeep(Interior room,Interaction crate)
        {
            if(!crate){Check(false,"Storage visual actual deep loot absent");yield break;}
            var owner=crate.transform;
            while(owner&&owner!=room.Structure&&!owner.name.StartsWith("rt_storage_tunnel_room_",StringComparison.Ordinal))owner=owner.parent;
            if(!owner||owner==room.Structure){Check(false,"Storage visual deep actual side room absent");yield break;}
            // At room centre the local powered-room optical blend is exactly
            // evaluated in normal gameplay, facing the real persistent crate.
            yield return DepotVisualFrame(DepotVisualTag+"deep-loot",room.Structure,
                owner.TransformPoint(new Vector3(0,1.30f,0)),2.0f,crate.transform.position+Vector3.up*.18f,5.25f);
            var t=room.Structure;
            yield return DepotVisualFrame(DepotVisualTag+"deep-hall",t,
                t.TransformPoint(new Vector3(0,1.30f,84)),2.0f,t.TransformPoint(new Vector3(0,1.6f,112)),4.2f);
        }
    }
}
