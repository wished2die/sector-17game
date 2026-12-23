using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Exercises the same B3 inmate, real lenses, render target and live tablet
        // used by a player. No screenshot is substituted for a delivered frame.
        void VerifyShyCctv()
        {
            const string tag="SCP-096 CCTV: ";
            if(!verifying || !SaveDisk.TestMode || !started){Check(false,tag+"disposable expedition required");return;}
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){
                Debug.Log("SCP-096 CCTV: no graphics device, real camera render not tested.");return;
            }
            bool oldPower=relayDown;float oldBlackout=blackout;
            int oldIndex=feedIndex;bool moved=false;
            try{
                MoveTo(Location.Vault,"096-cctv-check/vault");moved=true;
                var room=interior;var inmate=room.Creatures.Find(c=>c && c.Code=="096");
                int selected=room.Feeds.FindIndex(f=>f.Label=="Галерея · изолятор 02");
                Check(inmate && selected>0,tag+"freight vault contains a live SCP-096 and an optional corridor channel");
                if(!inmate || selected<=0)return;
                Physics.SyncTransforms();
                var capsule=inmate.GetComponent<CharacterController>(); var rig=inmate.GetComponentInChildren<Shy096Rig>();
                Check(capsule && rig && Mathf.Abs(capsule.height-4f)<.03f && inmate.Face.y-inmate.Position.y>3.25f &&
                    Physics.Raycast(inmate.Position+Vector3.up*.3f,Vector3.up,out var ceiling,7f,1<<8,QueryTriggerInteraction.Ignore) &&
                    ceiling.point.y-inmate.Position.y>Shy096Rig.StandingHeight+.14f,tag+"isolation bay has clearance above the four-metre standing figure and its visible face");
                relayDown=false;blackout=0;
                void FrameNow(){nextFeed=0;Physics.SyncTransforms();RefreshSecurity();}
                bool Calm()=>inmate.ShyPhase==Shy096Phase.Calm && inmate.ShyTarget==null;

                Open(Panel.Tablet);feedIndex=selected;FrameNow();
                Check(Calm(),tag+"a camera connected to a closed display does not register a viewer");
                OpenResearchFeeds();FrameNow();
                Check(panel==Panel.Security && feedIndex==0 && feedTexture && feedTexture.IsCreated() &&
                    feedCamera && !inmate.ShownShyFace(feedCamera) && Calm(),
                    tag+"the default cargo channel renders without observing an inmate outside its frame");
                feedIndex=selected;relayDown=true;FrameNow();
                Check(Calm(),tag+"relay off suppresses capture");relayDown=false;
                blackout=2;FrameNow();
                Check(Calm(),tag+"blackout suppresses capture");blackout=0;

                var lens=room.Feeds[selected].Lens;
                FrameNow();
                Check(Calm() && !inmate.ShownShyFace(feedCamera),tag+"a closed steel box is never a live camera view");
                // Exercise the same real optics after a breach, not through the new opaque containment wall.
                var body=inmate.GetComponent<CharacterController>();body.enabled=false;
                var breach=lens.position+lens.forward*4.8f;
                inmate.transform.position=new Vector3(breach.x,room.Structure.position.y+.04f,breach.z);
                var toward=lens.position-inmate.Position;toward.y=0;inmate.transform.rotation=Quaternion.LookRotation(toward);
                body.enabled=true;Physics.SyncTransforms();
                Vector3 mid=Vector3.Lerp(lens.position,inmate.Face,.54f);
                var screen=art.Box(room.Structure,"Непрозрачная тестовая ширма",room.Structure.InverseTransformPoint(mid),
                    new Vector3(.42f,1.35f,1.17f),art.Concrete,true);
                FrameNow();
                Check(feedCamera && !inmate.ShownShyFace(feedCamera) && Calm(),
                    tag+"opaque material between the actual security lens and the face blocks observation");
                screen.SetActive(false);Destroy(screen);Physics.SyncTransforms();
                Quaternion oldRotation=inmate.transform.rotation;
                inmate.transform.rotation*=Quaternion.Euler(0,180,0);FrameNow();
                Check(!inmate.ShownShyFace(feedCamera) && Calm(),tag+"the back of the head on live CCTV is harmless");
                inmate.transform.rotation=oldRotation;FrameNow();
                Check(inmate.ShyPhase==Shy096Phase.Distress && inmate.ShyTarget==this,
                    tag+"the real corridor channel sees the breached inmate outside containment and claims only its operator during solo pause");
            }finally{
                if(moved){Open(null);Leave();}feedIndex=oldIndex;nextFeed=0;
                relayDown=oldPower;blackout=oldBlackout;
            }
        }
    }
}
