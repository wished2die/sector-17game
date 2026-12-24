using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Reuse the previously verified 966/529 synchronous HDRP diagnostic lens.
        // No changes to player position, world light, or the actor/animation states.
        bool SafeRosterCaptureRequested=>SaveDisk.TestMode&&verifying&&
            SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null&&
            Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-safe-roster-capture")>=0;
        IEnumerator VerifySafeRoster()
        {
            const string tag="Safe SCP roster: ";
            if(!verifying||!SaveDisk.TestMode){Check(false,tag+"requires isolated test run");yield break;}
            string beforeDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"S17-safe-"+Guid.NewGuid().ToString("N"));
            Creature bear=null,rabbit=null;Interior room=null;Transform test=null;
            bool wasGuest=lanGuestWorld;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                Begin(282295,AntiMemory,newWorld:true,respawn:true);yield return null;
                MoveTo(Location.Wing,"qa/safe-roster/wing");yield return null;
                room=interior;
                Check(room!=null&&SafeRosterAuthority,tag+"real authoritative B2 encounter");if(room==null||!SafeRosterAuthority)yield break;
                Open(Panel.Tablet);Time.timeScale=1;
                var profileOrder=Profiles.Select(p=>p.key).ToArray();
                var bp=Array.Find(Profiles,p=>p.key=="ld_scp_2295"&&p.code=="2295");
                var rp=Array.Find(Profiles,p=>p.key=="ld_omnivorous_rabbit"&&p.code=="524");
                Check(bp!=null&&rp!=null,tag+"actual original profile identities");if(bp==null||rp==null)yield break;
                test=IndustrialArt.Group(room.Structure,"QA only | physical encounter on an isolated floor",new Vector3(125,0,-84));
                GameObject Box(Vector3 at,Vector3 size){
                    var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.layer=8;
                    obj.transform.SetParent(test,false);obj.transform.localPosition=at;obj.transform.localScale=size;return obj;
                }
                Box(Vector3.down*.15f,new Vector3(40,.3f,40));Physics.SyncTransforms();
                Vector3 At(float x,float z)=>test.position+new Vector3(x,.045f,z);
                void PlacePlayer(float x,float z){Teleport(At(x,z),0);controller.Move(Vector3.down*.12f);Physics.SyncTransforms();}
                void Place(Creature who,float x,float z){
                    var cc=who.GetComponent<CharacterController>();cc.enabled=false;
                    who.transform.position=At(x,z);cc.enabled=true;Physics.SyncTransforms();
                }
                void Advance(Creature who,int n){for(int i=0;i<n;i++){who.Tick(this,room,false,.12f);Physics.SyncTransforms();}}
                DroppedItemRecord Stack(int item,int qty,float x,float z){
                    var drop=new DroppedItemRecord{id=Guid.NewGuid().ToString("N"),item=item,count=qty,area=DropAreaKey,position=At(x,z)};
                    if(state.droppedItems==null)state.droppedItems=new List<DroppedItemRecord>();
                    state.droppedItems.Add(drop);RefreshDroppedItems(true);return drop;
                }
                void Remove(DroppedItemRecord d){state.droppedItems.Remove(d);RefreshDroppedItems(true);}
                bool Rig(Creature who,string code,float height){
                    var v=who.RosterVisual;var cc=who.GetComponent<CharacterController>();
                    return cc&&Mathf.Abs(cc.height-height)<.005f&&v&&v.Valid&&v.sourceCode==code&&v.hasWalk&&v.animator&&
                        v.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(m=>m&&m.sharedMesh&&m.sharedMesh.vertexCount>0)&&!v.GetComponentInChildren<Collider>(true);
                }
                bear=room.SpawnAt(At(0,0),"2295",bp);bear.TestSpawn=true;
                rabbit=room.SpawnAt(At(8,0),"524",rp);rabbit.TestSpawn=true;
                int[] packBefore=(int[])state.pack.Clone();
                Check(Rig(bear,"2295",.46f)&&Rig(rabbit,"524",.34f),tag+"physical bodies match both imported rigged actors");
                Check(!bear.AcceptsVoiceClues&&!rabbit.AcceptsVoiceClues,tag+"safe actors ignore hostile voice targeting");
                PlacePlayer(0,-.96f);
                health=MaxHealth;Array.Clear(trauma,0,trauma.Length);cardiacAt=-1;
                Vector3 idle=bear.Position;Advance(bear,28);
                Check(bear.SafeCareCount==0&&(Vector3.ProjectOnPlane(bear.Position-idle,Vector3.up)).sqrMagnitude<.015f,
                    tag+"healthy nearby human does not awaken or move the bear");
                health=MaxHealth*.31f;float initial=health;
                PlacePlayer(0,-3.1f);Advance(bear,26);
                Check(health==initial&&bear.SafeCareCount==0,tag+"serious injury outside two metres is not treated");
                PlacePlayer(0,-.96f);var wall=Box(new Vector3(0,1,-.49f),new Vector3(2,2,.10f));Physics.SyncTransforms();Advance(bear,25);
                Check(health==initial&&bear.SafeCareCount==0,tag+"real wall blocks care across the room");
                wall.SetActive(false);Physics.SyncTransforms();
                var cloth=Stack(Supplies.Slot("bandage"),2,.48f,.05f);
                Advance(bear,8);
                Check(bear.SafeCareState==SafeCarePhase.Stitch&&cloth.count==2&&health==initial,tag+"stitch animation starts without charging on approach");
                if(SafeRosterCaptureRequested)yield return CaptureRosterNextActor(bear,"scp-2295-live-stitch",Creature.KairosHeight,.90f);
                PlacePlayer(0,-3.2f);Advance(bear,22);
                Check(health==initial&&cloth.count==2&&bear.SafeCareCount==0,tag+"moving out aborts treatment without charge");
                PlacePlayer(0,-.96f);Advance(bear,25);
                Check(health>initial&&cloth.count==1&&state.droppedItems.Contains(cloth)&&bear.SafeCareCount==1&&
                    bear.SafeLastAid==SafeAidResult.SuppliedFabric&&bear.SafeTestFabricSpent==0,
                    tag+"completed care uses one actual nearby dropped bandage and restores existing HP");
                Remove(cloth);health=MaxHealth*.22f;
                Advance(bear,190); // enough for three bounded self-fabric events
                Check(bear.SafeTestFabricSpent==Creature.KairosOwnFabricLimit&&!SafeRosterOwnFabricAvailable(bear)&&
                    bear.SafeCareCount==1+Creature.KairosOwnFabricLimit,tag+"own fabric reserve is finite, no inventory minted");
                float exhausted=health;Advance(bear,100);
                Check(health==exhausted,tag+"empty fabric reserve cannot heal indefinitely");
                var finalCloth=Stack(Supplies.Slot("bandage"),1,.47f,.03f);cardiacAt=Time.time+5f;Advance(bear,45);
                Check(finalCloth.count==1&&health==exhausted,tag+"no sewing or resource loss during cardiac state");
                cardiacAt=-1;Remove(finalCloth);
                PlacePlayer(8,-2.5f);Place(rabbit,8,0);
                var rejected=Stack(Supplies.Backpack,1,8.35f,.04f);
                Check(SafeRosterFindDrop(rabbit,false,6f)==null,tag+"equipment is not a meal");Remove(rejected);
                var food=Stack(Supplies.Berries,2,8.42f,0);float healthy=health;
                lanGuestWorld=true;Advance(rabbit,19);lanGuestWorld=false;
                Check(food.count==2&&rabbit.SafeFoodCount==0,tag+"guests cannot consume authoritative world items");
                Place(rabbit,8,0);
                var barricade=Box(new Vector3(8.21f,.9f,.0f),new Vector3(.045f,1.8f,1.1f));Physics.SyncTransforms();
                Check(!SafeRosterCanReachDrop(rabbit,food,false,6),tag+"solid barrier prevents taking a materialized stack");
                barricade.SetActive(false);Physics.SyncTransforms();
                Advance(rabbit,5);
                Check(rabbit.SafeRabbitState==SafeRabbitPhase.Nibble&&food.count==2,tag+"actual nearby stack starts delayed nibbling");
                if(SafeRosterCaptureRequested)yield return CaptureRosterNextActor(rabbit,"scp-524-live-nibble",Creature.WalterHeight,.78f);
                Remove(food);Advance(rabbit,18);
                Check(rabbit.SafeFoodCount==0,tag+"removed stack is not consumed a second time");
                Place(rabbit,8,0);
                var stone=Stack(Supplies.Stone,2,8.4f,0);Advance(rabbit,20);
                Check(stone.count==1&&rabbit.SafeFoodCount==1&&state.droppedItems.Contains(stone)&&
                    rabbit.SafeRabbitState==SafeRabbitPhase.Rest,tag+"one unit of real inorganic dropped stone consumed, not the whole stack");
                Advance(rabbit,48);
                Check(!state.droppedItems.Contains(stone)&&!dropViews.ContainsKey(stone.id)&&rabbit.SafeFoodCount==2,
                    tag+"last unit clears both physical pickup and existing save record");
                Check(healthy==health&&packBefore.SequenceEqual(state.pack)&&profileOrder.SequenceEqual(Profiles.Select(p=>p.key)),
                    tag+"other players' supplies, player HP and deterministic registry unaffected by rabbit");
            }finally{
                lanGuestWorld=wasGuest;
                foreach(var who in new[]{bear,rabbit})if(who){
                    room?.Creatures.Remove(who);who.gameObject.SetActive(false);Destroy(who.gameObject);}
                if(test){test.gameObject.SetActive(false);Destroy(test.gameObject);}
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=beforeDir;
            }
        }
    }
}