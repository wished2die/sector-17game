using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool captureWeaponPose;
        IEnumerator CaptureWeapon(string frame)
        {
            // Hold the exact sub-frame for the asynchronous screen readback.
            captureWeaponPose=true;
            try{
                PoseHeldHand(0);noticeUntil=0;
                yield return CaptureFrame("cinder-"+frame);
            }finally{captureWeaponPose=false;}
        }
        IEnumerator VerifyCinder(List<RangedItem> weapons)
        {
            ClearEffects();
            bool valid=true;
            var samples=new HashSet<AudioClip>();
            foreach(var w in weapons)
            {
                var sound=Voice(w);
                float load=LoadsOne(w)?w.Reload*.39f:w.Reload;
                valid&=sound.A&&sound.B&&sound.Load&&samples.Add(sound.A)&&samples.Add(sound.B)&&
                    samples.Add(sound.Load)&&Mathf.Abs(sound.Load.length-load)<.045f;
                if(w.Family==RangedFamily.Bow)
                    valid&=sound.Draw&&Mathf.Abs(sound.Draw.length-w.Charge)<.04f;
            }
            Check(valid&&samples.Count==weapons.Count*3,"cinder: 37 unique report pairs, timed reloads and bow draw clips");
            Check(emberMaterial&&emberMaterial.shader.isSupported&&flashMesh&&brassMesh[1]&&dentMesh[2],
                "cinder: player includes the flash shader, hull and impact meshes");
            foreach(string code in new[]{"bow_hunt","bow_compound","crossbow_field","crossbow_mini"})
            {
                var w=weapons.Find(g=>g.Code==code);
                bool bow=w.Family==RangedFamily.Bow;
                RangedTestEquip(w);SetLoadedRanged(w.Item,1);state.pack[w.Ammo]=3;
                RangedTestWait(1.7f);
                var rig=heldObjects[w.Item].GetComponent<FieldWeaponRig>();
                yield return CaptureWeapon(code+"-rest");
                float atRest=rig.StringCentre.z;
                RangedTestWait(.3f,aim:true);
                if(bow){
                    RangedTestInput(down:true,held:true,aim:true);
                    RangedTestWait(w.Charge+.04f,held:true,aim:true);
                }
                yield return CaptureWeapon(code+"-aim");
                var tail=rig.transform.Find("Снаряд").TransformPoint(bow?Hv(-.041f,.091f,0):Hv(0,.108f,.128f));
                bool seated=rig.HasRound&&Vector3.Distance(rig.transform.TransformPoint(rig.StringCentre),tail)<.002f;
                Check(seated&&RangedAimBlend>.98f&&(!bow||
                    (atRest-rig.Nock.z>.31f&&Mathf.Abs(rig.transform.localScale.x-.76f)<.001f&&DropItemArt.TargetExtent(w.Item)>1.47f)),
                    "cinder: "+code+" drawn to the arrow with correct size and sight");
                int cases=nextCase;
                if(bow)RangedTestInput(up:true,aim:true);
                else RangedTestInput(down:true,held:true,aim:true);
                RangedTestWait(.05f,aim:true);
                yield return CaptureWeapon(code+"-loose");
                Check(!rig.HasRound&&!flashActive&&cases==nextCase&&LoadedRanged(w.Item)==0&&rig.StringCentre.z>.17f,
                    "cinder: "+code+" release frees the string with no hot brass");
                RangedTestWait(.075f);
                RangedTestWait(w.Reload*.32f);
                yield return CaptureWeapon(code+"-pull");
                bool handling=!rig.HasRound&&manipulation.clip==Voice(w).Load&&state.pack[w.Ammo]==3;
                RangedTestWait(w.Reload*.30f);
                yield return CaptureWeapon(code+"-seat");
                bool visible=rig.HasRound;
                RangedTestWait(w.Reload+.4f);
                PoseHeldHand(0);
                Check(handling&&visible&&rig.HasRound&&!RangedReloading&&!nocking&&
                    state.pack[w.Ammo]==(bow?3:2)&&LoadedRanged(w.Item)==(bow?0:1),
                    "cinder: "+code+" nocks the next round and preserves supply accounting");
                CancelRanged();
            }
            var gun=weapons.Find(g=>g.Code=="rifle_issued");
            RangedTestEquip(gun);SetLoadedRanged(gun.Item,gun.Capacity);RangedTestWait(1);
            PoseHeldHand(0);
            int start=nextCase;
            RangedTestInput(down:true,held:true);
            StepEffects(.009f);
            yield return CaptureWeapon("rifle-flash");
            Check(flashActive&&flashLight.isActiveAndEnabled&&nextCase==start+1&&brass[start%brass.Length].Body.gameObject.activeSelf,
                "cinder: rifle flashes, lights the environment and ejects exactly one case");
            StepEffects(.05f);
            RangedTestWait(.075f);
            yield return CaptureWeapon("rifle-case");
            for(int i=0;i<32;i++)StepEffects(.05f);
            Check(!flashActive&&brass[start%brass.Length].Bounces>0,"cinder: muzzle cools and case collides with real ground");
            var revolver=weapons.Find(g=>g.Code=="revolver_field");
            RangedTestEquip(revolver);SetLoadedRanged(revolver.Item,3);state.pack[revolver.Ammo]=6;
            RangedTestWait(1);start=nextCase;RangedTestInput(down:true,held:true);
            bool stays=nextCase==start;
            RangedTestInput(reload:true);RangedTestWait(.49f);
            Check(stays&&nextCase==start+1,"cinder: cylinder retains empty brass until the reload");
            ClearEffects();
            CancelRanged();
        }
    }
}
