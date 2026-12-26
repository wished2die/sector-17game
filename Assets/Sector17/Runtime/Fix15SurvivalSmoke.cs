using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Random=UnityEngine.Random;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyFix15Survival()
        {
            const string tag="FIX15 survival: ";
            if(!SaveDisk.TestMode){Check(false,tag+"requires disposable saves");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;var menu=titleWorldSlots;
            bool oldSketch=verifySketchWorld, oldCreative=creativeMode;
            int tv=verifyTerrainVersion,lv=verifyWorldLayoutVersion,sv=verifyShopVersion,bv=verifyBridgeStyleVersion,uv=verifyUrbanStyleVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"FIX15-Survival-"+Guid.NewGuid().ToString("N"));
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=4;
                if(!OpenWildFixture(1,781433)){Check(false,tag+"fixture");yield break;}
                creativeMode=false;damageGrace=0;health=42;stamina=19;energy=21;
                var beforeTrauma=trauma[0];var beforeInfection=infection;
                creativeMode=true;
                Damage(1000,0);CreatureAttack("049",1000,PlayerPosition+Vector3.forward);
                health=0;stamina-=1000;energy-=1000;Lose();
                Check(health==MaxHealth&&stamina==MaxStamina&&energy==MaxEnergy&&trauma[0]==beforeTrauma&&infection==beforeInfection&&panel!=Panel.Lost,
                    tag+"creative blocks direct and status-style vital loss, ordinary damage/attack, forced death");
                creativeMode=false;
                Check(health==42&&stamina==19&&energy==21,tag+"return to survival retains original vitals without free healing");
                health=MaxHealth;stamina=MaxStamina;energy=MaxEnergy;
                Damage(4,0);Check(health<MaxHealth,tag+"survival damage still works");
                health=MaxHealth;

                Check(Fix15MushroomAssets.Ready,tag+"all three authored mushroom prefabs available");
                if(!Fix15MushroomAssets.Ready)yield break;
                Check(Supplies.Mushroom==Supplies.Scp714+1&&Supplies.CookedMushroom==Supplies.Mushroom+1&&state.pack.Length>=Supplies.Id.Length,
                    tag+"appended IDs and resized storage, no re-indexing");
                EnsurePackArt();
                Check(packIcons[Supplies.Mushroom]&&packIcons[Supplies.CookedMushroom],tag+"runtime icon generation from two real meshes");

                Vector3 mushroom=default;Vector2Int cell=default;int ordinal=0;bool planned=false;
                var origin=world.Coordinate(world.Base);
                for(int ring=0;ring<=20&&!planned;ring++)
                for(int z=-ring;z<=ring&&!planned;z++)
                for(int x=-ring;x<=ring&&!planned;x++){
                    if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                    var c=origin+new Vector2Int(x,z);
                    for(int i=0;i<2;i++)if(world.NaturalMushroomPoint(c,i,out mushroom,out _)){cell=c;ordinal=i;planned=true;break;}
                }
                Check(planned,tag+"a seeded natural mushroom group exists");if(!planned)yield break;
                string key="forage/"+WorldLayout.Key(cell.x,cell.y)+"/mushroom/"+ordinal;
                TransportAt(mushroom+Vector3.up*.15f);yield return null;Physics.SyncTransforms();
                var item=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Key==key&&i.Kind==ActionKind.Gather);
                bool aimed=false;
                if(item)for(int i=0;i<8&&!aimed;i++){
                    var pos=item.transform.position+Quaternion.Euler(0,45*i,0)*Vector3.forward*1.35f;
                    if(NoclipGroundAt(pos,out var feet))aimed=TransportAim(item,feet);
                }
                Check(item&&aimed&&FindInteraction()==item,tag+"real ordinary F ray reaches scanned authored mushroom cluster");
                if(!item||!aimed)yield break;
                if(!Application.isBatchMode)yield return CaptureFrame("fix15-mushroom-ground");
                int stock=state.pack[Supplies.Mushroom];AdvanceInteraction(item,true,true,.02f);
                Check(state.pack[Supplies.Mushroom]==stock+1&&Harvested(key),tag+"one pickup increments actual inventory and stable collected key");

                var randomBefore=Random.state;int forced=-1;
                for(int i=1;i<100;i++){Random.InitState(i);if(Random.value<.22f){forced=i;break;}}
                if(forced>=0)Random.InitState(forced);
                UseSupply(Supplies.Mushroom);Random.state=randomBefore;
                Check(state.pack[Supplies.Mushroom]==stock&&state.mushroomPoisonRemaining>0,
                    tag+"eating raw mushroom consumes one item and deterministic hidden bad roll poisons");
                state.mushroomPoisonRemaining=0;

                if(!world.TryNearestWildernessRuin(PlayerPosition,WildernessKind.Firepit,out var site,22)){
                    Check(false,tag+"natural campfire missing");yield break;}
                var at=new Vector3(site.Center.x,world.Height(site.Center.x,site.Center.y),site.Center.y);
                TransportAt(at+Vector3.back*1.6f+Vector3.up*.18f);yield return null;
                var stove=Array.Find(generated.GetComponentsInChildren<FieldStove>(),s=>s.Device!=null&&s.Device.campfire&&(s.Device.position-at).sqrMagnitude<1f);
                if(!stove||!AimRefinedFire(stove)){Check(false,tag+"real natural hearth F ray");yield break;}
                var action=stove.GetComponent<Interaction>();var dev=stove.Device;
                dev.lit=false;dev.cookReadyAt=0;dev.cookingMushroom=false;
                state.pack[Supplies.Stone]=Mathf.Max(1,state.pack[Supplies.Stone]);int stones=state.pack[Supplies.Stone];
                state.pack[Supplies.Mushroom]=Mathf.Max(1,state.pack[Supplies.Mushroom]);
                state.pack[Supplies.RawMeat]=Mathf.Max(1,state.pack[Supplies.RawMeat]);
                int raw=state.pack[Supplies.Mushroom],meat=state.pack[Supplies.RawMeat],cooked=state.pack[Supplies.CookedMushroom];
                void EquipFood(int id){
                    ResetStrike();meleeAt=0;int slot=Array.IndexOf(state.packBelt,id+1);if(slot<0){slot=0;state.packBelt[slot]=id+1;}
                    SelectBelt(slot);RefreshHeldItem();PoseHeldHand(0);
                }
                EquipFood(Supplies.Mushroom);
                var focused=FindInteraction();if(focused==action)AdvanceInteraction(action,true,true,.02f);
                Check(focused==action&&dev.cookReadyAt==0&&state.pack[Supplies.Mushroom]==raw&&state.pack[Supplies.RawMeat]==meat,tag+"cold fire refuses both recipes (no ingredients consumed)");
                EquipFood(Supplies.Stone);
                bool ignite=FindInteraction()==action&&TryKindle()&&pendingFire==stove;
                if(ignite)StrikeFlint(true,.10f);
                Check(ignite&&dev.lit&&state.pack[Supplies.Stone]==stones,tag+"real ignition doesn't consume stone");
                if(!dev.lit)yield break;ResetStrike();yield return null;yield return null;
                EquipFood(Supplies.Mushroom);
                focused=FindInteraction();if(focused==action)AdvanceInteraction(action,true,true,.02f);
                double timer=TimeSpan.FromTicks(dev.cookReadyAt-DateTime.UtcNow.Ticks).TotalSeconds;
                Check(focused==action&&dev.cookingMushroom&&state.pack[Supplies.Mushroom]==raw-1&&state.pack[Supplies.RawMeat]==meat&&timer>7.5&&timer<=9,
                   tag+"held mushroom selects dedicated nine-second recipe; existing meat stock unchanged");
                if(dev.cookReadyAt<=0)yield break;
                // Wait the actual UTC deadline; don't force cookReadyAt=1.
                yield return new WaitForSecondsRealtime(Mathf.Max(0,(float)timer)+.15f);
                if(FindInteraction()==action)AdvanceInteraction(action,true,true,.02f);
                Check(dev.cookReadyAt==0&&state.pack[Supplies.CookedMushroom]==cooked+1,tag+"actual timed cooked output collected into inventory");
                state.mushroomPoisonRemaining=0;UseSupply(Supplies.CookedMushroom);
                Check(state.mushroomPoisonRemaining==0&&state.pack[Supplies.CookedMushroom]==cooked,tag+"cooked mushroom eats without starting poison");

                // Direct contact fixture: the real scene remains loaded and controller enabled.
                // Teleport establishes contact for isolated testing rather than asserting walkability.
                float hp=health=MaxHealth; var safe=dev.position+Vector3.back*1.8f;safe.y=world.Height(safe.x,safe.z)+.1f;
                TransportAt(safe);damageGrace=0;TickCampfireContact(.8f);
                Check(!inCampfireFlame&&health==hp,tag+"player close to real flame but outside hot capsule takes zero damage");
                TransportAt(dev.position+Vector3.up*.11f);damageGrace=0;Physics.SyncTransforms();TickCampfireContact(.8f);
                Check(inCampfireFlame&&health<hp,tag+"direct contact with actual active fire deals periodic damage");
                if(!Application.isBatchMode)yield return CaptureFrame("fix15-hearth-contact");
                creativeMode=true;TickCampfireContact(.8f);Check(health==MaxHealth,tag+"creative contact with active fire harmless");creativeMode=false;
                bool off=ExtinguishHearth(dev);
                yield return null;yield return null;
                TransportAt(dev.position+Vector3.up*.11f);damageGrace=0;hp=health;TickCampfireContact(.8f);
                Check(off&&!dev.lit&&!inCampfireFlame&&Mathf.Approximately(health,hp),tag+"same contact with extinguished fire causes no burn");
                bool saved=WriteCurrentCheckpoint()&&SelectFixtureWorld(1);Open(null);
                Check(saved&&Harvested(key)&&state.pack[Supplies.CookedMushroom]==cooked,
                    tag+"seeded pickup and food consumption survive real disk reload");
                if(!Application.isBatchMode)yield return CaptureFrame("fix15-hearth-cold");
            }finally{
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;titleWorldSlots=menu;
                verifySketchWorld=oldSketch;verifyTerrainVersion=tv;verifyWorldLayoutVersion=lv;verifyShopVersion=sv;verifyBridgeStyleVersion=bv;verifyUrbanStyleVersion=uv;
                creativeMode=oldCreative;Open(Panel.Main);
            }
        }
    }
}
