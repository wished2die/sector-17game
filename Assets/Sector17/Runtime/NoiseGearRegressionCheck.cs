using System;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {

        // Compare actual game projectiles created by identical input paths, not just UI or helper math.
        void VerifyBowDrawInNoiseSlot()
        {
            RangedItem bow=default,cross=default;
            foreach(var item in RangedCatalog.All){
                if(bow.Item==0 && item.Mode==RangedMode.Charge && item.Family==RangedFamily.Bow)bow=item;
                if(cross.Item==0 && item.Family==RangedFamily.Crossbow)cross=item;
            }
            if(bow.Item==0||cross.Item==0){Check(false,NoiseCheckTag+"bow gameplay fixtures missing");return;}
            RangedTestEquip(bow);SetLoadedRanged(bow.Item,0);
            state.pack[bow.Ammo]=5;RangedTestWait(1f);
            int before=rangedShotsFired;
            RangedTestInput(down:true,held:true);RangedTestInput(up:true);
            bool tapIgnored=rangedShotsFired==before && state.pack[bow.Ammo]==5;
            Check(tapIgnored,NoiseCheckTag+"an accidental tap does not release an arrow or consume ammunition");
            Flight Shot(float hold){
                RangedTestWait(bow.Reload+bow.Interval+1f);
                RangedTestInput(down:true,held:true);RangedTestWait(hold,held:true);RangedTestInput(up:true);
                return Array.Find(flyingRounds,f=>f.Kind==RangedFamily.Bow && f.Age==0 && f.Remaining>0);
            }
            var weak=Shot(bow.Charge*.21f);
            var full=Shot(bow.Charge+.12f);
            Check(weak.Remaining>0 && weak.Velocity.sqrMagnitude>0 && weak.Velocity.magnitude<full.Velocity.magnitude &&
                weak.Power>0 && weak.Power<full.Power && weak.Remaining<full.Remaining &&
                Mathf.Approximately(full.Power,bow.Damage) && Mathf.Approximately(full.Remaining,bow.Range) &&
                rangedShotsFired==before+2 && state.pack[bow.Ammo]==3,
                NoiseCheckTag+"the same bow releases a weaker, slower, shorter-lived early arrow; full draw restores full game damage and range");
            RangedTestEquip(cross);SetLoadedRanged(cross.Item,1);RangedTestWait(1f);
            int crossBefore=rangedShotsFired;RangedTestInput(down:true,held:true);
            var bolt=Array.Find(flyingRounds,f=>f.Kind==RangedFamily.Crossbow && f.Age==0 && f.Remaining>0);
            Check(rangedShotsFired==crossBefore+1 && LoadedRanged(cross.Item)==0 && bolt.Velocity.magnitude>0 &&
                Mathf.Approximately(bolt.Power,cross.Damage) && Mathf.Approximately(bolt.Remaining,cross.Range),
                NoiseCheckTag+"a loaded crossbow still fires once without drawing and retains its game damage and range");
        }

        // Use the ordinary pack, Q drop, F pickup and panel handlers in a completely new slot.
        // Never open, replace, save over or restore a slot from an actual player profile.
        partial void VerifyNoiseGearInWorld(ref bool invoked)
        {
            invoked=true;
            if(started || !SaveDisk.TestMode){
                Check(false,NoiseCheckTag+"inventory fixture must start at the title with test storage");
                return;
            }
            string oldDir=SaveDisk.SlotTestDirectory;
            var oldMenu=titleWorldSlots;
            bool oldSketch=verifySketchWorld;
            int oldTerrain=verifyTerrainVersion,oldLayout=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Noise-"+Guid.NewGuid().ToString("N"));
            try{
                verifySketchWorld=true;verifyTerrainVersion=3;verifyWorldLayoutVersion=1;
                OpenWorldSlots();
                if(!SelectWorldSlot(1) || !CreateWorldInSlot(1,884031)){
                    Check(false,NoiseCheckTag+"cannot initialize a disposable gameplay slot");return;
                }
                Open(null);
                Array.Clear(state.pack,0,state.pack.Length);
                Array.Clear(state.packLayout,0,state.packLayout.Length);
                Array.Clear(state.packBelt,0,state.packBelt.Length);
                int mask=Supplies.FieldMask,resp=Supplies.Respirator,glass=Supplies.GlassFlask;
                state.pack[mask]=state.pack[resp]=state.pack[glass]=1;
                state.pack[Supplies.Wood]=2;
                SyncPackSlots();
                Check(ToggleNoiseWear(mask) && CurrentNoiseGear(false)==1,NoiseCheckTag+"an actual inventory mask can be worn");
                uint first=NoiseGearIdentity(false);
                ApplyGearNoise(false,1,.54f,false);
                Check(first!=0 && Mathf.Abs(CurrentNoiseWear(false)-.54f)<.015f && state.pack[mask]==1,
                    NoiseCheckTag+"a partially cracked mask remains owned and keeps distinct identity");
                Check(ToggleNoiseWear(resp) && CurrentNoiseGear(false)==2 && CurrentNoiseWear(false)<.015f,
                    NoiseCheckTag+"switching to a new respirator does not copy an old mask's damage");
                bool back=ToggleNoiseWear(mask);
                Check(back && NoiseGearIdentity(false)==first && Mathf.Abs(CurrentNoiseWear(false)-.54f)<.015f,
                    NoiseCheckTag+"wearing the original mask again retains its prior crack");
                DropFixtureStock(glass,1);
                Check(CurrentNoiseGear(true)==3,NoiseCheckTag+"selected carried flask is a fragile held target");
                uint flask=NoiseGearIdentity(true);
                ApplyGearNoise(true,3,.61f,false);
                Check(flask!=0 && Mathf.Abs(CurrentNoiseWear(true)-.61f)<.015f && Mathf.Abs(CurrentNoiseWear(false)-.54f)<.015f,
                    NoiseCheckTag+"hand damage is independent from face equipment");
                bool floor=DropFixturePlace(world.Base,0,glass,requireTerrain:true);
                Open(Panel.Inventory);int n=floor?DropFromPack(true,0,false):0;Open(null);
                var row=state.droppedItems?.Find(r=>r.item==glass && r.area==DropAreaKey);
                Check(n==1 && row!=null && row.soundCondition!=null && Mathf.Abs(row.soundCondition.wear-.61f)<.015f,
                    NoiseCheckTag+"the actual drop action moves the flask and its condition to the ground");
                if(row!=null){
                    var copy=JsonUtility.FromJson<DroppedItemRecord>(JsonUtility.ToJson(row));
                    Check(copy!=null && copy.soundCondition!=null && row.soundCondition!=null &&
                        copy.soundCondition.serial==row.soundCondition.serial && Mathf.Abs(copy.soundCondition.wear-.61f)<.015f,
                        NoiseCheckTag+"serialized world-drop data preserves the same damaged item");
                    string key="drop/"+row.id;
                    RefreshDroppedItems(true);
                    bool listed=false;VisitFragileNoiseTargets((id,p,k)=>{if(id==key && k==3)listed=true;});
                    Check(listed,NoiseCheckTag+"a visible dropped flask is available to the nearby noise query");
                    ApplyFragileNoise(key,.73f,false);
                    var action=DropFixtureAction(row.id);
                    bool focused=action!=null && DungeonProbeAround(action,out var stand) && DungeonAim(action,stand)
                        && FindInteraction()==action;
                    Check(focused,NoiseCheckTag+"center reticle finds the exact dropped flask in the real world");
                    bool clear=focused && DropInLineOfSight(action);
                    Check(clear,NoiseCheckTag+"flask's own solid body does not block F line of sight");
                    if(focused){
                        var wall=new GameObject("Noise regression: real wall between player and flask");
                        try{
                            wall.layer=8;
                            var ray=action.transform.position-eye.transform.position;
                            wall.transform.SetPositionAndRotation(eye.transform.position+ray*.5f,Quaternion.LookRotation(ray));
                            wall.AddComponent<BoxCollider>().size=new Vector3(.9f,.9f,.1f);Physics.SyncTransforms();
                            bool blocked=!DropInLineOfSight(action) && TryPickDropped(action)==0 &&
                                state.pack[glass]==0 && state.droppedItems.Exists(r=>r.id==row.id);
                            Check(blocked,NoiseCheckTag+"an actual wall still prevents taking the same flask");
                        }finally{wall.SetActive(false);Destroy(wall);Physics.SyncTransforms();}
                    }
                    bool aimed=clear && FindInteraction()==action && DropInLineOfSight(action);
                    if(aimed){
                        AdvanceInteraction(action,true,true,.02f);
                        if(action && action.Hold>0 && holding==action)AdvanceInteraction(action,false,true,4+action.Hold);
                    }
                    bool taken=aimed && !state.droppedItems.Exists(r=>r.id==row.id) && state.pack[glass]==1;
                    Check(taken,NoiseCheckTag+"a single F press on the visible unobstructed target actually grants the flask");
                    if(taken && state.pack[glass]==1)DropFixtureStock(glass,1);
                    Check(taken && NoiseGearIdentity(true)==flask && Mathf.Abs(CurrentNoiseWear(true)-.73f)<.015f,
                        NoiseCheckTag+"the real pickup keeps floor damage and restores the original flask");
                }
                ApplyGearNoise(true,3,1,true);
                Check(state.pack[glass]==0 && state.pack[mask]==1 && state.pack[resp]==1 && state.pack[Supplies.Wood]==2,
                    NoiseCheckTag+"breaking a held flask consumes only that exact item");
                ApplyGearNoise(false,1,1,true);
                Check(state.pack[mask]==0 && CurrentNoiseGear(false)==0 && state.pack[resp]==1,
                    NoiseCheckTag+"breaking a worn mask unequips it without consuming the spare respirator");
                Open(Panel.Inventory);
                bool noPress=!RouteInventoryClose(false) && panel==Panel.Inventory;
                bool closed=RouteInventoryClose(true) && !panel.HasValue;
                Open(Panel.Pause);
                bool pauseSafe=!RouteInventoryClose(true) && panel==Panel.Pause;
                Check(noPress && closed && pauseSafe,NoiseCheckTag+"only a Tab press closes inventory, and does not close Pause");
                Open(Panel.Inventory);
                bool esc=RouteMenuEscape(true) && !panel.HasValue;
                bool duplicate=RouteMenuEscape(true) && !panel.HasValue;
                Check(esc && duplicate,NoiseCheckTag+"Escape closes one layer only even if dispatched twice in one frame");
                var shelf=new GameObject("Noise regression: sample shelf");
                var reloadShelf=new GameObject("Noise regression: same shelf after streaming");
                const string shelfId="noise-regression-shelf",shelfKey="glass/noise-regression-shelf";
                try{
                    RegisterNoiseScenery(shelf.transform,shelfId,4);
                    bool appeared=noiseScenery.TryGetValue(shelfKey,out var prop) && prop;
                    ApplyFragileNoise(shelfKey,.39f,false);
                    bool firstCrack=appeared && prop.Visual.first.activeSelf && !prop.Visual.last.activeSelf;
                    ApplyFragileNoise(shelfKey,.8f,false);
                    bool secondCrack=appeared && prop.Visual.first.activeSelf && prop.Visual.last.activeSelf;
                    ApplyFragileNoise(shelfKey,1,true);
                    RegisterNoiseScenery(reloadShelf.transform,shelfId,4);
                    bool disabled=noiseScenery.TryGetValue(shelfKey,out var reloaded) && reloaded && !reloaded.gameObject.activeSelf;
                    Check(firstCrack && secondCrack && disabled && FragileNoiseWear(shelfKey)>=1f,
                        NoiseCheckTag+"scenery displays two crack stages and remains broken when streamed back in");
                }finally{
                    shelf.SetActive(false);reloadShelf.SetActive(false);Destroy(shelf);Destroy(reloadShelf);
                }
                VerifyBowDrawInNoiseSlot();
                var keys=GameKeys.Defaults();
                int actionRow=Array.FindIndex(GameKeys.Rows,x=>x.Id==KeyCode.F);
                int walkRow=Array.FindIndex(GameKeys.Rows,x=>x.Id==KeyCode.W);
                bool defaults=actionRow>=0 && walkRow>=0 && keys[actionRow]==KeyCode.F && keys[walkRow]==KeyCode.W;
                bool edit=defaults && GameKeys.Assign(keys,actionRow,KeyCode.Home,out _);
                string encoded=GameKeys.Encode(keys);
                bool guarded=edit && !GameKeys.Assign(keys,actionRow,KeyCode.W,out _) && !GameKeys.Assign(keys,walkRow,KeyCode.Escape,out _);
                var keyEvent=new Event{type=EventType.KeyDown,keyCode=KeyCode.None,character='\u0430'};
                bool layouts=GameKeys.MatchesPhysical(KeyCode.F,keyEvent) && !GameKeys.MatchesPhysical(KeyCode.G,keyEvent);
                keyEvent.keyCode=KeyCode.Home;
                Check(layouts && GameKeys.MatchesPhysical(KeyCode.Home,keyEvent),NoiseCheckTag+"physical and Cyrillic key events resolve the same configured action");
                var decoded=GameKeys.Decode(encoded);
                var fallback=GameKeys.Decode("invalid-setting");
                Check(guarded && GameKeys.Encode(keys)==encoded && decoded[actionRow]==KeyCode.Home &&
                    fallback[actionRow]==KeyCode.F && fallback[walkRow]==KeyCode.W,
                    NoiseCheckTag+"F defaults, custom-bind round trip, duplicate/Escape rejection and invalid-settings fallback without touching PlayerPrefs");
            }finally{
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir;titleWorldSlots=oldMenu;
                verifySketchWorld=oldSketch;verifyTerrainVersion=oldTerrain;verifyWorldLayoutVersion=oldLayout;
                Open(Panel.Main);
            }
        }
    }
}
