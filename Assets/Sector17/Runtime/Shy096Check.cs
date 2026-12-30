using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ShyCheckTag="SCP-096: ";
        void ShyAssert(bool ok,string what)=>Check(ok,ShyCheckTag+what);
        void ShyAim(Vector3 at)=>eye.transform.rotation=Quaternion.LookRotation(at-eye.transform.position,Vector3.up);

        IEnumerator VerifyShy096(){
            if(!verifying||!SaveDisk.TestMode){ShyAssert(false,"disposable verification mode required");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-Shy096-"+Guid.NewGuid().ToString("N"));
            var host=new LanSession();var guest=new LanSession();
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                if(!OpenWildFixture(1,781433)){ShyAssert(false,"could not open disposable expedition");yield break;}
                // Borrow an actual accepted loopback seat inside the synchronous AI test, not a made-up target ID.
                // Never assign the borrowed session to the running world while yielding frames.
                Vector3 stage=world.Base+Vector3.up*74;
                int port=TestFreeLanPort();bool connected=host.Host(new LanWorldData{Seed=781433,Start=stage+Vector3.forward*3.1f},5,port,true)
                    &&guest.Join("127.0.0.1",port);
                if(connected){float limit=Time.realtimeSinceStartup+8;
                    while(Time.realtimeSinceStartup<limit){host.Tick();guest.Tick();if(host.Roster.Count==2&&guest.Active&&guest.Roster.Count==2)break;yield return null;}}
                bool joined=host.Roster.Count==2&&guest.Active&&guest.Roster.Count==2;
                ShyAssert(joined,"real loopback guest is available for viewer-identity checks");

                try{VerifyShy096Portraits();}catch(Exception e){ShyAssert(false,"portrait exception: "+e);}
                yield return VerifyShy096LiveSkin();
                yield return VerifyShyRecordedVoice();
                yield return VerifyShyScaleInPhysics(stage);
                try{VerifyShyActor(stage,joined?host:null,guest.Self);}catch(Exception e){ShyAssert(false,"controller exception: "+e);}
                try{VerifyShyCctv();}catch(Exception e){ShyAssert(false,"CCTV exception: "+e);}
            }finally{
                lan=null;host.Dispose();guest.Dispose();
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;
            }
        }

        void CheckShyGestures(Shy096Rig rig){
            var skin=rig.GetComponent<SkinnedMeshRenderer>();
            var foot=rig.MotionBone("Ankle L");
            var finger=rig.MotionBone("Phalanx 1 L");
            var lid=rig.MotionBone("Lids L");
            ShyAssert(foot&&finger&&lid&&skin.sharedMesh.bindposes.Length==skin.bones.Length,
                "feet, lids and phalanges are bound to the same animated skin");
            if(!foot||!finger||!lid)return;
            rig.Pose(Shy096Rig.Motion.Pace,0,1,.04f);
            Vector3 footStart=foot.position;
            rig.Pose(Shy096Rig.Motion.Pace,.41f,1,.29f);
            var slide=(foot.position-footStart)+rig.transform.forward*(.25f*Shy096Rig.WorldStride);
            rig.Pose(Shy096Rig.Motion.Pace,1.3f,1,.80f);
            ShyAssert(slide.magnitude<.05f&&foot.position.y>footStart.y+.04f*Shy096Rig.WorldScale,"a planted foot counteracts travel before clearing the floor on the recovery step");
            rig.Pose(Shy096Rig.Motion.Idle,2.15f);
            var blink=lid.localScale.y;var jaw=rig.Jaw.localPosition;
            rig.Pose(Shy096Rig.Motion.Startle,.59f,1);
            float contact=Mathf.Max(Vector3.Distance(rig.LeftHand.position,rig.Face.position),Vector3.Distance(rig.RightHand.position,rig.Face.position));
            rig.Pose(Shy096Rig.Motion.Wail,2,1);
            ShyAssert(blink<.22f&&contact<.20f*Shy096Rig.WorldScale&&jaw.y-rig.Jaw.localPosition.y>.11f,
                "lids close, both hands shield the face and the jaw drops on a cry");
            rig.Pose(Shy096Rig.Motion.Launch,3,.94f);
            var closed=finger.localRotation;
            rig.Pose(Shy096Rig.Motion.Lunge,.1f,1);
            var reach=rig.transform.InverseTransformPoint(rig.LeftHand.position);
            ShyAssert(Quaternion.Angle(closed,finger.localRotation)>5&&reach.z>1,"fingers release and the arms reach ahead on the final lunge");
            rig.Pose(Shy096Rig.Motion.Sink,1.46f,1);var down=rig.Eyes.position;
            rig.Pose(Shy096Rig.Motion.Stand,2.1f,1);
            ShyAssert(rig.Eyes.position.y>down.y+.78f*Shy096Rig.WorldScale,"the full recovery spans seated and standing heights");
        }

        IEnumerator VerifyShyScaleInPhysics(Vector3 stage){
            // A new native CharacterController is not guaranteed to publish its query shape in
            // the creation frame. Use the same physical entry as the existing live ranged test:
            // place, move onto a real deck, wait for a fixed player-loop step, then query.
            GameObject deck=null;Creature who=null;
            try{
                var at=stage+Vector3.right*12f;
                deck=art.Box(generated,"096 physical range floor",at+Vector3.down*.15f,new Vector3(7,.30f,8),art.Concrete,true);
                who=Creature.Create(art,generated,at+Vector3.up*.21f,"096",Array.Find(Profiles,p=>p.code=="096"));
                Physics.SyncTransforms();var cc=who.GetComponent<CharacterController>();cc.Move(Vector3.down*.32f);Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();yield return null;Physics.SyncTransforms();
                CheckShyScale(who,who.GetComponentInChildren<Shy096Rig>(),Encounter);
            }finally{
                if(who){who.gameObject.SetActive(false);Destroy(who.gameObject);}
                if(deck){deck.SetActive(false);Destroy(deck);}
            }
        }

        void CheckShyScale(Creature who,Shy096Rig rig,Interior room){
            var capsule=who.GetComponent<CharacterController>();var mesh=new Mesh();GameObject roof=null;
            var savedEye=eye.transform.rotation;
            eye.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(EyePosition-who.Position,Vector3.up).normalized);
            Physics.SyncTransforms();
            try{
                rig.Pose(Shy096Rig.Motion.Idle,0,0);
                var sk=rig.GetComponent<SkinnedMeshRenderer>();sk.BakeMesh(mesh,true);mesh.RecalculateBounds();
                var points=mesh.vertices;
                Vector3 Aligned(Vector3 v)=>Quaternion.Inverse(sk.transform.rotation)*(sk.transform.TransformPoint(v)-who.Position);
                var bounds=new Bounds(Aligned(points[0]),Vector3.zero);
                foreach(var p in points)bounds.Encapsulate(Aligned(p));
                var src=mesh.bounds.size;var dst=bounds.size;
                Debug.Log($"096 size / baked (compensated) = {src:F3}, world = {dst:F3}, sole = {bounds.min.y:F3}, scale = {sk.transform.lossyScale:F3}");
                const float requiredHeight=4f,requiredRadius=.405f;float scale=requiredHeight/2.38f;
                ShyAssert(Mathf.Abs(Shy096Rig.StandingHeight-requiredHeight)<.001f&&Mathf.Abs(Shy096Rig.WorldScale-scale)<.0001f&&
                    Mathf.Abs(dst.x-scale*src.x)<.035f&&Mathf.Abs(dst.z-scale*src.z)<.035f&&Mathf.Abs(dst.y-scale*src.y)<.045f&&
                    dst.y>3.84f&&dst.y<4.055f&&Mathf.Abs(bounds.min.y)<.16f,
                    "four-metre nominal standing model: actual upright skin is floor-aligned, near 4 m, and scaled only once");

                // The old procedural torso had different absolute widths. Validate the new
                // actor against its shipped 3D master instead of resizing it to an obsolete
                // target. Measure skin only (exclude the right-arm vine, corneas and teeth).
                var data=Resources.Load<Briar096Data>(Shy096Rig.BriarKey);
                int rib=Array.FindIndex(sk.bones,b=>b&&b.name=="Rib cage");
                var weights=sk.sharedMesh.boneWeights;var original=sk.sharedMesh.vertices;
                var skinOnly=new bool[points.Length];foreach(int tri in sk.sharedMesh.GetIndices(0))skinOnly[tri]=true;
                float Width(float lo,float hi,bool bind){
                    if(rib<0||weights.Length!=points.Length)return -1;
                    float left=float.PositiveInfinity,right=float.NegativeInfinity;int count=0;var bone=sk.bones[rib];
                    for(int i=0;i<points.Length;i++)if(skinOnly[i]&&weights[i].boneIndex0==rib&&weights[i].weight0>.75f){
                        var q=bind?original[i]-data.restJointPositions[rib]:bone.InverseTransformPoint(sk.transform.TransformPoint(points[i]));
                        if(q.y<lo||q.y>hi)continue;left=Mathf.Min(left,q.x);right=Mathf.Max(right,q.x);count++;
                    }
                    return count<8?-1:(right-left)*Shy096Rig.WorldScale;
                }
                float waist=Width(.094f,.165f,false),ribWidth=Width(.385f,.50f,false);
                float bindWaist=Width(.094f,.165f,true),bindChest=Width(.385f,.50f,true);
                Debug.Log($"096 source/form rib={ribWidth:F3}/{bindChest:F3} waist={waist:F3}/{bindWaist:F3} standing={dst:F3}");
                ShyAssert(waist>0&&ribWidth>0&&bindWaist<bindChest&&waist<ribWidth&&
                    Mathf.Abs(waist-bindWaist)<.065f&&Mathf.Abs(ribWidth-bindChest)<.065f,
                    "standing skin preserves the original CH_Briar narrow waist and rib span (without measuring attached vines)");
                var from=who.Position+Vector3.up*(requiredHeight*.865f)+Vector3.back*2.35f;
                bool bodyHit=RangedRay(from,Vector3.forward,3.35f,out var hit) && hit.collider==capsule;
                // PhysX broadphase AABB can include its skin/contact margin: assert the *geometry* and also
                // measure the published bounds and an actual in-game high shot at 86.5% of standing height. A central
                // axial ray is informational: the native CCT query proxy can be smaller than its moving capsule.
                bool topHit=RangedRay(who.Position+Vector3.up*(requiredHeight+.56f)+Vector3.right*.08f,Vector3.down,3.8f,out var crownHit) && crownHit.collider==capsule;
                float top=topHit?crownHit.point.y-who.Position.y:-1;
                bool shapeHit=capsule.Raycast(new Ray(capsule.bounds.center+Vector3.back*2.35f,Vector3.forward),out _,3.35f);
                Debug.Log($"096 native / center from feet = {capsule.bounds.center-who.Position:F3}, enabled = {capsule.enabled}, active = {who.gameObject.activeInHierarchy}, detectCollisions = {capsule.detectCollisions}, layer = {who.gameObject.layer}, collider ray = {shapeHit}, start = {from:F3}, world = {who.Position:F3}");
                Debug.Log($"096 size / capsule = {capsule.height:F3}x{capsule.radius:F3}, bounds = {capsule.bounds.size:F3}, center = {capsule.center:F3}, contact = {capsule.skinWidth:F3}, headroom = {rig.Headroom:F3}, high hit = {bodyHit}, nearest = {hit.collider?.name}, physical top = {top:F3}");
                bool outsideHit=RangedRay(from+Vector3.right*(requiredRadius+.17f),Vector3.forward,3.35f,out var outside) && outside.collider==capsule;
                ShyAssert(Mathf.Abs(capsule.height-requiredHeight)<.012f&&Mathf.Abs(capsule.radius-requiredRadius)<.012f&&
                    Mathf.Abs(capsule.center.y-requiredHeight*.5f)<.012f&&Mathf.Abs(capsule.bounds.size.y-requiredHeight)<.025f&&
                    Mathf.Abs(capsule.bounds.size.x-requiredRadius*2)<.025f&&bodyHit&&!outsideHit,
                    "native 4.00 m x 0.81 m standing capsule accepts a real high shot but the same shot outside its slimmer side misses");
                roof=art.Box(generated,"096 low gallery",who.Position+Vector3.up*3.14f,new Vector3(3.2f,.18f,3.2f),art.Concrete,true);
                Physics.SyncTransforms();who.Tick(this,room,false,0);Physics.SyncTransforms();
                sk.BakeMesh(mesh,true);float maxY=float.NegativeInfinity;
                foreach(var p in mesh.vertices)maxY=Mathf.Max(maxY,sk.transform.TransformPoint(p).y-who.Position.y);
                Debug.Log($"096 size / gallery = {rig.Headroom:F3}, capsule = {capsule.height:F3}x{capsule.radius:F3}, eyes = {rig.Eyes.position.y-who.Position.y:F3}, mesh top = {maxY:F3}, phase = {who.ShyPhase}, rig scale = {rig.transform.lossyScale:F3}");
                ShyAssert(rig.Eyes.position.y-who.Position.y<3f && maxY<3.08f && capsule.height<3.05f &&
                    Mathf.Abs(capsule.radius-requiredRadius)<.012f && Mathf.Abs(rig.transform.lossyScale.x-scale)<.01f,
                    "in a real 3.05 m gallery the same full-size body bends below the roof with its collision capsule and face");
            }finally{if(roof){roof.SetActive(false);Destroy(roof);}Destroy(mesh);Physics.SyncTransforms();who.Tick(this,room,false,0);Physics.SyncTransforms();eye.transform.rotation=savedEye;}
        }

        void VerifyShyActor(Vector3 stage,LanSession host,int guestId){
            var original=PlayerPosition;float oldYaw=yaw;float initialHealth=health;GameObject floor=null,screen=null;Creature shy=null,control=null;
            void DisposeObj(GameObject obj){if(obj){obj.SetActive(false);Destroy(obj);}}
            try{
                // Above streamed objects: real CharacterController and world collision, no other unpredictable walls.
                floor=art.Box(generated,"096 test deck",stage+new Vector3(0,-.15f,-18),new Vector3(24,.30f,116),art.Concrete,true);
                Teleport(stage+Vector3.up*.03f,0);damageGrace=0;blinkClock=0;Physics.SyncTransforms();
                var room=Encounter;
                shy=room.SpawnAt(stage+Vector3.forward*4.4f,"096",Array.Find(Profiles,s=>s.code=="096"));shy.TestSpawn=true;
                var rig=shy.GetComponentInChildren<Shy096Rig>(true);
                ShyAssert(rig&&rig.Face&&rig.Eyes&&rig.Jaw&&rig.LeftHand&&rig.RightHand,"spawn entry instantiates its articulated face, jaw and both hands");
                if(!rig)return;
                CheckShyGestures(rig);
                rig.Pose(Shy096Rig.Motion.Seated,.3f);
                Vector3 seatedEyes=rig.Eyes.position,hand=rig.LeftHand.position;
                float seated=seatedEyes.y-shy.Position.y,leftNear=Vector3.Distance(hand,rig.Face.position),rightNear=Vector3.Distance(rig.RightHand.position,rig.Face.position);
                rig.Pose(Shy096Rig.Motion.Pursuit,.33f);
                ShyAssert(Mathf.Abs(Shy096Rig.StandingHeight-4f)<.001f&&seated<1.46f*Shy096Rig.WorldScale&&
                    rig.Eyes.position.y>seatedEyes.y+.3f*Shy096Rig.WorldScale&&leftNear<.55f*Shy096Rig.WorldScale&&rightNear<.55f*Shy096Rig.WorldScale&&(rig.LeftHand.position-hand).sqrMagnitude>.045f,
                    "4.00 m figure changes from seated hands-at-face to an upright, independently articulated pursuit silhouette");
                rig.Pose(Shy096Rig.Motion.Seated,0);
                void Step(float dt,bool sync=true){shy.Tick(this,room,false,dt);if(sync)Physics.SyncTransforms();}
                void FaceAway()=>eye.transform.rotation=Quaternion.LookRotation(Vector3.back,Vector3.up);

                shy.transform.rotation=Quaternion.identity;ShyAim(shy.Face);Physics.SyncTransforms();Step(.03f);
                ShyAssert(shy.ShyPhase==Shy096Phase.Calm&&!shy.FaceVisible(this),"looking directly at the back of the head leaves it calm");
                shy.transform.rotation=Quaternion.Euler(0,180,0);Physics.SyncTransforms();
                Vector3 maskAt=Vector3.Lerp(EyePosition,shy.Face,.67f);
                screen=art.Box(generated,"096 opaque facial screen",maskAt,new Vector3(.84f,.44f,.14f),art.Concrete,true);Physics.SyncTransforms();
                Vector3 body=shy.Position+Vector3.up*.09f;
                bool bodyClear=!Physics.Linecast(EyePosition,body,1<<8,QueryTriggerInteraction.Ignore);
                ShyAim(body);Step(.05f);ShyAim(shy.Face);Step(.05f);
                ShyAssert(bodyClear&&!shy.FaceVisible(this)&&shy.ShyPhase==Shy096Phase.Calm,"body in view is insufficient and aiming through a real opaque barrier cannot trigger its face");
                DisposeObj(screen);screen=null;Physics.SyncTransforms();
                ShyAim(shy.Face);Blink();Step(.04f);
                ShyAssert(shy.ShyPhase==Shy096Phase.Calm&&!shy.FaceVisible(this),"blinking suppresses a direct view");
                blinkClock=0;

                if(host!=null){
                    lan=host;UpdateLanBodies();FaceAway();Step(.06f);
                    ShyAssert(lanBodies.TryGetValue(guestId,out var nearPeer)&&nearPeer&&
                        Vector3.Distance(nearPeer.transform.position,shy.Position)<3f&&shy.ShyTarget==null&&shy.ShyPhase==Shy096Phase.Calm,
                        "a real nearby network avatar is not treated as a camera or a viewer on this locally simulated client");
                }

                ShyAim(shy.Face);Physics.SyncTransforms();bool direct=shy.FaceVisible(this);Step(.02f);
                float delay=shy.ShyRemaining;
                ShyAssert(direct&&shy.ShyPhase==Shy096Phase.Distress&&shy.ShyTarget==this&&delay>=59.95f&&delay<=120.01f,
                    "actual local first-person face sight pins only the real viewer; distress lasts 60–120 simulated seconds");
                if(shy.ShyPhase!=Shy096Phase.Distress)return;
                shy.ObserveShyViewer(this);
                ShyAssert(shy.ShyPhase==Shy096Phase.Distress&&shy.ShyTarget==this&&Mathf.Abs(shy.ShyRemaining-delay)<.001f,
                    "seeing the same face twice does not restart the distress timer or replace its viewer");
                var at=shy.Position;float hp=shy.HitPoints;
                RangedHurt(shy,hp+600,PlayerPosition);shy.Knockback(PlayerPosition);Step(.05f);
                ShyAssert(shy.HitPoints==hp&&shy.Stun<=0&&shy.ShyPhase==Shy096Phase.Distress&&
                    Vector3.ProjectOnPlane(shy.Position-at,Vector3.up).sqrMagnitude<.015f,
                    "ordinary game damage and knockback cannot kill, stun or displace 096 during distress");
                control=room.SpawnAt(stage+new Vector3(4,0,4),"049-2");control.TestSpawn=true;float controlHp=control.HitPoints;
                RangedHurt(control,3,PlayerPosition);
                ShyAssert(control.HitPoints<controlHp,"the same hit still applies to an ordinary creature");
                FaceAway();Teleport(stage+new Vector3(0,.04f,-42),180);damageGrace=0;FaceAway();
                int ticks=0;
                while(shy.ShyPhase==Shy096Phase.Distress&&shy.ShyRemaining>.20f&&ticks++<2600)Step(.05f,false);
                ShyAssert(shy.ShyPhase==Shy096Phase.Distress&&shy.ShyTarget==this&&
                    Vector3.ProjectOnPlane(shy.Position-at,Vector3.up).sqrMagnitude<.025f&&health>0,
                    "losing sight or going beyond the generic 35 m AI cutoff does not cancel distress or attack early");
                for(int i=0;i<8&&shy.ShyPhase==Shy096Phase.Distress;i++)Step(.05f);
                RangedHurt(shy,hp+600,PlayerPosition);
                ShyAssert(shy.ShyPhase==Shy096Phase.Chase&&shy.HitPoints==hp&&shy.Stun<=0,
                    "the same damage immunity holds during active pursuit");
                float before=Vector3.Distance(shy.Position,PlayerPosition);var routeStart=shy.Position;
                for(int i=0;i<8;i++)Step(.035f);
                float after=Vector3.Distance(shy.Position,PlayerPosition);
                ShyAssert(shy.ShyPhase==Shy096Phase.Chase&&shy.ShyTarget==this&&before-after>1f&&
                    Vector3.Distance(routeStart,shy.Position)<before*.8f&&health>0,
                    "out of sight the actual controller closes the gap without teleportation, harming no nearby bystander");
                ShyAssert(Creature.ShyChaseSpeed(8)>=35f/3.6f-.01f&&Creature.ShyChaseSpeed(65)>=Creature.ShyChaseSpeed(8),
                    "pursuit speed has a running floor and never slows because the target is farther away");

                // A solid wall hides the face before activation; it cannot protect an already designated viewer.
                var toward=(PlayerPosition-shy.Position).normalized;
                screen=art.Box(generated,"096 solid pursuit barrier",shy.Position+toward*2.7f+Vector3.up*1.6f,
                    new Vector3(24,3.8f,.55f),art.Concrete,true);
                Physics.SyncTransforms();for(int i=0;i<14;i++)Step(.04f);
                ShyAssert(shy.ShyPhase==Shy096Phase.Chase&&shy.ShyTarget==this&&health>0&&
                    shy.Position.z<screen.transform.position.z-.28f&&screen.activeInHierarchy&&screen.GetComponent<Collider>().enabled,
                    "only active pursuit passes the intact barrier without dropping its target, damaging geometry, or causing a distant contact");
                DisposeObj(screen);screen=null;Physics.SyncTransforms();
                if(shy.ShyPhase!=Shy096Phase.Chase)return;
                var reachDir=Vector3.ProjectOnPlane(PlayerPosition-shy.Position,Vector3.up).normalized;
                Teleport(shy.Position+reachDir*(Shy096Rig.CatchReach+.16f)+Vector3.up*.025f,180);Step(0);
                ShyAssert(shy.ShyPhase==Shy096Phase.Chase&&health>0&&Mathf.Abs(Shy096Rig.CatchReach-1.7647f)<.002f,"just outside the 1.765 m reach no contact is registered");
                Teleport(shy.Position+reachDir*(Shy096Rig.CatchReach-.18f)+Vector3.up*.025f,180);
                damageGrace=0;Physics.SyncTransforms();Step(0);
                ShyAssert(health<=0&&panel==Panel.Lost&&shy.ShyPhase==Shy096Phase.Recover&&shy.ShyTarget==null&&shy.ShyRemaining>=120,
                    "reaching the designated viewer invokes normal player loss, clears only that target and starts a multi-minute cooldown");
                if(shy.ShyPhase!=Shy096Phase.Recover)return;
                health=initialHealth;Open(null);Teleport(stage+Vector3.right*6,0);shy.transform.rotation=Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(PlayerPosition-shy.Position,Vector3.up).normalized);
                ShyAim(shy.Face);float left=shy.ShyRemaining;
                bool accepted=shy.ObserveShyViewer(this);Step(.05f);
                ShyAssert(!accepted&&shy.ShyTarget==null&&shy.ShyPhase==Shy096Phase.Recover&&shy.ShyRemaining<left,
                    "even a confirmed fresh sighting cannot restart pursuit while recovering");
                FaceAway();ticks=0;
                while(shy.ShyPhase==Shy096Phase.Recover&&ticks++<8000)Step(.05f,false);
                ShyAssert(shy.ShyPhase==Shy096Phase.Calm&&shy.ShyTarget==null&&shy.HitPoints==hp,
                    "full cooldown returns to calm without resurrecting a target or losing immunity");
            }finally{
                lan=null;foreach(var b in lanBodies.Values)DisposeObj(b);lanBodies.Clear();lanBodyLooks.Clear();
                if(shy){Encounter?.Creatures.Remove(shy);DisposeObj(shy.gameObject);}if(control){Encounter?.Creatures.Remove(control);DisposeObj(control.gameObject);}
                DisposeObj(screen);DisposeObj(floor);health=initialHealth;blinkClock=0;Open(null);Teleport(original,oldYaw);
            }
        }
    }
}
