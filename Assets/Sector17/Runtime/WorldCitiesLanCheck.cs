using System;
using System.Collections;
using System.Linq;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string UrbanLanQa="079 city LAN: ";
        BranchDoorLeaf UrbanQaLeaf(string key)=>branchDoorRegistry.TryGetValue(key,out var d)&&d&&d.gameObject.activeInHierarchy&&d.Solid?d:null;
        static string UrbanQaParcel(UrbanLot b)=>"urban-house/"+b.City+"/"+b.Id+"/";
        static Quaternion UrbanQaClosed(BranchDoorLeaf d)=>d.transform.rotation*Quaternion.Euler(0,-d.Angle,0);
        static Vector3 UrbanQaCenter(BranchDoorLeaf d,float angle)=>d.transform.position+UrbanQaClosed(d)*Quaternion.Euler(0,angle,0)*d.Solid.center;
        static bool UrbanQaBlocksCenter(BranchDoorLeaf d)
        {
            var normal=UrbanQaClosed(d)*Vector3.forward;var center=UrbanQaCenter(d,0);
            Physics.SyncTransforms();return d.Solid.Raycast(new Ray(center-normal*.7f,normal),out _,1.4f);
        }
        // Both floor and capsule are real physics. Disable only this client's own controller
        // for its probe (not the door, world geometry, or host's collision checks).
        bool UrbanQaFoot(Vector3 sample,float baseY,out Vector3 foot)
        {
            foot=default;bool enabled=controller.enabled;controller.enabled=false;
            try{
                sample.y=baseY+1.35f;
                if(!Physics.Raycast(sample,Vector3.down,out var hit,2.7f,NoclipGroundMask,QueryTriggerInteraction.Ignore)||
                    hit.normal.y<.65f||Mathf.Abs(hit.point.y-baseY)>1.15f||hit.collider is CharacterController)return false;
                foot=hit.point+Vector3.up*.085f;
                float r=controller.radius+.025f;
                return ExteriorAllows(foot,PlayerBoundaryMargin)&&
                    !Physics.CheckCapsule(foot+Vector3.up*(r+.035f),foot+Vector3.up*(1.76f-r),r,NoclipGroundMask,QueryTriggerInteraction.Ignore);
            }finally{controller.enabled=enabled;}
        }
        bool UrbanQaPlaceAndAim(BranchDoorLeaf door,float distance,bool press)
        {
            if(!door)return false;
            var at=door.Solid.bounds.center;float baseY=at.y-door.Solid.size.y*.5f;
            var normal=Vector3.ProjectOnPlane(door.transform.forward,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,normal);
            var old=PlayerPosition;float oldYaw=yaw;
            foreach(float dist in new[]{distance,Mathf.Max(1.6f,distance-.35f),Mathf.Min(3.08f,distance+.35f)})
            foreach(int sign in new[]{1,-1})foreach(float side in new[]{0f,.35f,-.35f,.7f,-.7f})
            {
                if(!UrbanQaFoot(at+normal*(sign*dist)+right*side,baseY,out var foot))continue;
                var target=at-foot;Teleport(foot,Mathf.Atan2(target.x,target.z)*Mathf.Rad2Deg);
                var look=at-eye.transform.position;
                pitch=-Mathf.Atan2(look.y,new Vector2(look.x,look.z).magnitude)*Mathf.Rad2Deg;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);Physics.SyncTransforms();
                var aimed=FindInteraction(false);
                if(aimed&&aimed==door.GetComponent<Interaction>()){
                    UpdateLanPose();if(press)AdvanceInteraction(aimed,true,true,.02f);
                    return true;
                }
            }
            Teleport(old,oldYaw);Physics.SyncTransforms();return false;
        }
        IEnumerator VerifyWorldCitiesLan(bool host)
        {
            if(!SaveDisk.TestMode||!verifying||lan!=null){Check(false,UrbanLanQa+"isolated QA only");yield break;}
            int port=0;foreach(var arg in Environment.GetCommandLineArgs())if(arg.StartsWith("-sector17-lan-port=",StringComparison.Ordinal))int.TryParse(arg.Substring(19),out port);
            if(port<1024||port>65535){Check(false,UrbanLanQa+"explicit loopback port required");yield break;}
            string previousDir=SaveDisk.SlotTestDirectory;
            string isolated=Path.Combine(Application.temporaryCachePath,"PlayerCheck","UrbanLAN-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=isolated;
            bool originalCreative=creativeMode;
            const int seed=781433;
            const string token="UC079_",keyToken=token+"KEY=";
            string key=null;Vector3 parcelCenter=default;
            LanPeer Remote()=>LanRoster.FirstOrDefault(x=>x.Id!=LanSelfId);
            bool Chat(string text)=>lanLines.Exists(x=>x.Body==token+text);
            bool HasKey()=>lanLines.Exists(x=>x.Body.StartsWith(keyToken,StringComparison.Ordinal));
            bool Near(BranchDoorLeaf d)=>Remote()!=null&&Remote().Area==0&&Remote().Space=="0"&&lan.CarPoseFresh(Remote())&&
                Vector3.Distance(Remote().Position+Vector3.up*1.1f,d.Solid.bounds.center)<=3.55f;
            bool OpenLeaf(BranchDoorLeaf d)=>d&&!d.IsMoving&&Mathf.Abs(d.Angle)>90&&Mathf.Abs(BranchDoorAngle(key))>90&&!UrbanQaBlocksCenter(d);
            bool ShutLeaf(BranchDoorLeaf d)=>d&&!d.IsMoving&&Mathf.Abs(d.Angle)<.05f&&BranchDoorAngle(key)==0&&UrbanQaBlocksCenter(d);
            IEnumerator Wait(Func<bool> done,float seconds=30){double end=Time.realtimeSinceStartupAsDouble+seconds;while(!done()&&Time.realtimeSinceStartupAsDouble<end)yield return null;}
            double sentAt=-10;
            IEnumerator Send(string message){while(Time.realtimeSinceStartupAsDouble-sentAt<.60)yield return null;sentAt=Time.realtimeSinceStartupAsDouble;
                bool sent=LanSendText(token+message);Debug.Log($"{UrbanLanQa}send {message}={sent}, pos={PlayerPosition} key={key}");
                if(!sent)Check(false,UrbanLanQa+"handshake send "+message);}
            bool Assert(bool ok,string label){Check(ok,UrbanLanQa+label);return ok;}
            IEnumerator Hope(string message,Func<bool> real,float seconds=45){
                yield return Wait(()=>Chat(message)&&real(),seconds);
                var peer=Remote();Debug.Log($"{UrbanLanQa}await {message} chat={Chat(message)} actual={real()} remote={peer?.Position} area={peer?.Area} key={key} angle={(key==null?0:BranchDoorAngle(key))}");}
            // Actual production host-approved TP is used for cross-world positioning;
            // fixture only walks/warps a few metres at a time afterward, within normal gates.
            IEnumerator TravelToHost(){var to=Remote();bool requested=to!=null&&lan.RequestSelfTeleport(to.Id);
                yield return Wait(()=>to!=null&&Vector3.Distance(PlayerPosition,to.Position)<4.0f,20);
                Debug.Log($"{UrbanLanQa}host-approved TP requested={requested} result={lan.LastTeleportResult} pos={PlayerPosition} remote={to?.Position}");}
            try{
                if(host){
                    verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                    verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=6;verifyNoStarterBase=true;
                    bool startedWorld=OpenWildFixture(1,seed)&&state.worldLayoutVersion==6&&state.noStarterBase&&world.UrbanPlan!=null;
                    if(!Assert(startedWorld,"real isolated V6 expedition"))yield break;
                    creativeMode=true; // explicit test fixture authorization for production TP, not a bypass of door gates.
                    Vector3 origin=PlayerPosition;BranchDoorLeaf door=null;
                    foreach(var lot in world.UrbanPlan.Buildings.Where(b=>!b.Dungeon&&b.Kind==UrbanBuildingKind.RowHouse).OrderBy(b=>(b.Center-new Vector2(origin.x,origin.z)).sqrMagnitude).Take(5)){
                        parcelCenter=new Vector3(lot.Center.x,lot.Base+.10f,lot.Center.y);
                        world.LoadAround(parcelCenter,true);Physics.SyncTransforms();
                        var choices=branchDoorRegistry.Where(x=>x.Key.StartsWith(UrbanQaParcel(lot),StringComparison.Ordinal)&&x.Value&&x.Value.gameObject.activeInHierarchy&&x.Value.Solid&&Mathf.Abs(x.Value.Solid.bounds.min.y-lot.Base)<.6f).OrderBy(x=>x.Key).ToArray();
                        foreach(var found in choices){
                            var d=found.Value;
                            // Restrict selection to ground-floor portals on the exterior facade.
                            Vector3 v=Quaternion.Inverse(Quaternion.Euler(0,lot.Yaw,0))*(d.Solid.bounds.center-parcelCenter);
                            if(Mathf.Abs(v.x)<lot.Size.x*.5f-1.0f&&Mathf.Abs(v.z)<lot.Size.y*.5f-1.0f)continue;
                            if(Mathf.Abs(d.Angle)>.05f||!UrbanQaBlocksCenter(d)||!UrbanQaPlaceAndAim(d,2.75f,false))continue;
                            door=d;key=found.Key;break;
                        }
                        if(door)break;
                    }
                    if(!Assert(door&&key!=null&&ShutLeaf(door),"selected real loaded planned parcel exterior solid leaf"))yield break;
                    if(!Assert(LanHost(port),"host starts rev13 session"))yield break;
                    Debug.Log("Sector17 URBAN LAN host ready "+port+" key="+key+" parcel="+parcelCenter);
                    yield return Wait(()=>Remote()!=null&&lanBodies.Count==1,120);
                    if(!Assert(Remote()!=null,"actual independent guest joined"))yield break;
                    int peerId=Remote().Id,role=Remote().Origin;
                    yield return Send("KEY="+key);
                    yield return Hope("NEAR",()=>Near(door),60);
                    if(!Assert(Chat("NEAR")&&Near(door)&&ShutLeaf(door),"guest fresh canonical pose beside real registered leaf"))yield break;
                    yield return Send("CAN_OPEN");
                    yield return Hope("OPENED",()=>OpenLeaf(door),30);
                    if(!Assert(Chat("OPENED")&&OpenLeaf(door)&&Mathf.Abs(lan.UrbanDoorAngle(key))>90,"guest F opens actual host leaf, removes center collision and publishes signed angle"))yield break;
                    float firstAngle=door.Angle;
                    // The guest now stands inside the open leaf's closing arc. Compute the
                    // exact same oriented box as BranchDoorLeaf, not a mocked occupancy callback.
                    Quaternion sweepRot=UrbanQaClosed(door)*Quaternion.Euler(0,firstAngle*.5f,0);
                    Vector3 sweepCenter=UrbanQaCenter(door,firstAngle*.5f);
                    Vector3 half=door.Solid.size*.5f+new Vector3(.02f,.01f,.025f);
                    bool Obstructed()=>BranchDoorRemoteOccupied(sweepCenter,sweepRot,half);
                    yield return Hope("BLOCK",()=>Near(door)&&Obstructed(),35);
                    if(!Assert(Chat("BLOCK")&&Near(door)&&Obstructed(),"host sees actual remote capsule in oriented closing arc"))yield break;
                    yield return Send("CAN_BLOCK");
                    yield return Hope("BLOCK_DENIED",()=>OpenLeaf(door),25);
                    if(!Assert(Chat("BLOCK_DENIED")&&OpenLeaf(door)&&door.Angle==firstAngle,"remote obstruction rejects close and keeps host solid angle"))yield break;
                    yield return Hope("CLEAR",()=>Near(door)&&!Obstructed(),35);
                    if(!Assert(Chat("CLEAR")&&Near(door)&&!Obstructed(),"remote left swept arc with fresh accepted pose"))yield break;
                    yield return Send("CAN_CLOSE");
                    yield return Hope("CLOSED",()=>ShutLeaf(door),30);
                    if(!Assert(Chat("CLOSED")&&ShutLeaf(door)&&lan.UrbanDoorAngle(key)==0,"unobstructed guest F closes actual host leaf and restores collision"))yield break;
                    // Guest retreats a few metres before host local F; host still chooses angle.
                    yield return Hope("REST",()=>Remote()!=null&&(Remote().Position-door.transform.position).sqrMagnitude>4f,30);
                    if(!Assert(Chat("REST")&&UrbanQaPlaceAndAim(door,2.75f,true),"host uses actual ray and F dispatch to reopen"))yield break;
                    yield return Wait(()=>OpenLeaf(door),25);
                    if(!Assert(OpenLeaf(door),"host reopened actual physical leaf"))yield break;
                    float persisted=door.Angle;string signed=(persisted>0?"+":"-")+key;
                    bool wrote=WriteCurrentCheckpoint();var saved=SaveDisk.ReadSlot(1).State;
                    if(!Assert(wrote&&saved!=null&&saved.worldLayoutVersion==6&&saved.openBranchDoors!=null&&saved.openBranchDoors.Contains(signed),"host slot checkpoint stores exact signed open leaf"))yield break;
                    yield return Send("SAVED");
                    yield return Wait(()=>LanRoster.Count==1,45);
                    if(!Assert(LanRoster.Count==1&&LanActive&&OpenLeaf(door),"clean disconnect keeps host live leaf open"))yield break;
                    yield return Hope("REJOIN",()=>Remote()!=null&&Remote().Id==peerId&&Remote().Origin==role,90);
                    if(!Assert(Chat("REJOIN")&&Remote()!=null&&Remote().Id==peerId&&Remote().Origin==role,"guest reconnects using same identity and origin"))yield break;
                    yield return Send("REJOIN_ACK");
                    yield return Hope("SNAPSHOT_LEAF",()=>Near(door),50);
                    if(!Assert(Chat("SNAPSHOT_LEAF")&&Near(door)&&OpenLeaf(door),"guest reconstructed loaded physical leaf from authoritative rejoin snapshot"))yield break;
                    var remoteParcel=world.UrbanPlan.Buildings.Where(b=>Vector2.Distance(b.Center,new Vector2(parcelCenter.x,parcelCenter.z))>1300&&!b.Dungeon).OrderBy(b=>b.Id).FirstOrDefault();
                    Vector3 far=new Vector3(remoteParcel.Center.x,remoteParcel.Base+.15f,remoteParcel.Center.y);
                    if(!Assert(remoteParcel.Id!=0&&ExteriorAllows(far,PlayerBoundaryMargin),"far real plan parcel for unload fixture"))yield break;
                    world.LoadAround(far,true);Physics.SyncTransforms();
                    // Choose real nearby open ground, never put the host inside unloaded geometry.
                    bool landed=false;foreach(float x in new[]{0f,remoteParcel.Size.x*.65f,-remoteParcel.Size.x*.65f,remoteParcel.Size.x+4f})foreach(float z in new[]{remoteParcel.Size.y*.75f,-remoteParcel.Size.y*.75f,remoteParcel.Size.y+5f}){
                        Vector3 around=far+new Vector3(x,0,z);if(!UrbanQaFoot(around,world.Height(around.x,around.z),out var f))continue;
                        Teleport(f,0);landed=true;break;
                    }
                    if(!Assert(landed,"host moved to real far ground"))yield break;
                    double until=Time.realtimeSinceStartupAsDouble+30;
                    while(UrbanQaLeaf(key)&&Time.realtimeSinceStartupAsDouble<until){world.LoadAround(PlayerPosition,false);yield return null;}
                    if(!Assert(!UrbanQaLeaf(key)&&Mathf.Abs(lan.UrbanDoorAngle(key)-persisted)<.01f,"ordinary stream eviction removes host leaf but keeps authority state"))yield break;
                    yield return Send("UNLOADED");
                    yield return Hope("UNLOADED_DENIED",()=>!UrbanQaLeaf(key),35);
                    if(!Assert(Chat("UNLOADED_DENIED")&&!UrbanQaLeaf(key)&&Mathf.Abs(lan.UrbanDoorAngle(key)-persisted)<.01f,"request denied for actual unloaded host parcel, no mutation"))yield break;
                    yield return Send("DONE");
                    yield return Wait(()=>LanRoster.Count==1,45);
                    if(!Assert(LanRoster.Count==1,"guest clean final leave"))yield break;
                    LanStop();bool reloaded=Begin(seed,-1,respawn:true);
                    if(!Assert(reloaded&&state.worldLayoutVersion==6&&Mathf.Abs(BranchDoorAngle(key)-persisted)<.01f,"actual host checkpoint reload retains signed state"))yield break;
                    world.LoadAround(parcelCenter,true);Physics.SyncTransforms();var restored=UrbanQaLeaf(key);
                    Assert(restored&&OpenLeaf(restored)&&Mathf.Abs(restored.Angle-persisted)<.01f,"reload rematerializes actual open collider and exact saved angle");
                }else{
                    var fixture=SlotFixtureSave(seed,47);fixture.found.Add("guest-local-sentinel");
                    if(!Assert(SaveDisk.CreateSlot(3,fixture)&&SaveDisk.Write(fixture)&&MakeSurvivalLanSoloFogSentinel(seed),"same-seed prior solo slot, legacy and real fog journal"))yield break;
                    var baseline=SurvivalLanFiles(isolated);
                    string expectedEndpoint="127.0.0.1:"+port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if(!Assert(baseline.Count>=5&&baseline.ContainsKey("/expedition-"+seed+".json")&&baseline.ContainsKey("/world-slots-v1/slot-03/checkpoint.json")&&baseline.ContainsKey("/field-maps/solo-"+seed+".bin"),"captures all preexisting guest SHA-256 files"))yield break;
                    bool join=LanJoin("127.0.0.1",port);yield return Wait(()=>started&&LanActive&&lanGuestWorld&&HasKey(),150);
                    if(!Assert(join&&started&&LanActive&&lanGuestWorld&&state.worldLayoutVersion==6&&HasKey(),"actual guest accepts V6 world and stable leaf address"))yield break;
                    key=lanLines.Last(x=>x.Body.StartsWith(keyToken,StringComparison.Ordinal)).Body.Substring(keyToken.Length);
                    if(!Assert(LanSession.ValidUrbanDoorKey(key),"canonical stable parcel door address"))yield break;
                    int id=LanSelfId,role=state.role;int denied=0;string deniedKey=null;
                    void ObserveDenials(){var prior=lan.UrbanDoorDenied;lan.UrbanDoorDenied=k=>{prior?.Invoke(k);denied++;deniedKey=k;};}
                    ObserveDenials();yield return TravelToHost();
                    yield return Wait(()=>UrbanQaLeaf(key)!=null,25);var door=UrbanQaLeaf(key);
                    if(!Assert(door&&ShutLeaf(door)&&UrbanQaPlaceAndAim(door,2.55f,false),"actual guest loaded closed solid and targets its ray"))yield break;
                    yield return Send("NEAR");yield return Hope("CAN_OPEN",()=>door,35);
                    if(!Assert(Chat("CAN_OPEN")&&UrbanQaPlaceAndAim(door,2.55f,true)&&Mathf.Abs(door.Angle)<.05f&&!door.IsMoving,"guest F dispatch has no optimistic local movement"))yield break;
                    yield return Wait(()=>OpenLeaf(door),25);
                    if(!Assert(OpenLeaf(door)&&Mathf.Abs(lan.UrbanDoorAngle(key))>90,"authoritative update moves actual guest collider and clears centre"))yield break;
                    yield return Send("OPENED");float signedAngle=door.Angle;
                    var block=UrbanQaCenter(door,signedAngle*.5f);
                    if(!Assert(UrbanQaFoot(block,block.y-door.Solid.size.y*.5f,out var obstructionFoot),"real safe standing point in closing arc"))yield break;
                    Teleport(obstructionFoot,yaw);UpdateLanPose();yield return Send("BLOCK");yield return Hope("CAN_BLOCK",()=>OpenLeaf(door),30);
                    // Direct address request intentionally exercises action at host-verified
                    // occupied pose, even if the ray is blocked by the player's position.
                    int before=denied;
                    if(!Assert(Chat("CAN_BLOCK")&&lan.RequestUrbanDoor(key),"occupied guest sends actual request through wire"))yield break;
                    yield return Wait(()=>denied>before,20);
                    if(!Assert(denied==before+1&&deniedKey==key&&OpenLeaf(door)&&door.Angle==signedAngle,"authoritative obstruction denial delivered, guest leaf unchanged"))yield break;
                    yield return Send("BLOCK_DENIED");
                    if(!Assert(UrbanQaPlaceAndAim(door,2.65f,false),"guest moves outside sweep and targets actual open leaf"))yield break;
                    yield return Send("CLEAR");yield return Hope("CAN_CLOSE",()=>door&&!door.IsMoving,35);
                    if(!Assert(Chat("CAN_CLOSE")&&UrbanQaPlaceAndAim(door,2.65f,true)&&Mathf.Abs(door.Angle)>90&&!door.IsMoving,"guest sends unobstructed F close with no local prediction"))yield break;
                    yield return Wait(()=>ShutLeaf(door),25);
                    if(!Assert(ShutLeaf(door),"absolute closed update restores real guest collision"))yield break;
                    yield return Send("CLOSED");
                    if(!Assert(UrbanQaPlaceAndAim(door,3.0f,false),"guest rests clear of host reopening sweep"))yield break;
                    yield return Send("REST");yield return Hope("SAVED",()=>OpenLeaf(door),40);
                    if(!Assert(Chat("SAVED")&&OpenLeaf(door),"host local F update received and physically open"))yield break;
                    float reopened=door.Angle;
                    bool deniedSave=!WriteCurrentCheckpoint();
                    if(!Assert(deniedSave&&activeWorldSlot==0&&SurvivalLanProtectedFiles(isolated,baseline,seed,expectedEndpoint,"079 explicit guest checkpoint"),"guest checkpoint denied and all prior bytes intact"))yield break;
                    verifying=false;LanStop();verifying=true;
                    if(!Assert(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,expectedEndpoint,"079 clean disconnect"),"production clean leave preserves original checkpoint and solo journal bytes"))yield break;
                    join=LanJoin("127.0.0.1",port);yield return Wait(()=>started&&LanActive&&lanGuestWorld&&Mathf.Abs(lan.UrbanDoorAngle(key))>90,120);
                    if(!Assert(join&&started&&LanSelfId==id&&state.role==role&&Mathf.Abs(lan.UrbanDoorAngle(key)-reopened)<.01f,"real reconnect receives exact absolute door snapshot before local reload"))yield break;
                    ObserveDenials();yield return Send("REJOIN");yield return Hope("REJOIN_ACK",()=>true,30);
                    if(!Assert(Chat("REJOIN_ACK"),"host independently confirmed reconnect identity"))yield break;
                    yield return TravelToHost();yield return Wait(()=>UrbanQaLeaf(key)!=null,25);door=UrbanQaLeaf(key);
                    if(!Assert(OpenLeaf(door)&&Mathf.Abs(door.Angle-reopened)<.01f&&UrbanQaPlaceAndAim(door,2.55f,false),"newly loaded guest leaf uses snapshot and has open physical center"))yield break;
                    yield return Send("SNAPSHOT_LEAF");yield return Hope("UNLOADED",()=>OpenLeaf(door),70);
                    before=denied;
                    if(!Assert(Chat("UNLOADED")&&UrbanQaPlaceAndAim(door,2.55f,true),"guest sends real F against locally loaded leaf while host parcel evicted"))yield break;
                    yield return Wait(()=>denied>before,20);
                    if(!Assert(denied==before+1&&deniedKey==key&&OpenLeaf(door)&&Mathf.Abs(door.Angle-reopened)<.01f,"unloaded host parcel rejection arrives without optimistic angle or collision change"))yield break;
                    yield return Send("UNLOADED_DENIED");yield return Hope("DONE",()=>OpenLeaf(door),30);
                    if(!Assert(Chat("DONE"),"host confirmed intact authority state after denial"))yield break;
                    verifying=false;LanStop();verifying=true;
                    Assert(!started&&!LanActive&&SurvivalLanProtectedFiles(isolated,baseline,seed,expectedEndpoint,"079 final leave"),"final disconnect preserves every original same-seed byte; only exact valid personal guest map journal allowed");
                }
            }finally{
                verifying=true;if(lan!=null)LanStop();if(started)BackToTitle();creativeMode=originalCreative;SaveDisk.SlotTestDirectory=previousDir;
            }
        }
    }
}