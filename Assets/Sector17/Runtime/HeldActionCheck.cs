using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyHeldActions()
        {
            var bag=(int[])state.pack.Clone();var layout=(int[])state.packLayout.Clone();var belt=(int[])state.packBelt.Clone();
            int active=state.activeBeltSlot;float hp=health,st=stamina,batt=battery,blink=blinkClock;
            var oldTrauma=(float[])trauma.Clone();bool light=flashOn;
            int slot=BeltCount-1;
            void Equip(int id) {
                ResetStrike(); if(id>=0){state.pack[id]=Mathf.Max(2,state.pack[id]);}
                for(int i=0;i<state.packBelt.Length;i++) if(state.packBelt[i]==id+1)state.packBelt[i]=0;
                state.packBelt[slot]=id+1;SelectBelt(slot);RefreshHeldItem();PoseHeldHand(0);meleeAt=0;
            }
            void Contact(){float when=impactAt;if(when>=0)ResolveHeldImpact(when);ResolveHeldImpact(Time.time+4);}
            Equip(-1); noticeUntil=0;
            float restExtension=HandExtension();
            Check(HeldSupply<0 && CheckWristSeated() && restExtension<.84f && leadPalm.gameObject.activeInHierarchy,
                "two fists are held in guard on an empty slot");
            yield return CaptureFrame("dclass-hand-idle");
            Equip(Supplies.Hatchet);stamina=MaxStamina;meleeAt=0;Strike();
            float normalScale=Time.timeScale;
            Time.timeScale=.001f;
            void At(float p){swingBegan=Time.time-swingLength*p;PoseHeldHand(0);}
            At(0);var shoulderRest=posedShoulder;var elbowRest=posedElbow;var wristRest=posedWrist;
            At(.33f);var elbowCock=posedElbow;var shoulderCock=posedShoulder;var wristCock=posedWrist;
            Check(Vector3.Distance(shoulderRest,shoulderCock)>.08f && Vector3.Distance(elbowRest,elbowCock)>.10f &&
                wristCock.y>wristRest.y+.13f && HeldSupply==Supplies.Hatchet && CheckWristSeated(),
                "axe wind-up visibly lifts the wrist and articulates shoulder and elbow before contact");
            yield return CaptureFrame("dclass-axe-windup");
            At(HeldImpactPhase);
            var blade=heldObjects[Supplies.Hatchet].transform.TransformPoint(Hv(0,.337f,.203f));
            Vector2 bladePoint=eye.WorldToViewportPoint(blade);
            Check(Vector2.Distance(bladePoint,Vector2.one*.5f)<.024f,"hatchet cutting edge crosses reticle at contact");
            Check(Vector3.Distance(posedShoulder,shoulderCock)>.12f && Vector3.Distance(posedElbow,elbowCock)>.16f &&
                posedWrist.x<wristCock.x-.2f && posedWrist.z>wristCock.z+.15f,
                "downstroke crosses the image with shoulder drive, elbow extension and real contact timing");
            yield return CaptureFrame("dclass-axe-contact");
            Equip(-1);stamina=MaxStamina;Strike();At(0);
            Vector3 CameraPoint(Transform t)=>eye.transform.InverseTransformPoint(t.position);
            var leftStart=CameraPoint(leadPalm);var rightStart=CameraPoint(freePalm);
            At(.235f); var pulled=CameraPoint(leadPalm);
            yield return CaptureFrame("guard-left-windup");
            At(HeldImpactPhase);
            var jab=CameraPoint(leadPalm);
            Check(leadStrike && pulled.z<leftStart.z-.035f && jab.z>leftStart.z+.18f && Mathf.Abs(jab.x)<.075f &&
                CameraPoint(freePalm).y>rightStart.y+.026f && CheckWristSeated(),"left jab extends while right covers");
            yield return CaptureFrame("dclass-punch");
            At(.77f);yield return CaptureFrame("guard-left-return");
            At(1);Check(Vector3.Distance(CameraPoint(leadPalm),leftStart)<.015f,"lead hand returns to guard");
            Contact();meleeAt=0;Strike();At(.275f);
            yield return CaptureFrame("guard-right-windup");
            At(HeldImpactPhase);
            Check(!leadStrike && CameraPoint(freePalm).z>rightStart.z+.2f && Mathf.Abs(posedWrist.x)<.075f &&
                CameraPoint(leadPalm).y>leftStart.y+.026f && HandExtension()<.84f,"right cross alternates with the lead jab");
            yield return CaptureFrame("guard-right-contact");
            var barrier=art.Box(generated,"Проверка у стены",generated.InverseTransformPoint(eye.transform.position+eye.transform.forward*.41f),
                Hv(2,2,.085f),art.Concrete,true);
            barrier.transform.rotation=eye.transform.rotation;
            Physics.SyncTransforms();At(HeldImpactPhase);
            Check(armSpace.localScale.x<.47f && CameraPoint(flexBase[1]).z<.36f && CheckWristSeated(),
                "nearby wall keeps the extended fist and both wrists on the camera side");
            barrier.SetActive(false);Destroy(barrier);Physics.SyncTransforms();
            Equip(-1);Time.timeScale=normalScale;
            // Real game targeting, not a mock damage counter: first prove the dummy is a valid melee target.
            var pos=pawn.position+pawn.forward*1.35f;
            var dummy=Creature.Create(art,generated,generated.InverseTransformPoint(pos),"173");
            Encounter.Creatures.Add(dummy);blinkClock=0;Physics.SyncTransforms();
            var q=Quaternion.LookRotation(dummy.Eyes-eye.transform.position).eulerAngles;
            yaw=q.y;pitch=Mathf.DeltaAngle(0,q.x);pawn.rotation=Quaternion.Euler(0,yaw,0);
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);Physics.SyncTransforms();
            Check(BestCreature(2.35f,.77f)==dummy,"held-action fixture is in actual melee range and line of sight");
            bool clips=SwingClip(-1) && SwingClip(Supplies.Hatchet);
            for(int i=0;i<=Supplies.Workbench;i++) if(i!=Supplies.Hatchet) clips &= !SwingClip(i) && HeldContactPhase(i)>.47f;
            Check(clips,"only the empty hand and hatchet select a combat wind-up; every original non-weapon item selects an application gesture");
            float creatureHP=dummy.HitPoints;
            Equip(0); health=MaxHealth*.4f;stamina=0;int kits=state.pack[0];float hurt=health;
            Strike();Strike(); 
            Check(impactAt>Time.time && state.pack[0]==kits && health==hurt && Mathf.Approximately(stamina,0),
                "using medkit starts even at zero stamina; effect deferred, no attack cost");
            ResolveHeldImpact(impactAt-.01f);Check(state.pack[0]==kits,"medkit not consumed during preparation");
            Contact();
            Check(state.pack[0]==kits-1 && health>hurt && dummy.HitPoints==creatureHP,"medkit applies exactly once, heals instead of dealing melee damage");
            Equip(Supplies.Stone);int resources=state.pack[Supplies.Stone];Strike();Contact();
            Check(state.pack[Supplies.Stone]==resources && dummy.HitPoints==creatureHP,"inspecting a raw stone neither attacks nor consumes it");
            Equip(11);Strike();Contact();Check(dummy.HitPoints==creatureHP && state.pack[11]>=2,"multitool uses inspection, never attacks");
            Equip(Supplies.Flashlight);battery=100;flashOn=false;UpdateFlashlightPower();Strike();
            Check(flash!=null && !flash.enabled,"flashlight use waits for thumb contact");Contact();
            Check(flash.enabled && dummy.HitPoints==creatureHP,"flashlight use switches beam without striking target");
            Equip(-1);stamina=MaxStamina;Strike();ResolveHeldImpact(impactAt-.004f);
            Check(dummy.HitPoints==creatureHP,"fist waits for the knuckles to reach the target");Contact();
            Check(dummy.HitPoints<creatureHP,"empty hand retains a working melee swing");
            float afterJab=dummy.HitPoints;
            meleeAt=0;Strike();Contact();
            Check(!leadStrike && fistContact && Mathf.Abs((afterJab-dummy.HitPoints)-(creatureHP-afterJab))<.01f,
                "rear fist makes one impact per swing and selects the contact recoil");
            Encounter.Creatures.Remove(dummy);dummy.gameObject.SetActive(false);Destroy(dummy.gameObject);
            Equip(2);int wraps=state.pack[2];Strike();ToggleInventory();ResolveHeldImpact(Time.time+1);
            Check(state.pack[2]==wraps && impactAt<0,"opening inventory cancels pending item use");ToggleInventory();
            Equip(2);stamina=MaxStamina;noticeUntil=0;Strike();
            Time.timeScale=.20f;
            yield return new WaitForSeconds(.23f);
            yield return CaptureFrame("held-use-bandage");
            Time.timeScale=1;ResetStrike();meleeAt=0;
            state.pack=bag;state.packLayout=layout;state.packBelt=belt;SelectBelt(active);RefreshHeldItem();
            health=hp;stamina=st;battery=batt;flashOn=light;blinkClock=blink;
            System.Array.Copy(oldTrauma,trauma,trauma.Length);UpdateFlashlightPower();noticeUntil=0;
        }
    }
}
