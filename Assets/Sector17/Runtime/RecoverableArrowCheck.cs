using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ArrowProof="recoverable arrows: ";

        // Isolated playtest helpers. Both release and pickup call the normal playing input routes.
        void ArrowQARelease(RangedItem spec,Vector3 aim)
        {
            RangedTestWait(Mathf.Max(spec.Interval,1f)+.2f,aim:true);
            RangedTestLook(aim);
            if(spec.Mode==RangedMode.Charge){
                RangedTestInput(down:true,held:true,aim:true);
                RangedTestWait(spec.Charge+.06f,held:true,aim:true);
                RangedTestInput(up:true,aim:true);
            }else RangedTestInput(down:true,held:true,aim:true);
        }

        bool ArrowQATree(out FellableTree tree,out Vector3 aim,out Vector3 stand)
        {
            var candidates=generated.GetComponentsInChildren<FellableTree>();
            Array.Sort(candidates,(a,b)=>(a.transform.position-world.Base).sqrMagnitude.CompareTo((b.transform.position-world.Base).sqrMagnitude));
            foreach(var t in candidates){
                if(!t || !t.Bark || t.Felled || Vector3.Distance(t.transform.position,world.Base)>72)continue;
                var point=t.Axis(1.35f);
                for(int d=0;d<12;d++){
                    var feet=point+Quaternion.Euler(0,30*d,0)*Vector3.back*5.7f;
                    feet.y=world.Height(feet.x,feet.z)+.09f;
                    if(Physics.CheckCapsule(feet+Vector3.up*.34f,feet+Vector3.up*1.52f,.27f,1<<8,QueryTriggerInteraction.Ignore))continue;
                    Teleport(feet,0);RangedTestLook(point);
                    if(!RangedRay(eye.transform.position,eye.transform.forward,8,out var hit)||hit.collider!=t.Bark)continue;
                    tree=t;aim=point;stand=feet;return true;
                }
            }
            tree=null;aim=stand=default;return false;
        }

        bool ArrowQAF(string id,out Interaction aimed)
        {
            if(DropFixtureF(id,out aimed))return true;
            if(!aimed)return false;
            // Flat shafts can be only a few centimetres above the floor; generic drop
            // fixtures expect upright items. Probe normal walkable viewpoints, not through the mesh.
            var p=aimed.transform.position;
            foreach(float radius in new[]{1.3f,1.82f,.86f,2.1f})
            for(int d=0;d<12;d++){
                var spot=p+Quaternion.Euler(0,d*30,0)*Vector3.forward*radius;
                if(!Physics.Raycast(spot+Vector3.up*1.1f,Vector3.down,out var floor,4.2f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || floor.normal.y<.8f ||
                    floor.collider is CharacterController || p.y-floor.point.y<-.065f || p.y-floor.point.y>2.05f)continue;
                var feet=floor.point+Vector3.up*.065f;
                if(Physics.CheckCapsule(feet+Vector3.up*.32f,feet+Vector3.up*1.46f,.29f,1<<8,QueryTriggerInteraction.Ignore))continue;
                if(DungeonAim(aimed,feet))return TryPickupDroppedInFocus();
            }
            return false;
        }

        int ArrowQACount(int ammo)=>state.droppedItems.FindAll(r=>r!=null&&r.stuckArrow&&r.item==ammo).Count;
        DroppedItemRecord ArrowQALast(int ammo)=>state.droppedItems.FindLast(r=>r!=null&&r.stuckArrow&&r.item==ammo);
        bool ArrowQAVisible(Transform t)=>t && t.gameObject.activeInHierarchy && Array.Exists(t.GetComponentsInChildren<MeshRenderer>(),r=>r.enabled&&r.bounds.size.magnitude>.18f);

        IEnumerator VerifyRecoverableArrows()
        {
            const string tag=ArrowProof;
            if(!SaveDisk.TestMode){Check(false,tag+"requires an isolated fixture");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;var oldMenu=titleWorldSlots;
            bool oldSketch=verifySketchWorld;
            int tv=verifyTerrainVersion,lv=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Arrows-"+Guid.NewGuid().ToString("N"));
            Creature actor=null;Transform area=null;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyWorldLayoutVersion=1;
                if(!OpenWildFixture(1,781433)){Check(false,tag+"creates a playable isolated save");yield break;}
                RangedCatalog.TryGet(Supplies.Slot("bow_hunt"),out var bow);
                RangedCatalog.TryGet(Supplies.Slot("crossbow_field"),out var cross);
                if(bow.Capacity==0||cross.Capacity==0 || bow.Ammo!=cross.Ammo){Check(false,tag+"uses real bow and crossbow catalogue entries");yield break;}
                int ammo=bow.Ammo;
                Array.Clear(state.pack,0,state.pack.Length);SyncPackSlots();
                RangedTestEquip(bow);SetLoadedRanged(bow.Item,0);
                state.pack[ammo]=4;SyncPackSlots();
                if(!ArrowQATree(out var tree,out var aim,out var stand)){Check(false,tag+"finds an exposed live trunk on generated ground");yield break;}
                int shots=rangedShotsFired,wood=tree.Health;
                ArrowQARelease(bow,aim);
                var flight=Array.Find(arrowFlightViews,t=>t && t.gameObject.activeInHierarchy);
                var initial=flight ? flight.position : Vector3.zero;
                AdvanceMissiles(.025f);
                bool flying=ArrowQAVisible(flight) && Vector3.Distance(initial,flight.position)>.20f;
                Check(flying && ArrowQACount(ammo)==0 && rangedShotsFired==shots+1 && state.pack[ammo]==3,
                    tag+"release spends one arrow and visibly moves its mesh before any impact or pickup exists");
                RangedTestWait(.38f,aim:true);RefreshDroppedItems(true);
                var row=ArrowQALast(ammo);
                bool trunk=row!=null && row.count==1 && row.area==DropAreaKey && Vector3.Distance(row.position,aim)<1 &&
                    Vector3.Dot(row.arrowForward.normalized,(aim-stand).normalized)>.78f && tree.Health==wood;
                var action=row!=null?DropFixtureAction(row.id):null;
                Check(trunk && ArrowQACount(ammo)==1 && action && ArrowQAVisible(action.transform.parent) && (!flight || !flight.gameObject.activeInHierarchy),
                    tag+"bow arrow stops in real collidable bark, points into the trunk and has one visible pickup");
                if(row==null||!action)yield break;
                var tip=row.position;var forward=row.arrowForward;string id=row.id;
                // Oblique view shows the exposed shaft against the bark rather than looking straight along it.
                var offset=Quaternion.Euler(0,56,0)*Vector3.ProjectOnPlane(stand-tip,Vector3.up).normalized;
                var shotAt=tip+offset*2.35f;shotAt.y=world.Height(shotAt.x,shotAt.z)+.07f;
                Teleport(shotAt,0);RangedTestLook(tip-forward*.24f);
                int emptySlot=Array.IndexOf(state.packBelt,0);if(emptySlot>=0){SelectBelt(emptySlot);PoseHeldHand(0);}
                noticeUntil=0;yield return CaptureFrame("recoverable-arrow-in-tree");
                Teleport(stand,0);RangedTestLook(tip);
                bool distant=!TryPickupDroppedInFocus()&&TryPickDropped(action)==0&&ArrowQACount(ammo)==1&&state.pack[ammo]==3;
                Check(distant,tag+"an arrow cannot be plucked from beyond interaction reach");
                bool saved=WriteCurrentCheckpoint();
                bool reloaded=SelectFixtureWorld(1);Open(null);
                var persisted=ArrowQALast(ammo);
                bool retained=reloaded&&persisted!=null&&persisted.id==id&&persisted.count==1&&state.pack[ammo]==3&&
                    Vector3.Distance(tip,persisted.position)<.03f&&Vector3.Dot(forward.normalized,persisted.arrowForward.normalized)>.997f;
                Check(saved&&retained,tag+"checkpoint/reopen preserves the same embedded arrow, direction and reserve");
                if(!retained)yield break;
                int cap=RangedCatalog.AmmoCapacity(ammo);state.pack[ammo]=cap;SyncPackSlots();
                bool full=ArrowQAF(id,out var fullAction);
                Check(full&&fullAction&&state.pack[ammo]==cap&&ArrowQACount(ammo)==1,tag+"full arrow stack leaves the whole shaft in the tree");
                state.pack[ammo]=3;SyncPackSlots();
                bool recovered=ArrowQAF(id,out var stale);
                Check(recovered&&state.pack[ammo]==4&&ArrowQACount(ammo)==0&&TryPickDropped(stale)==0&&state.pack[ammo]==4,
                    tag+"a real F pickup returns exactly the one paid arrow; the old interaction cannot grant it twice");

                // One ordinary gameplay creature on an isolated, level test platform.
                state.role=Doctor;
                var arena=world.Base+new Vector3(14,24,7);
                area=IndustrialArt.Group(generated,"Проверка застрявших стрел",arena);
                art.Box(area,"Пол",Vector3.zero,new Vector3(12,.4f,18),art.Concrete,true);
                Vector3 start=arena+Vector3.up*.27f;
                Teleport(start,0);
                actor=Creature.Create(art,area,new Vector3(0,.23f,4.6f),"3008-2");
                Encounter.Creatures.Add(actor);actor.TestSpawn=true;actor.HitPoints=400;actor.Stun=60;
                var body=actor.GetComponent<CharacterController>();body.Move(Vector3.down*.12f);Physics.SyncTransforms();
                // Match the normal next simulation step after adding a CharacterController.
                yield return new WaitForFixedUpdate();
                RangedTestEquip(cross);SetLoadedRanged(cross.Item,1);state.pack[ammo]=0;SyncPackSlots();
                float hp=actor.HitPoints;
                int shotCount=rangedShotsFired;
                RangedTestLook(body.bounds.center);bool line=RangedRay(eye.transform.position,eye.transform.forward,10,out var probed);
                ArrowQARelease(cross,body.bounds.center);RangedTestWait(.30f);
                RefreshDroppedItems(true);var live=ArrowQALast(ammo);
                Debug.Log($"Sector 17 arrow NPC telemetry: sight={line}/{(probed.collider?probed.collider.name:"none")} feet={pawn.position:F2} eye={eye.transform.position:F2} aim={body.bounds.center:F2} world={area.position:F2} hp={hp}->{actor.HitPoints} held={HeldSupply} wanted={cross.Item} fired={rangedShotsFired-shotCount} mag={LoadedRanged(cross.Item)} reserve={state.pack[ammo]} flight={Array.Exists(flyingRounds,f=>f.Remaining>0)} anchored={live?.arrowMobile} rows={ArrowQACount(ammo)}");
                Check(live!=null&&ArrowQACount(ammo)==1&&actor.HitPoints<hp&&LoadedRanged(cross.Item)==0&&state.pack[ammo]==0,
                    tag+"crossbow discharge leaves its single bolt on a living game character on actual collision");
                if(live==null)yield break;
                var anchor=actor.ArrowAnchor;
                var local=anchor.InverseTransformPoint(live.position);
                var worldBefore=live.position;
                body.Move(Vector3.right*.85f);Physics.SyncTransforms();RefreshDroppedItems(true);
                bool followed=(live.position-worldBefore).magnitude>.5f&&Vector3.Distance(anchor.TransformPoint(local),live.position)<.07f;
                Check(followed,tag+"an embedded shaft follows the moving character rather than hanging in midair");
                actor.HitPoints=0;actor.Tick(this,Encounter,false,.02f);Physics.SyncTransforms();RefreshDroppedItems(true);
                bool fell=actor.Treatable&&!body.enabled && Vector3.Distance(anchor.TransformPoint(local),live.position)<.08f;
                Check(fell,tag+"an existing shaft follows the character into its actual fallen pose");
                var remains=actor.GetComponentInChildren<ArrowRestTarget>()?.GetComponent<Collider>();
                if(!remains){Check(false,tag+"fallen gameplay character presents a projectile collider");yield break;}
                string firstId=live.id;
                RangedTestEquip(bow);SetLoadedRanged(bow.Item,0);state.pack[ammo]=1;SyncPackSlots();
                Teleport(start,0);ArrowQARelease(bow,remains.bounds.center);RangedTestWait(.30f);
                RefreshDroppedItems(true);
                var second=ArrowQALast(ammo);
                bool bodyHit=second!=null && second.id!=firstId && ArrowQACount(ammo)==2&&state.pack[ammo]==0&&
                    remains.bounds.SqrDistance(second.position)<.025f;
                Check(bodyHit,tag+"a separate arrow can hit the fallen model and is not discarded or substituted");
                bool reclaimed=second!=null&&ArrowQAF(second.id,out _)&&ArrowQAF(firstId,out _);
                Check(reclaimed&&state.pack[ammo]==2&&ArrowQACount(ammo)==0,tag+"both character arrows can be reclaimed separately and only once");
                // Props enter the same recoverable-item path, without requiring a tree/actor component.
                var panelProp=art.Box(area,"Игровой щит",new Vector3(-3.2f,1.3f,3.8f),new Vector3(1.6f,2.4f,.25f),art.Concrete,true);
                Teleport(start+Vector3.left*3.2f,0);Physics.SyncTransforms();
                RangedTestEquip(bow);SetLoadedRanged(bow.Item,0);
                ArrowQARelease(bow,panelProp.transform.position);RangedTestWait(.35f);RefreshDroppedItems(true);
                var propArrow=ArrowQALast(ammo);
                bool inProp=propArrow!=null && panelProp.GetComponent<Collider>().bounds.SqrDistance(propArrow.position)<.03f &&
                    ArrowQACount(ammo)==1 && state.pack[ammo]==1;
                Check(inProp && ArrowQAF(propArrow.id,out _) && state.pack[ammo]==2,
                    tag+"a solid non-actor world prop receives a visible, reclaimable arrow");
                // Ordinary roles leave a detached visible corpse, not a live/Doctor-only NPC.
                state.role=AntiMemory;
                var ordinary=Creature.Create(art,area,new Vector3(3.1f,.2f,4),"3008-2");
                ordinary.TestSpawn=true;ordinary.HitPoints=0;
                var shell=ordinary.ArrowAnchor;
                ordinary.Tick(this,Encounter,false,.025f);Physics.SyncTransforms();
                var rest=shell?shell.GetComponentInChildren<ArrowRestTarget>():null;
                bool detached=rest && !rest.GetComponentInParent<Creature>();
                if(!detached){Check(false,tag+"normal play retains an independent fallen model");yield break;}
                var surface=rest.GetComponent<Collider>();Teleport(start+Vector3.right*3.1f,0);RangedTestLook(surface.bounds.center);
                ArrowQARelease(bow,surface.bounds.center);RangedTestWait(.35f);
                var lodged=ArrowQALast(ammo);
                bool hitCorpse=lodged!=null && surface.bounds.SqrDistance(lodged.position)<.03f && state.pack[ammo]==1;
                // Simulate ordinary expiry without waiting on the clock; then exercise actual streaming and input.
                shell.gameObject.SetActive(false);Destroy(shell.gameObject);Physics.SyncTransforms();RefreshDroppedItems(true);
                Check(hitCorpse && lodged.arrowSettled && Mathf.Abs(lodged.position.y-(arena.y+.2f))<.12f &&
                    ArrowQAF(lodged.id,out _) && state.pack[ammo]==2 && ArrowQACount(ammo)==0,
                    tag+"arrows hit a detached corpse and remain collectible on the floor when its visual expires");
            }
            finally{
                if(actor){Encounter?.Creatures.Remove(actor);actor.gameObject.SetActive(false);Destroy(actor.gameObject);}
                if(area){area.gameObject.SetActive(false);Destroy(area.gameObject);}
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir;titleWorldSlots=oldMenu;
                verifySketchWorld=oldSketch;verifyTerrainVersion=tv;verifyWorldLayoutVersion=lv;Open(Panel.Main);
            }
        }
    }
}
