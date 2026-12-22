using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string DropProof="dropped items: ";

        Interaction DropFixtureAction(string id)
        {
            RefreshDroppedItems(true);Physics.SyncTransforms();
            return Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.DroppedItem && i.Key==id);
        }

        bool DropFixtureF(string id,out Interaction targeted)
        {
            targeted=DropFixtureAction(id);
            if(!DungeonProbeAround(targeted,out var stand) || !DungeonAim(targeted,stand))return false;
            return TryPickupDroppedInFocus();
        }

        void DropFixtureStock(int id,int amount,int loaded=0)
        {
            state.pack[id]=amount;
            for(int i=0;i<state.packBelt.Length;i++)if(state.packBelt[i]==id+1)state.packBelt[i]=0;
            state.packBelt[0]=id+1;SelectBelt(0);SyncPackSlots();
            if(RangedCatalog.IsWeapon(id))SetLoadedRanged(id,loaded);
        }

        int DropFixtureQ(bool whole)
        {
            int id=state.packBelt[0]-1;
            if(id<0){Debug.Log("Sector 17 drop telemetry: active cell is unexpectedly empty");return 0;}
            int before=state.pack[id];
            Open(Panel.Inventory);
            var position=PackRect(true,0).center;
            var press=new Event{type=EventType.KeyDown,keyCode=KeyCode.Q,character=whole?'Q':'q',mousePosition=position,
                modifiers=whole?EventModifiers.Shift:EventModifiers.None};
            var release=new Event{type=EventType.KeyUp,keyCode=KeyCode.Q,mousePosition=position};
            bool legalSurface=FindDropSurface(id,out _,out _);
            bool routed=RoutePackDropKey(press) && press.type==EventType.Used;
            if(!routed || before==state.pack[id])Debug.Log("Sector 17 drop telemetry: id="+id+" hover="+HitPack(position,true)+
                " panel="+panel+" routed="+routed+" surface="+legalSurface+" area=["+DropAreaKey+"] flags="+CanMoveDrops+" pos="+PlayerPosition+
                " record count="+state.droppedItems?.Count+" notice="+notice);
            RoutePackDropKey(release);
            Open(null);
            return routed?before-state.pack[id]:0;
        }

        Event PackPointer(EventType type,Vector2 point)
        {
            var e=new Event{type=type,button=0,mousePosition=point};PackInput(e);return e;
        }

        bool PackDragFixture(Vector2 from,Vector2 to)
        {
            var down=PackPointer(EventType.MouseDown,from);var drag=PackPointer(EventType.MouseDrag,to);
            var up=PackPointer(EventType.MouseUp,to);
            return down.type==EventType.Used && drag.type==EventType.Used && up.type==EventType.Used && dragCell<0;
        }

        void VerifyFloorDrag(Vector3 start,int wood)
        {
            const string tag="inventory floor drag: ";
            DropFixturePlace(start,52,wood,true);DropFixtureStock(wood,7);Open(Panel.Inventory);
            var belt=PackRect(true,0).center;var bag=PackRect(false,0).center;var outside=new Vector2(640,190);
            int before=state.droppedItems.Count;
            bool protectedUi=PackDragFixture(belt,RecipeRect(0).center) && PackDragFixture(belt,new Vector2(BagX+Pitch-1,BagY+20)) &&
                PackDragFixture(belt,new Vector2(108,681)) && state.pack[wood]==7 && state.packBelt[0]==wood+1 && state.droppedItems.Count==before;
            Check(protectedUi,tag+"releasing over craft, a slot gutter or the footer is a cancellation, not a world drop");
            bool moved=PackDragFixture(belt,bag);
            Check(moved && state.packLayout[0]==wood+1 && state.packBelt[0]==0 && state.pack[wood]==7 && state.droppedItems.Count==before,
                tag+"a genuine belt to backpack drag still moves exactly one binding without a floor record");
            // Close/reopen while the button is down; release in fresh inventory must not revive the source.
            PackPointer(EventType.MouseDown,bag);PackPointer(EventType.MouseDrag,outside);
            Open(null);Open(Panel.Inventory);PackPointer(EventType.MouseUp,outside);
            bool canceled=state.pack[wood]==7 && state.droppedItems.Count==before && dragCell<0;
            var simulatedCrate=new HouseCrateRecord{slots=new int[HouseCrateSlots],counts=new int[HouseCrateSlots]};
            simulatedCrate.slots[0]=wood+1;simulatedCrate.counts[0]=2;activeHouseCrate=simulatedCrate;
            bool crate=PackDragFixture(HouseCrateRect(0).center,outside) && simulatedCrate.counts[0]==2 &&
                PackDragFixture(bag,HouseCrateRect(0).center) && simulatedCrate.counts[0]==9 &&
                PackDragFixture(HouseCrateRect(0).center,bag) && simulatedCrate.counts[0]==0 && state.pack[wood]==9;
            activeHouseCrate=null;
            bool noFly=noclipActive;
            try{
                noclipActive=true;PackDragFixture(bag,outside);
                canceled &= state.pack[wood]==9 && state.packLayout[0]==wood+1 && state.droppedItems.Count==before;
            }finally{noclipActive=noFly;}
            Check(canceled && crate,tag+"cancelled/stationary-floor restricted drops preserve stock and crate transfers remain independent");
            bool sent=PackDragFixture(bag,outside);
            var record=state.droppedItems.Find(row=>row.item==wood && row.count==9 && row.area==DropAreaKey);
            PackPointer(EventType.MouseUp,outside);
            Check(sent && state.pack[wood]==0 && state.packLayout[0]==0 && state.droppedItems.Count==before+1 && record!=null,
                tag+"dragging a backpack stack onto free background drops the exact full stack once, even on repeated release");
            Open(null);if(record!=null)DropFixtureF(record.id,out _);
            DropFixturePlace(start,36,wood);DropFixtureStock(wood,3);Open(Panel.Inventory);
            bool beltSent=PackDragFixture(belt,outside);
            var beltDrop=state.droppedItems.Find(row=>row.item==wood && row.count==3 && row.area==DropAreaKey);
            Open(null);
            Check(beltSent && state.packBelt[0]==0 && state.pack[wood]==0 && beltDrop!=null && DropFixtureF(beltDrop.id,out _) &&
                state.pack[wood]==3,tag+"a hotbar stack drops out of its selected cell and F recovers those same units");
        }

        static bool DropFixtureTerrain(Vector3 surface)=>
            Physics.Raycast(surface+Vector3.up*.075f,Vector3.down,out var support,.23f,(1<<0)|(1<<8),QueryTriggerInteraction.Ignore) &&
            support.collider.GetComponent<BenchGround>()!=null;

        bool DropFixturePlace(Vector3 landmark,float facing,int id,bool requireTerrain=false)
        {
            bool Suitable()=>FindDropSurface(id,out var surface,out _) && (!requireTerrain || DropFixtureTerrain(surface));
            // Stage the actor on real clear floor, not the exact base marker if station furniture occupies it.
            if(!Indoor){TransportAt(landmark,facing);if(Suitable())return true;}
            foreach(float radius in new[]{0f,2.2f,4.2f,6.6f,9f,13.4f,17f})
            for(int direction=0;direction<(radius==0?1:12);direction++)
            {
                var off=Quaternion.Euler(0,direction*30,0)*Vector3.forward*radius;
                var origin=landmark+off+Vector3.up*(Indoor?.3f:3f);
                if(!Physics.Raycast(origin,Vector3.down,out var hit,Indoor?2f:8f,(1<<0)|(1<<8),QueryTriggerInteraction.Ignore) ||
                    hit.normal.y<.85f || (Indoor && Mathf.Abs(hit.point.y-landmark.y)>.75f))continue;
                var feet=hit.point+Vector3.up*.07f;
                if(Physics.CheckCapsule(feet+Vector3.up*.32f,feet+Vector3.up*1.5f,.28f,1<<8,QueryTriggerInteraction.Ignore))continue;
                Teleport(feet,facing);Physics.SyncTransforms();
                if(FindDropSurface(id,out _,out _))return true;
            }
            return false;
        }

        IEnumerator VerifyDroppedItems()
        {
            const string tag=DropProof;
            const int seed=884031;
            if(!SaveDisk.TestMode){Check(false,tag+"runs only in disposable saves");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            var oldMenu=titleWorldSlots;
            bool oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldLayout=verifyWorldLayoutVersion;
            string directory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Drop-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=directory;
            try
            {
                if(started)BackToTitle();
                verifySketchWorld=true;verifyTerrainVersion=3;verifyWorldLayoutVersion=1;
                OpenWorldSlots();
                if(!SelectWorldSlot(1) || !CreateWorldInSlot(1,seed))
                {Check(false,tag+"opens an isolated playable slot");yield break;}
                Open(null);
                Array.Clear(state.pack,0,state.pack.Length);
                Array.Clear(state.packLayout,0,state.packLayout.Length);
                Array.Clear(state.packBelt,0,state.packBelt.Length);
                Array.Clear(state.rangedLoaded,0,state.rangedLoaded.Length);
                SyncPackSlots();
                var start=world.Base;

                int wood=Supplies.Wood;
                if(!DropFixturePlace(start,0,wood,requireTerrain:true)){Check(false,tag+"generated base has reachable dry ground for an ordinary drop");yield break;}
                DropFixtureStock(wood,7);
                int one=DropFixtureQ(false);
                var tossed=state.droppedItems.Find(row=>row.item==wood && row.count==1 && row.area==DropAreaKey);
                Check(one==1 && tossed!=null && state.pack[wood]==6 && DropFixtureTerrain(tossed.position),
                    tag+"ordinary Q drops one unit onto actual layer-0 outdoor terrain and leaves the rest bound");
                if(tossed==null)yield break;
                var visible=DropFixtureAction(tossed.id);
                bool hitRay=DungeonProbeAround(visible,out var near);
                Check(visible && hitRay && visible.GetComponent<SphereCollider>()!=null &&
                    visible.transform.parent.GetComponentInChildren<MeshRenderer>()!=null,
                    tag+"the thrown model renders and its pickup trigger is found by the actual game ray");
                if(!hitRay)yield break;
                float away=Mathf.Atan2(near.x-visible.transform.position.x,near.z-visible.transform.position.z)*Mathf.Rad2Deg;
                Teleport(near,away);Physics.SyncTransforms();
                bool wrong=TryPickupDroppedInFocus();
                Check(!wrong && state.pack[wood]==6,tag+"F looking away neither pulls gear from a distance nor changes stock");
                DungeonAim(visible,near);noticeUntil=0;
                yield return CaptureFrame("sketch-dropped-item");
                bool claimed=DropFixtureF(tossed.id,out var oldAction);
                int repeat=oldAction?TryPickDropped(oldAction):0;
                Check(claimed && repeat==0 && state.pack[wood]==7 && !state.droppedItems.Exists(row=>row.id==tossed.id),
                    tag+"F collects the visible target exactly once, even if a stale trigger reference is reused");

                VerifyFloorDrag(start,wood);
                DropFixturePlace(start,52,wood);
                DropFixtureStock(wood,7);
                int stack=DropFixtureQ(true);
                var stacked=state.droppedItems.Find(row=>row.item==wood && row.count==7);
                Check(stack==7 && state.pack[wood]==0 && stacked!=null,
                    tag+"Shift+Q moves the complete selected stack and clears the old quick-slot placement");
                if(stacked==null)yield break;
                Array.Clear(state.pack,0,state.pack.Length);
                Array.Clear(state.packLayout,0,state.packLayout.Length);Array.Clear(state.packBelt,0,state.packBelt.Length);
                int fill=0;for(int i=0;i<state.pack.Length && fill<Rows*PackColumns+BeltCount;i++)if(i!=wood){state.pack[i]=1;fill++;}
                SyncPackSlots();
                bool fullKey=DropFixtureF(stacked.id,out _);
                Check(fullKey && fill==Rows*PackColumns+BeltCount && state.pack[wood]==0 &&
                    state.droppedItems.Exists(row=>row.id==stacked.id && row.count==7),
                    tag+"F at a completely full pack leaves the whole unclaimed stack on the ground");

                Array.Clear(state.pack,0,state.pack.Length);
                Array.Clear(state.packLayout,0,state.packLayout.Length);Array.Clear(state.packBelt,0,state.packBelt.Length);
                RangedItem gun=default;
                foreach(var option in RangedCatalog.All)if(option.Capacity>=3){gun=option;break;}
                if(gun.Capacity<3){Check(false,tag+"test model supports roundtrip of a loaded item");yield break;}
                int supply=gun.Ammo;
                DropFixturePlace(start,-65,supply);
                DropFixtureStock(supply,5);
                int ammoDrop=DropFixtureQ(true);
                var remainder=state.droppedItems.Find(row=>row.item==supply && row.count==5);
                int cap=RangedCatalog.AmmoCapacity(supply);
                state.pack[supply]=cap-2;SyncPackSlots();
                bool partial=remainder!=null && DropFixtureF(remainder.id,out _);
                bool fullAgain=remainder!=null && DropFixtureF(remainder.id,out _);
                Check(ammoDrop==5 && partial && fullAgain && state.pack[supply]==cap &&
                    state.droppedItems.Exists(row=>row.id==remainder.id && row.count==3),
                    tag+"partial F transfers only available room for ammunition and leaves the exact visible remainder");

                DropFixturePlace(start,121,gun.Item);
                DropFixtureStock(gun.Item,1,2);
                state.pack[supply]=9;
                int itemDrop=DropFixtureQ(true);
                var weapon=state.droppedItems.Find(row=>row.item==gun.Item && row.count==1);
                Check(itemDrop==1 && weapon!=null && weapon.loaded==2 && LoadedRanged(gun.Item)==0 && state.pack[supply]==9,
                    tag+"even Shift+Q drops one indivisible model, conserving its loaded units without altering the player's reserve");
                if(weapon==null)yield break;
                DropFixtureStock(gun.Item,1,1);
                bool guarded=DropFixtureF(weapon.id,out _);
                Check(guarded && state.pack[gun.Item]==1 && LoadedRanged(gun.Item)==1 &&
                    state.droppedItems.Exists(row=>row.id==weapon.id && row.loaded==2),
                    tag+"an existing copy blocks F for the same model on the ground, retaining both independent load counts");
                state.pack[gun.Item]=0;SetLoadedRanged(gun.Item,0);SyncPackSlots();
                bool picked=DropFixtureF(weapon.id,out _);
                Check(picked && state.pack[gun.Item]==1 && LoadedRanged(gun.Item)==2 && state.pack[supply]==9 &&
                    !state.droppedItems.Exists(row=>row.id==weapon.id),
                    tag+"after freeing the slot F recovers the original item and its stored load exactly");

                DropFixturePlace(start,177,gun.Item);DropFixtureStock(gun.Item,1,2);
                bool redropped=DropFixtureQ(false)==1;
                var persistent=state.droppedItems.Find(row=>row.item==gun.Item && row.loaded==2);
                if(!redropped || persistent==null){Check(false,tag+"a new dropped model is available for world and checkpoint tests");yield break;}
                string outdoorKey=DropAreaKey,outsideId=persistent.id;
                Vector3 savedDropPosition=persistent.position;
                MoveTo(Location.Laboratory,"test/drop-area");
                bool separated=Indoor && DropAreaKey!=outdoorKey && DropFixtureAction(outsideId)==null;
                int interiorId=0;
                DropFixturePlace(PlayerPosition,yaw,interiorId);
                DropFixtureStock(interiorId,2);
                int droppedInside=DropFixtureQ(false);
                var roomDrop=state.droppedItems.Find(row=>row.item==interiorId && row.area==DropAreaKey);
                bool inside=roomDrop!=null && DropFixtureAction(roomDrop.id)!=null;
                Leave();
                Check(separated && droppedInside==1 && inside && roomDrop!=null && DropFixtureAction(roomDrop.id)==null &&
                    DropFixtureAction(outsideId)!=null,tag+"exterior and interior records are visible only in their actual world area");

                bool saved=WriteCurrentCheckpoint();
                bool otherSlot=SaveDisk.CreateSlot(2,SlotFixtureSave(seed,13));
                var snapshot=SaveDisk.ReadSlot(1).State;
                var other=SaveDisk.ReadSlot(2).State;
                bool twoIndependent=otherSlot && snapshot?.droppedItems!=null && other?.droppedItems!=null &&
                    snapshot.droppedItems.Exists(row=>row.id==outsideId && row.loaded==2) && other.droppedItems.Count==0;
                bool loaded=SelectFixtureWorld(1);
                Open(null);
                var reloadedDrop=state.droppedItems.Find(row=>row.id==outsideId);
                bool sameAddress=reloadedDrop!=null && Vector3.Distance(reloadedDrop.position,savedDropPosition)<.025f &&
                    reloadedDrop.area==outdoorKey && reloadedDrop.loaded==2;
                bool reclaimed=loaded && DropFixtureF(outsideId,out _);
                Check(saved && twoIndependent && sameAddress && reclaimed && state.seed==seed && state.pack[gun.Item]==1 &&
                    LoadedRanged(gun.Item)==2 && state.pack[supply]==9,
                    tag+"a real checkpoint restores exact exterior position and loaded content; another slot with the same seed stays independent");
            }
            finally
            {
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir;
                titleWorldSlots=oldMenu;
                verifySketchWorld=oldSketch;verifyTerrainVersion=oldTerrain;verifyWorldLayoutVersion=oldLayout;
                Open(Panel.Main);
            }
        }
    }
}

