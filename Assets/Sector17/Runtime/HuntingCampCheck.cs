using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyHuntingCamp()
        {
            string tag="Camp: ";
            bool soundsReady=true;
            foreach(var sound in new[]{"slice","swish","flint","thud","beast","growl","cow","hen","sheep","pig","boar","deer","wood-set","sizzle"})
                soundsReady&=clips.TryGetValue(sound,out var clip) && clip.length>.04f;
            var bank=RustRecordedAudioBank.Current;
            soundsReady &= bank && bank.CrashImpact && bank.CrashImpact.length>.04f &&
                bank.CampfireCrackle && bank.CampfireCrackle.length>.04f;
            Check(soundsReady,tag+"recorded impact and campfire plus existing animal sound clips load");
            var site=IndustrialArt.Group(generated,"Fixture",PlayerPosition+Vector3.up*35);
            art.SiteEquipment(site,SiteKind.Outpost,13,9,3.9f,true);
            Physics.SyncTransforms();
            bool Blocks(float x,float z)=>Physics.Raycast(site.TransformPoint(x,1,z-1),site.forward,1.3f,1<<8,QueryTriggerInteraction.Ignore);
            Check(Blocks(10.9f,-6.86f)&&Blocks(-10.9f,-6.86f)&&Blocks(9.3f,-7.90f)&&Blocks(6.21f,-5.7f)&&!Blocks(0,-7.90f),
                tag+"both utility poles, cable fence and buttress block movement and leave gate open");
            Check(!Physics.CheckBox(site.TransformPoint(-10.9f,.84f,-10.9f),new Vector3(.94f,.8f,2.03f),
                site.rotation,1<<8,QueryTriggerInteraction.Ignore) &&
                !Physics.Linecast(site.TransformPoint(4.55f,1.58f,-10.87f),site.TransformPoint(4.55f,.62f,-9.15f),1<<8,
                    QueryTriggerInteraction.Ignore),tag+"parking space and full-height approach to first tree remain clear");
            Destroy(site.gameObject);

            Open(Panel.Inventory);
            creativeMode=false;
            state.pack[Supplies.Stone]=4;state.pack[Supplies.Wood]=1;state.pack[Supplies.Stick]=1;
            SyncPackSlots();
            var fireRecipe=Array.Find(QuickRecipes,r=>r.Result==Supplies.Campfire);
            var knifeRecipe=Array.Find(QuickRecipes,r=>r.Result==Supplies.StoneKnife);
            Check(QuickCraft(fireRecipe)&&QuickCraft(knifeRecipe)&&state.pack[Supplies.Stone]==1&&state.pack[Supplies.Wood]==0 &&
                state.pack[Supplies.Campfire]==1&&state.pack[Supplies.StoneKnife]==1,tag+"craft one campfire and one stone knife and retain ignition stone");
            Open(null);
            void Equip(int item)
            {
                ResetStrike();meleeAt=0;
                state.pack[item]=Mathf.Max(1,state.pack[item]);
                int slot=Array.IndexOf(state.packBelt,item+1);
                if(slot<0){slot=0;state.packBelt[slot]=item+1;}
                SelectBelt(slot);RefreshHeldItem();PoseHeldHand(0);
            }
            Equip(Supplies.Berries);
            yield return CaptureFrame("camp-berries");
            foreach(int blade in new[]{Supplies.StoneKnife,Supplies.BoneKnife})
            {
                Equip(blade);
                yield return CaptureFrame(blade==Supplies.StoneKnife?"camp-stone-knife":"camp-bone-knife");
                var grip=GripFor(blade);
                bool closed=true;
                for(int digit=0;digit<4;digit++)
                {
                    Vector3 tip=freePalm.InverseTransformPoint(tipPoint[digit].position)-(grip.contact-WristJoint);
                    float radial=new Vector2(tip.y,tip.z).magnitude;
                    closed &= Mathf.Abs(tip.x)<.05f && tip.y<0 && radial>grip.radius-.002f && radial<grip.radius+.018f;
                }
                Check(closed,tag+"four fingertips wrap the handle of "+Supplies.Name[blade]);
            }
            var aimRotation=eye.transform.rotation;
            var elevated=PlayerPosition+Vector3.up*25;
            var oldEye=eye.transform.position;
            var foe=Creature.Create(art,generated,elevated+Vector3.forward*1.6f,"049-2");
            eye.transform.SetPositionAndRotation(elevated+Vector3.up,Quaternion.identity);
            Physics.SyncTransforms();
            Check(MeleeTrace(out var strike)&&strike.collider.GetComponentInParent<Creature>()==foe,tag+"reticle contacts creature controller");
            float hp=foe.HitPoints;
            stamina=MaxStamina;
            Strike();ResolveHeldImpact(impactAt);
            Check(foe.HitPoints<hp && foe.RetreatUntil>Time.time && foe.GetComponentInChildren<BladeTip>(),
                tag+"equipped bone knife causes damage and embeds at contact");
            var wall=art.Box(generated,"Fixture wall",eye.transform.position+Vector3.forward*.7f,new Vector3(2,2,.1f),art.Metal,true);
            Physics.SyncTransforms();
            Check(!MeleeTrace(out _),tag+"a solid wall blocks a knife thrust");
            eye.transform.SetPositionAndRotation(oldEye,aimRotation);
            Destroy(foe.gameObject);Destroy(wall);
            Equip(Supplies.Campfire);
            UpdateWorkbenchPreview();
            Check(benchGhost && benchGhost.activeSelf && previewKit==Supplies.Campfire &&
                Array.TrueForAll(benchGhost.GetComponentsInChildren<Collider>(),c=>!c.enabled),
                tag+"fire ring preview has no solid hitboxes");
            HideWorkbenchPreview();
            Equip(Supplies.Stone);
            var dev=new FieldDevice{campfire=true,position=PlayerPosition+Vector3.right*1.9f};
            state.devices.Add(dev);world.Register(dev);
            var action=Array.Find(generated.GetComponentsInChildren<FieldStove>(),s=>s.Device==dev);
            Check(action!=null && !NearFlame(PlayerPosition,4,out _),tag+"cold camp gives no regeneration");
            if(action){
                int stock=state.pack[Supplies.RawMeat]=1;
                UseStove(action.GetComponent<Interaction>());
                bool cold=state.pack[Supplies.RawMeat]==stock;
                Physics.SyncTransforms();
                eye.transform.LookAt(action.transform);
                bool starts=TryKindle() && pendingFire==action && lightingStroke;
                StrikeFlint(false,0);
                bool released=!dev.lit;
                Equip(Supplies.Stone);TryKindle();StrikeFlint(true,.8f);
                bool missed=!dev.lit;
                Equip(Supplies.Stone);TryKindle();StrikeFlint(true,.1f);
                Check(starts && released && missed && dev.lit && state.pack[Supplies.Stone]==1,
                    tag+"held flint needs a contact, can miss, relights and keeps the stone");
                ResetStrike();
                eye.transform.rotation=aimRotation;
                UseStove(action.GetComponent<Interaction>());
                var seconds=TimeSpan.FromTicks(dev.cookReadyAt-DateTime.UtcNow.Ticks).TotalSeconds;
                Check(cold && seconds>7 && seconds<=9 && state.pack[Supplies.RawMeat]==0,tag+"cooking needs a lit fire and takes 9 seconds");
                dev.cookReadyAt=1;
                UseStove(action.GetComponent<Interaction>());
                Check(dev.cookReadyAt==0 && state.pack[Supplies.Roast]>0 && NearFlame(PlayerPosition,4,out _),tag+"collect roast and detect heat");
                float previousHp=health=MaxHealth*.5f;
                stamina=energy=0;recoveryAt=0;cardiacAt=-1;infection=0;
                RestAtFire(1);
                Check(health>previousHp && stamina>0 && energy>0,tag+"warmth restores all three reserves");
                yield return null;
                Check(action.Fire.activeInHierarchy && action.Fire.GetComponentInChildren<Light>()!=null,tag+"lit fire has live flames and a local light");
            }

            var animal=world.SummonTestAnimal(WildlifeSpecies.Boar,0,PlayerPosition,Vector3.forward);
            Check(animal!=null,tag+"spawn wild animal");
            if(animal!=null){
                // Keep the fire inside its ten-metre reaction radius even if the
                // nearest free spawn was on the outer ring of the terrain search.
                if((animal.Root.position-dev.position).sqrMagnitude>81)
                    animal.Root.position=dev.position+Vector3.forward*5;
                animal.Sense=0;
                world.TickLandFauna(PlayerPosition,.03f);
                Check(animal.Mood==WildlifeMood.Flee && (animal.Threat-dev.position).sqrMagnitude<.01f,
                    tag+"boar flees the lit camp instead of the observer");
                animal.Mood=WildlifeMood.Idle;
                var hit=animal.Root.GetComponent<WildlifeHitbox>();
                animal.Health=KnifePower(Supplies.BoneKnife)+1;
                HitWildlife(hit.Body,KnifePower(Supplies.BoneKnife),PlayerPosition,true);
                Check(animal.Health==1 && animal.Mood==WildlifeMood.Flee && hit.GetComponents<Collider>().Length>=3,
                    tag+"knife damage, immediate flight and compound animal hitbox");
                HitWildlife(hit.Body,KnifePower(Supplies.StoneKnife),PlayerPosition,true);
                Check(animal.Health==0 && hit.Meat>0,tag+"second knife can kill and leave harvestable meat");
                for(int i=0;i<3;i++)HitWildlife(hit.Body,1,PlayerPosition,true);
                Check(state.pack[Supplies.RawMeat]>0,tag+"three cuts recover meat");
            }
            var car=world.VehicleNear(PlayerPosition,150);
            if(car){
                car.Damage=0;car.Speed=3;car.ImpactTime=0;
                impactPoint=car.transform.TransformPoint(.9f,.83f,0);impactNormal=car.transform.right;
                VehicleImpact(car,true);
                Check(car.Marks.Count==1&&!car.Marks[0].dent&&!car.Wrecked,tag+"glancing contact scratches panel");
                impactPoint=car.transform.TransformPoint(0,.84f,2);impactNormal=-car.transform.forward;
                for(int i=0;i<2;i++){car.Speed=18;car.ImpactTime=0;VehicleImpact(car,true);}
                Check(car.Wrecked && car.Speed==0 && car.Saved!=null && car.Saved.marks.Exists(m=>m.dent),
                    tag+"hard impacts dent panels, persist damage and stop car");
            }
            else Check(false,tag+"locate a vehicle for impact test");
        }
    }
}
