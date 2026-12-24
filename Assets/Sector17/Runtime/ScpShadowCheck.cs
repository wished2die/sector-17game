using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ShadowProof="SCP shadow stage: ";
        IEnumerator VerifyScpShadowStage()
        {
            const int seed=874280;
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(seed,AntiMemory,newWorld:true,respawn:true);yield return null;
            MoveTo(Location.Wing,"qa/scp-shadow/wing");yield return null;
            var room=interior;Check(room!=null&&room.Bay017&&room.Resident017,ShadowProof+"real dedicated B2 017 room and resident");
            if(room==null||!room.Bay017||!room.Resident017)yield break;
            Open(Panel.Tablet);Time.timeScale=1f;
            bool previousCreative=creativeMode;
            bool prevFlash=flash&&flash.enabled;
            var fixture=IndustrialArt.Group(room.Structure,"QA only | actual shadow-light arena",new Vector3(118,0,-56));
            void Box(Vector3 pos,Vector3 scale,out GameObject item){
                item=GameObject.CreatePrimitive(PrimitiveType.Cube);item.layer=8;
                item.transform.SetParent(fixture,false);item.transform.localPosition=pos;item.transform.localScale=scale;
            }
            Box(new Vector3(0,-.15f,0),new Vector3(20,.3f,20),out var floor);
            Vector3 At(float x,float z,float y=.05f)=>fixture.position+new Vector3(x,y,z);
            Light Spot(Vector3 at,Vector3 target,float intensity=2400f,float range=7f,float angle=37f){
                var obj=new GameObject("QA real spotlight");obj.transform.SetParent(fixture,false);obj.transform.position=at;obj.transform.LookAt(target);
                var l=obj.AddComponent<Light>();l.type=LightType.Spot;HdrpWorldLighting.InitPunctual(l);
                l.lightUnit=LightUnit.Candela;l.intensity=intensity;l.range=range;l.spotAngle=angle;
                l.innerSpotAngle=angle*.8f;l.shadows=LightShadows.Soft;return l;
            }
            void Place(Creature who,Vector3 at,Quaternion facing){
                var cc=who.GetComponent<CharacterController>();cc.enabled=false;who.transform.SetPositionAndRotation(at,facing);cc.enabled=true;Physics.SyncTransforms();
            }
            void Player(Vector3 at,Vector3 view){
                Teleport(at,0);controller.Move(Vector3.down*.14f);eye.transform.LookAt(view);Physics.SyncTransforms();
                damageGrace=0;rollClock=0;blinkClock=0;
            }
            void Step(Creature who,float dt=.12f){who.Tick(this,room,false,dt);Physics.SyncTransforms();}
            bool Rig(Creature who,string code){
                var v=who.RosterVisual;
                return v&&v.Valid&&v.sourceCode==code&&v.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(m=>m&&m.sharedMesh&&m.sharedMesh.vertexCount>0)&&v.animator&&v.hasWalk;
            }
            var shadeProfile=Array.Find(Profiles,p=>p.code=="280");
            var child=room.SpawnAt(At(0,0),"017",Shadow017Profile);child.TestSpawn=true;
            var shade=room.SpawnAt(At(4,0),"280",shadeProfile);shade.TestSpawn=true;
            string factionBefore=JsonUtility.ToJson(state.factionWar);
            try
            {
                if(flash)flash.enabled=false;creativeMode=true;
                Player(At(0,8),At(0,0)+Vector3.up);
                Check(!Array.Exists(Profiles,p=>p.code=="017")&&room.Resident173&&room.Resident106,
                    ShadowProof+"original seeded profile set and B2 actors remain unchanged");
                Check(Rig(room.Resident017,"017")&&Rig(child,"017")&&Rig(shade,"280")&&shade.RosterVisual.HasRetreatEyes,
                    ShadowProof+"actual new authored-size skinned 017 and 280 visuals / dedicated retreat eyes");
                Check(Mathf.Abs(child.GetComponent<CharacterController>().height-.8f)<.005f&&
                    Mathf.Abs(shade.GetComponent<CharacterController>().height-1.9f)<.005f,
                    ShadowProof+"gameplay hitboxes reflect the real model heights");
                room.ShadowCellPower(true);InvalidateShadowSources();Physics.SyncTransforms();
                var lamps=room.Shadow017Lamps;
                Check(lamps!=null&&lamps.Length==6&&lamps.All(l=>l&&l.isActiveAndEnabled&&l.type==LightType.Spot&&l.shadows!=LightShadows.None)&&
                    room.Feeds.Any(f=>f.Label.StartsWith("017",StringComparison.Ordinal)),ShadowProof+"six actual HDRP arc lamps and CCTV in B2");
                var cellLight=SampleShadowLights(room.Resident017,room.Resident017.Position+Vector3.up*.43f);
                Check(cellLight.Clear>2.5f&&cellLight.Directions>=3&&!cellLight.CastByPlayer,
                    ShadowProof+"multiple physical lamp directions illuminate the acrylic cell");
                room.ShadowCellPower(false);
                Check(lamps.Count(l=>l.enabled)==1&&lamps[3].enabled,
                    ShadowProof+"blackout leaves one genuine backup lamp, not simulated screen brightness");
                room.ShadowCellPower(true);
                Check(lamps.All(l=>l.enabled),ShadowProof+"real main lamps restore after power");
                Place(child,At(0,0),Quaternion.Euler(0,180,0));
                var p=child.Position+Vector3.up*.43f;
                var lamp=Spot(At(0,-4,.56f),p);
                InvalidateShadowSources();
                Player(At(1.7f,-1.7f),child.Eyes);
                var side=SampleShadowLights(child,p);lamp.enabled=false;
                var dark=SampleShadowLights(child,p);lamp.enabled=true;
                Check(side.Clear>.45f&&!side.CastByPlayer&&dark.Clear<.22f&&!dark.CastByPlayer,
                    ShadowProof+"unblocked real light and true darkness do not trigger 017");
                Player(At(0,-1.7f),child.Eyes);
                var blocked=SampleShadowLights(child,p);
                Check(blocked.CastByPlayer&&blocked.PlayerShadow>.4f&&blocked.Clear<.25f,
                    ShadowProof+"actual player capsule occludes the beam at SCP-017");
                Box(new Vector3(0,.70f,-2.8f),new Vector3(2f,1.4f,.12f),out var wall);Physics.SyncTransforms();
                var opaque=SampleShadowLights(child,p);
                Check(!opaque.CastByPlayer&&opaque.Clear<.22f,ShadowProof+"a wall blocks the light; a hidden player isn't the shadow caster");
                wall.SetActive(false);Destroy(wall);Physics.SyncTransforms();
                var cross1=Spot(At(-2.2f,0,.62f),p);var cross2=Spot(At(2.2f,0,.62f),p);var cross3=Spot(At(0,2.2f,.62f),p);
                InvalidateShadowSources();var safe=SampleShadowLights(child,p);
                Check(safe.Clear>1.5f&&safe.Directions>=3&&!safe.CastByPlayer,ShadowProof+"cross-light prevents the one blocked beam from producing a lethal shadow");
                cross1.enabled=cross2.enabled=cross3.enabled=false;
                InvalidateShadowSources();float prev=health;
                Step(child);
                Check(child.Shadow017State==Shadow017Phase.Pursuit&&health==prev,ShadowProof+"real shadow starts 017 pursuit; creative damage guard active");
                child.gameObject.SetActive(false);lamp.enabled=false;
                Place(shade,At(4,0),Quaternion.identity);
                Player(At(4,2.5f),shade.Eyes);
                var strong=Spot(At(4,2.25f,1.2f),shade.Position+Vector3.up*1.24f,8000f,4.0f,32f);
                InvalidateShadowSources();
                var nearLight=SampleShadowLights(shade,shade.Position+Vector3.up*1.24f,false);
                Check(nearLight.Lit&&nearLight.Saturated,ShadowProof+"bright real flashlight-equivalent spot falls on 280");
                var before=shade.Position;float prevHp=shade.HitPoints;
                Step(shade);
                Check(shade.Shadow280State==Shadow280Phase.Retreat&&shade.HitPoints==prevHp&&shade.Position.z<before.z-.025f,
                    ShadowProof+"280 physically retreats from light; no generic flashlight HP damage");
                bool faded=false,returned=false;float originalDistance=Vector3.Distance(before,PlayerPosition);
                for(int i=0;i<20;i++){
                    Step(shade);if(shade.Shadow280State==Shadow280Phase.Fade)faded=true;
                    if(faded&&shade.Shadow280State!=Shadow280Phase.Fade){returned=true;break;}
                }
                Check(faded&&returned&&shade.HitPoints==prevHp&&Vector3.Distance(shade.Position,PlayerPosition)>originalDistance+1&&
                    shade.GetComponent<CharacterController>().enabled&&shade.GetComponent<CharacterController>().detectCollisions,
                    ShadowProof+"full-light fade relocates to a real safe dark refuge farther from player and restores collision");
                strong.enabled=false;
                Place(shade,At(4,0),Quaternion.identity);
                Player(At(4,1.2f),shade.Eyes);
                InvalidateShadowSources();for(int i=0;i<30&&shade.Shadow280State!=Shadow280Phase.Hunt;i++)Step(shade);
                Check(shade.Shadow280State==Shadow280Phase.Hunt,ShadowProof+"dark 280 hunts nearby unobstructed player");
                // Actual world occluder blocks a real light source, regardless of RGB/post FX.
                strong.enabled=true;Box(new Vector3(4,1f,1.0f),new Vector3(2f,2f,.18f),out wall);
                Physics.SyncTransforms();var blockedLight=SampleShadowLights(shade,shade.Position+Vector3.up*1.24f,false);
                Check(!blockedLight.Lit,ShadowProof+"opaque geometry blocks the 280 light reaction");
                wall.SetActive(false);Destroy(wall);
                Check(JsonUtility.ToJson(state.factionWar)==factionBefore,ShadowProof+"existing faction state untouched");
            }
            finally
            {
                creativeMode=previousCreative;if(flash)flash.enabled=prevFlash;
                foreach(var c in new[]{child,shade})if(c){c.gameObject.SetActive(false);Destroy(c.gameObject);}
                fixture.gameObject.SetActive(false);Destroy(fixture.gameObject);Open(null);InvalidateShadowSources();
            }
            yield return null;
        }
    }
}
