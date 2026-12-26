using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    // Standalone diagnostics, with disposable slot and no production entry point.
    internal sealed partial class SectorGame
    {
        const string NpcProof = "NPC086 actual: ";

        IEnumerator VerifyFactionNpcSafely()
        {
            var run = VerifyFactionNpc();
            try {
                while(true) {
                    bool next; object instruction=null;
                    try { next=run.MoveNext(); if(next)instruction=run.Current; }
                    catch(Exception failure) { Check(false,NpcProof+"fixture threw "+failure); next=false; }
                    if(!next)yield break;
                    yield return instruction;
                }
            } finally { (run as IDisposable)?.Dispose(); }
        }

        static bool NpcMap2K(Material mat,string key)
        {
            var texture=mat.HasProperty(key)?mat.GetTexture(key):null;
            return texture && texture.width==2048 && texture.height==2048;
        }

        // Independent actual posed-skin measurement: BakeMesh(true) compensates for scale,
        // so TransformPoint now applies the true FBX/actor transform exactly once.
        static bool NpcMeasurePose(SkinnedMeshRenderer skin,out Bounds box)
        {
            box=default;var baked=new Mesh();
            try{
                skin.BakeMesh(baked,true);
                var vertices=baked.vertices;
                if(vertices.Length!=skin.sharedMesh.vertexCount||vertices.Length==0)return false;
                for(int i=0;i<vertices.Length;i++){
                    var p=skin.transform.TransformPoint(vertices[i]);
                    if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||float.IsInfinity(p.x)||float.IsInfinity(p.y)||float.IsInfinity(p.z))return false;
                    if(i==0)box=new Bounds(p,Vector3.zero);else box.Encapsulate(p);
                }
                return true;
            }finally{Destroy(baked);}
        }

        // Measure the occupied *visual* mesh envelope in the held-prop axes, in world metres.
        // This is QA telemetry only: it changes neither the item/attachment nor any gameplay statistic.
        static void NpcMeasureHeldVisual(FactionNpcRig actor)
        {
            if(!actor||!actor.Held)return;
            var mount=actor.Held.transform;var inverse=Quaternion.Inverse(mount.rotation);
            Bounds held=default;bool first=true;
            foreach(var filter in mount.GetComponentsInChildren<MeshFilter>(false)){
                var renderer=filter.GetComponent<Renderer>();
                if(!renderer||!renderer.enabled||!filter.sharedMesh)continue;
                var b=filter.sharedMesh.bounds;var m=filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++){
                    var corner=b.center+Vector3.Scale(b.extents,new Vector3(
                        (i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var v=inverse*(m.MultiplyPoint3x4(corner)-mount.position);
                    if(first){held=new Bounds(v,Vector3.zero);first=false;}else held.Encapsulate(v);
                }
            }
            if(!first)Debug.Log(NpcProof+actor.VisualRole+" actual held visual occupied width/height/depth metres="+held.size+
                " mountScale="+mount.lossyScale+" rootScale="+actor.Root.lossyScale+" cosmeticFactor="+actor.ImportedDisplayFactor);
            float max=Mathf.Max(held.size.x,Mathf.Max(held.size.y,held.size.z));
            float limit=1.8f*Mathf.Abs(actor.Root.lossyScale.y)*.62f;
            Check(!first&&max<=limit+.035f,NpcProof+actor.VisualRole+" actual visible cosmetic item fits body silhouette");
            Check(actor.ImportedDisplayAnchorsIntact,NpcProof+actor.VisualRole+" original mount scale and authoritative marker unchanged");
        }

        // Debug-only render using the actual game camera with its true HDRP exposure. Do not
        // use SetupWorldOptic: that helper intentionally adds a brighter private CCTV profile.
        // Save and restore every pose/render setting synchronously so gameplay optics stay intact.
        void NpcCaptureRole(int index,string phase)
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-npc-capture")<0)return;
            var role=factionActors[index];if(!role||!role.HasImportedVisual)return;
            const int w=1280,h=720;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var shot=new Texture2D(w,h,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;var oldTarget=eye.targetTexture;
            var oldPosition=eye.transform.localPosition;var oldRotation=eye.transform.localRotation;
            float oldFov=eye.fieldOfView,oldAspect=eye.aspect,oldNear=eye.nearClipPlane,oldFar=eye.farClipPlane;
            int oldMask=eye.cullingMask;bool oldArms=viewArms&&viewArms.gameObject.activeSelf;
            try{
                if(viewArms)viewArms.gameObject.SetActive(false);
                eye.cullingMask&=~((1<<HoldLayer)|(1<<11));
                eye.fieldOfView=36;eye.aspect=(float)w/h;eye.nearClipPlane=.035f;
                eye.farClipPlane=35;eye.targetTexture=rt;
                var forward=Vector3.ProjectOnPlane(role.Root.forward,Vector3.up).normalized;
                // Choose the front-quarter view on the side away from the adjacent patrol actor.
                // Prevent a much closer neighbouring prop from dominating the subject's frame.
                var a=Quaternion.AngleAxis(47,Vector3.up)*forward;
                var b=Quaternion.AngleAxis(-47,Vector3.up)*forward;
                Vector3 towardOther=Vector3.zero;float nearest=4f;
                foreach(var other in factionActors){
                    if(!other||other==role||!other.gameObject.activeInHierarchy)continue;
                    var delta=Vector3.ProjectOnPlane(other.Root.position-role.Root.position,Vector3.up);
                    if(delta.magnitude<nearest&&delta.sqrMagnitude>.04f){nearest=delta.magnitude;towardOther=delta.normalized;}
                }
                var axis=Vector3.Dot(a,towardOther)<=Vector3.Dot(b,towardOther)?a:b;
                var center=role.Root.position+Vector3.up*.90f;
                var from=role.Root.position+axis*4.05f+Vector3.up*1.17f;
                eye.transform.SetPositionAndRotation(from,Quaternion.LookRotation(center-from,Vector3.up));
                world.SubmitFocusForManualCamera();SectorCapture.Render(eye,rt);
                world.SubmitFocusForManualCamera();SectorCapture.Render(eye,rt);
                RenderTexture.active=rt;shot.ReadPixels(new Rect(0,0,w,h),0,0,false);shot.Apply(false);
                var path=Path.Combine(SaveDisk.SlotTestDirectory,"npc-"+role.VisualRole+"-"+phase+".png");
                Directory.CreateDirectory(SaveDisk.SlotTestDirectory);File.WriteAllBytes(path,shot.EncodeToPNG());
                Debug.Log(NpcProof+"actual rendered world screenshot "+path);
            }finally{
                eye.transform.localPosition=oldPosition;eye.transform.localRotation=oldRotation;
                eye.fieldOfView=oldFov;eye.aspect=oldAspect;eye.nearClipPlane=oldNear;eye.farClipPlane=oldFar;
                eye.cullingMask=oldMask;eye.targetTexture=oldTarget;
                if(viewArms)viewArms.gameObject.SetActive(oldArms);
                Destroy(shot);RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
            }
        }

        Animator CheckNpcVisual(int index,FactionNpcRole expected, HashSet<Mesh> unique)
        {
            var rig=factionActors[index];var role=expected.ToString();
            if(!rig || !rig.gameObject.activeInHierarchy) { Check(false,NpcProof+role+" actual streamed actor "+index);return null; }
            var enabled=rig.GetComponentsInChildren<SkinnedMeshRenderer>(false).Where(s=>s.enabled).ToArray();
            var legacy=rig.GetComponent<SkinnedMeshRenderer>();
            var anim=rig.GetComponentInChildren<Animator>(false);
            Check(rig.HasImportedVisual && rig.VisualRole==expected && legacy && !legacy.enabled &&
                enabled.Length==1 && enabled[0]!=legacy,NpcProof+role+" uses imported visible skin, not hidden legacy mesh "+index);
            bool skeleton=anim && anim.avatar && anim.avatar.isHuman && anim.avatar.isValid && anim.runtimeAnimatorController &&
                anim.GetBoneTransform(HumanBodyBones.Head) && anim.GetBoneTransform(HumanBodyBones.LeftHand) &&
                anim.GetBoneTransform(HumanBodyBones.RightHand) && anim.GetBoneTransform(HumanBodyBones.LeftFoot) &&
                anim.GetBoneTransform(HumanBodyBones.RightFoot) && !anim.applyRootMotion;
            Check(skeleton,NpcProof+role+" real valid Humanoid avatar and hands/feet "+index);
            if(enabled.Length==1 && enabled[0].sharedMesh) {
                var skin=enabled[0];var mesh=skin.sharedMesh;
                if(unique!=null&&rig.HasImportedVisual&&skin!=legacy)unique.Add(mesh);
                var estimate=mesh.GetIndexCount(0)/3u;
                for(int i=1;i<mesh.subMeshCount;i++)estimate+=mesh.GetIndexCount(i)/3u;
                var m=skin.sharedMaterial;
                bool material=m && m.shader && m.shader.name=="HDRP/Lit" && NpcMap2K(m,"_BaseColorMap") &&
                    NpcMap2K(m,"_NormalMap") && NpcMap2K(m,"_MaskMap");
                bool measured=NpcMeasurePose(skin,out var actual);
                bool actualPass=measured&&actual.size.y>1.45f&&actual.size.y<2.1f&&
                    Mathf.Abs(actual.min.y-rig.Root.position.y)<.22f;
                bool bindPass=FactionNpcPresentation.TryBindBounds(skin,out var authored)&&
                    authored.size.y>1.45f&&authored.size.y<2.1f&&Mathf.Abs(authored.min.y-rig.Root.position.y)<.22f;
                Check(material && skin.bones.Length>=20 && mesh.vertexCount>=10000 && estimate>=18000 &&
                    actualPass&&bindPass,
                    NpcProof+role+" visible mesh, real 2K HDRP maps, actual posed/bind bounds "+index);
                Debug.Log(NpcProof+role+" actual height="+actual.size.y+" footOffset="+(actual.min.y-rig.Root.position.y)+
                    " bindHeight="+authored.size.y+" bindFloor="+(authored.min.y-rig.Root.position.y)+" cullingHeight="+skin.bounds.size.y);
                Debug.Log(NpcProof+role+" tris="+estimate+" vertices="+mesh.vertexCount+" bones="+skin.bones.Length+
                    " root="+rig.Root.position+" skinBounds="+skin.bounds+" material="+(m?m.name:"none"));
            } else Check(false,NpcProof+role+" actual imported visible mesh exists "+index);
            NpcMeasureHeldVisual(rig);
            var col=rig.GetComponent<CapsuleCollider>();
            Check(col && col.enabled && !col.isTrigger && Mathf.Abs(col.height-1.77f)<.001f &&
                Mathf.Abs(col.radius-.275f)<.001f && rig.GetComponent<FactionSoldier>() &&
                rig.GetComponent<FactionSoldier>().Squad==index/2,NpcProof+role+" original authoritative capsule preserved "+index);
            return skeleton?anim:null;
        }

        // Deterministic isolated, normal generated terrain. Real field projection, not a duplicate prefab fixture.
        bool NpcFixturePosition(FactionWarSave war,out Vector2 center)
        {
            center=default;
            for(int radius=20;radius<=68;radius+=8)
            for(int a=0;a<24;a++) {
                float angle=a*15*Mathf.Deg2Rad;
                var c=war.bases[0].position+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*radius;
                bool dry=true;float y=world.FactionSurface(c);
                foreach(var offset in new[]{Vector2.zero,new Vector2(-4,0),new Vector2(4,0),new Vector2(0,-7),new Vector2(-5,3),new Vector2(5,3)}) {
                    var p=c+offset;
                    if(!world.FactionStepAllowed(p)||Mathf.Abs(world.FactionSurface(p)-y)>1.1f){dry=false;break;}
                }
                if(!dry)continue;
                center=c;return true;
            }
            return false;
        }

        void NpcPositionSquads(FactionWarSave w,Vector2 c)
        {
            for(int id=0;id<2;id++) {
                var unit=w.squads[id];unit.position=c+new Vector2(id==0?-4f:4f,0);
                unit.waypoint=unit.position+Vector2.up*8;
                unit.order=FactionOrder.Patrol;unit.target=-1;unit.playerTarget=-1;
                unit.nextOrder=w.clock+600;unit.hp=100;unit.respawnAt=0;unit.aggressiveUntil=0;
            }
            ResetNpcLootObservation(w);
            var stand=c-Vector2.up*8;
            TransportAt(FactionFloor(stand)+Vector3.up*.03f,0);
            RefreshFactionViews(true,.1f);AnimateFactionField(.1f);Physics.SyncTransforms();
        }

        int NpcCount()=>state.droppedItems?.Count??0;
        bool NpcPhysicalDrop(DroppedItemRecord d,string id,int units)
        {
            return d!=null&&ValidDropped(d)&&d.item==Supplies.Slot(id)&&d.count==units&&d.area==""&&
                world.FactionStepAllowed(FlatPoint(d.position))&&
                Mathf.Abs(d.position.y-world.FactionSurface(FlatPoint(d.position)))<.10f;
        }

        IEnumerator VerifyFactionNpc()
        {
            if(!verifying || !Application.isBatchMode || !SaveDisk.TestMode || started || lan!=null) {
                Check(false,NpcProof+"requires isolated batch standalone, never user save");yield break;
            }
            string oldDir=SaveDisk.SlotTestDirectory;
            bool oldGuest=lanGuestWorld;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Npc086-"+Guid.NewGuid().ToString("N"));
            try {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                OpenWorldSlots();
                bool created=SelectWorldSlot(1)&&CreateWorldInSlot(1,FactionProofSeed)&&started;
                Check(created&&ValidWar(state?.factionWar,FactionProofSeed),NpcProof+"opens real disposable world and faction state");
                if(!created||!ValidWar(state?.factionWar,FactionProofSeed))yield break;
                Open(null);yield return null;
                var war=state.factionWar;
                if(!NpcFixturePosition(war,out var center)) {
                    Check(false,NpcProof+"deterministic clear outdoor site for actors");yield break;
                }
                NpcPositionSquads(war,center);
                yield return null;
                var unique=new HashSet<Mesh>();
                var anim=new[]{CheckNpcVisual(0,FactionNpcRole.Scientist,unique),CheckNpcVisual(1,FactionNpcRole.Heavy,unique),
                    CheckNpcVisual(2,FactionNpcRole.Mtf,unique),CheckNpcVisual(3,FactionNpcRole.Heavy,null)};
                Check(unique.Count==3,NpcProof+"three distinct real role meshes");
                if(anim.Any(a=>!a))yield break;
                foreach(int i in new[]{0,1,2})NpcCaptureRole(i,"idle");
                // Batch mode need not present a window. Exercise the real world camera and
                // normal Animator culling; never force AlwaysAnimate or hand-pose the bones.
                int[] indexes={0,1,2};
                var skins=indexes.Select(i=>anim[i].GetComponentsInChildren<SkinnedMeshRenderer>(false).Single(r=>r.enabled)).ToArray();
                var thighs=indexes.Select(i=>anim[i].GetBoneTransform(HumanBodyBones.LeftUpperLeg)).ToArray();
                var positions=indexes.Select(i=>factionActors[i].Root.position).ToArray();
                var starts=new[]{war.squads[0].position,war.squads[1].position};
                var reference=new Quaternion[3];var motion=new float[3];var peakSpeed=new float[3];var samples=new int[3];
                const float dt=.045f;int speedKey=Animator.StringToHash("Speed");
                float oldStep=Time.captureDeltaTime,oldAspect=eye.aspect;
                bool oldFreeze=captureWeaponPose;
                var rt=RenderTexture.GetTemporary(320,180,24,RenderTextureFormat.ARGB32);
                try {
                    // Hold SectorGame.Update (not the Animator). Advance field projection once per frame;
                    // both the production speed ramp and Unity's Animator then receive the same timestep.
                    captureWeaponPose=true;Time.captureDeltaTime=dt;eye.aspect=320f/180f;
                    world.SubmitFocusForManualCamera();SectorCapture.Render(eye,rt);
                    yield return null;
                    for(int n=0;n<36;n++) {
                        for(int j=0;j<2;j++)war.squads[j].position=starts[j]+Vector2.up*(4f*Mathf.Min(n+1,24)/24f);
                        RefreshFactionViews(true,dt);AnimateFactionField(dt);
                        world.SubmitFocusForManualCamera();SectorCapture.Render(eye,rt);
                        yield return null; // sample the preceding engine-evaluated animation frame
                        foreach(int i in indexes) {
                            float speed=anim[i].GetFloat(speedKey);peakSpeed[i]=Mathf.Max(peakSpeed[i],speed);
                            if(!skins[i].isVisible || speed<1f)continue;
                            if(samples[i]++==0)reference[i]=thighs[i].localRotation;
                            else motion[i]=Mathf.Max(motion[i],Quaternion.Angle(reference[i],thighs[i].localRotation));
                        }
                    }
                } finally {
                    Time.captureDeltaTime=oldStep;captureWeaponPose=oldFreeze;eye.aspect=oldAspect;
                    RenderTexture.ReleaseTemporary(rt);
                }
                for(int i=0;i<3;i++) {
                    float travel=Vector3.Distance(positions[i],factionActors[i].Root.position);
                    Debug.Log(NpcProof+anim[i].name+" leg pose delta="+motion[i]+" actor travel="+travel+
                        " visible walking samples="+samples[i]+" peak Speed="+peakSpeed[i]+" culling="+anim[i].cullingMode);
                    Check(samples[i]>=2 && motion[i]>8 && travel>1,
                        NpcProof+"imported Humanoid locomotion deforms leg while actual field root travels "+i);
                }

                foreach(int i in indexes)NpcCaptureRole(i,"moving");

                // Recreate baseline (new fixture life) before threshold tests, then freeze each comparison within
                // a single frame so unrelated faction simulation ticks cannot masquerade as threshold outcomes.
                NpcPositionSquads(war,center);
                var added=new List<DroppedItemRecord>();
                int count=NpcCount();
                FactionWar.HitSquad(war,0,77);ObserveNpcLoot(war,true);
                Check(NpcCount()==count,NpcProof+"23 HP is above heavy threshold, no drop");
                FactionWar.HitSquad(war,0,1);ObserveNpcLoot(war,true);
                bool heavy=NpcCount()==count+1&&NpcPhysicalDrop(state.droppedItems.Last(),"scrap",3);
                Check(heavy,NpcProof+"at 22 HP visible heavy produces one valid physical scrap pile");
                if(heavy)added.Add(state.droppedItems.Last());
                ObserveNpcLoot(war,true);
                Check(NpcCount()==count+1,NpcProof+"same HP observation is idempotent");
                RefreshFactionViews(true,.1f);bool hidden=!factionActors[1].gameObject.activeInHierarchy&&factionActors[0].gameObject.activeInHierarchy;
                Check(hidden,NpcProof+"heavy disappears at threshold but Scientist remains");
                FactionWar.HitSquad(war,0,22);ObserveNpcLoot(war,true);
                bool scientist=NpcCount()==count+2&&NpcPhysicalDrop(state.droppedItems.Last(),"bandage",1);
                Check(scientist,NpcProof+"Scientist death creates one valid physical bandage");
                if(scientist)added.Add(state.droppedItems.Last());

                FactionWar.HitSquad(war,1,100);ObserveNpcLoot(war,true);
                bool mtf=NpcCount()==count+4&&NpcPhysicalDrop(state.droppedItems[count+2],"cell",1)&&
                    NpcPhysicalDrop(state.droppedItems[count+3],"scrap",3);
                Check(mtf,NpcProof+"MTF and heavy both crossing at once produce unique physical role piles");
                if(mtf) { added.Add(state.droppedItems[count+2]);added.Add(state.droppedItems[count+3]); }
                if(added.Count!=4)yield break;
                Check(added.Select(d=>d.id).Distinct().Count()==4,NpcProof+"four individual persisted drop IDs");

                NpcPositionSquads(war,center);
                int unchanged=NpcCount();
                FactionWar.HitSquad(war,0,78);ObserveNpcLoot(war,false);
                ObserveNpcLoot(war,true);
                Check(NpcCount()==unchanged,NpcProof+"outside-field loss not rewarded retroactively");
                NpcPositionSquads(war,center);
                RefreshFactionViews(false,.1f);
                FactionWar.HitSquad(war,0,78);ObserveNpcLoot(war,true);
                RefreshFactionViews(true,.1f);ObserveNpcLoot(war,true);
                Check(NpcCount()==unchanged,NpcProof+"culled actor gives no delayed pile");
                NpcPositionSquads(war,center);
                // Simulate only the guest guard in this standalone fixture. Real LAN remains a separate gate.
                lanGuestWorld=true;
                try { FactionWar.HitSquad(war,0,78);ObserveNpcLoot(war,true); }
                finally { lanGuestWorld=oldGuest; }
                ObserveNpcLoot(war,true);
                Check(NpcCount()==unchanged,NpcProof+"local guest-world authority guard, no retroactive pile (not a LAN handshake)");

                NpcPositionSquads(war,center);
                FactionWar.HitSquad(war,0,78);ObserveNpcLoot(war,true);
                Check(NpcCount()==unchanged+1&&NpcPhysicalDrop(state.droppedItems.Last(),"scrap",3),
                    NpcProof+"later fixture life can produce a new drop");

                // Make a fresh checkpoint with genuine serialized drops, reopen the exact slot, and use the same
                // production ray + F handler exercised by the existing DroppedItemsCheck, not an inventory grant.
                Array.Clear(state.pack,0,state.pack.Length);
                Array.Clear(state.packLayout,0,state.packLayout.Length);
                Array.Clear(state.packBelt,0,state.packBelt.Length);SyncPackSlots();
                bool saved=WriteCurrentCheckpoint();
                var disk=SaveDisk.ReadSlot(1);
                var ids=added.Select(d=>d.id).ToArray();
                Check(saved&&ids.All(id=>disk.State!=null&&disk.State.droppedItems!=null&&disk.State.droppedItems.Any(d=>d.id==id)),
                    NpcProof+"all four original role IDs written by actual checkpoint");
                if(!SelectFixtureWorld(1)||!started){Check(false,NpcProof+"same slot reopens");yield break;}
                Open(null);
                int loadedCount=NpcCount();ObserveNpcLoot(state.factionWar,true);
                Check(NpcCount()==loadedCount&&ids.All(id=>state.droppedItems.Any(d=>d.id==id)),
                    NpcProof+"reload retains original piles without retroactive duplicate");
                for(int i=0;i<ids.Length;i++) {
                    var drop=state.droppedItems.Find(d=>d.id==ids[i]);
                    if(drop==null) { Check(false,NpcProof+"loaded item missing "+i);continue; }
                    int id=drop.item,quantity=drop.count,before=state.pack[id];
                    TransportAt(drop.position+Vector3.back*2+Vector3.up*.25f,0);
                    // Allow real terrain streaming before targeting; production F resolution is reused.
                    yield return null;
                    bool picked=DropFixtureF(drop.id,out var targeted);
                    Check(picked&&state.pack[id]==before+quantity&&!state.droppedItems.Any(d=>d.id==ids[i]),
                        NpcProof+"physical ray/F picks up actual persisted pile once "+i);
                    int finalCount=state.pack[id];
                    Check(TryPickDropped(targeted)==0&&state.pack[id]==finalCount&&!state.droppedItems.Any(d=>d.id==ids[i]),
                        NpcProof+"stale physical interaction cannot claim picked pile again "+i);
                }
                bool wroteAgain=WriteCurrentCheckpoint();var diskAgain=SaveDisk.ReadSlot(1);
                Check(wroteAgain&&diskAgain.State!=null&&ids.All(id=>diskAgain.State.droppedItems==null||!diskAgain.State.droppedItems.Any(d=>d.id==id)),
                    NpcProof+"picked IDs absent in next real checkpoint");
            } finally {
                lanGuestWorld=oldGuest;
                try { if(started)BackToTitle(); }
                finally { SaveDisk.SlotTestDirectory=oldDir; }
            }
        }
    }
}
