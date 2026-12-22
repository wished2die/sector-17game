using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RangeTest="ranged gameplay: ";
        const float RangeTick=.025f;

        void RangedTestInput(bool down=false,bool held=false,bool up=false,bool aim=false,bool reload=false) =>
            StepRanged(RangeTick,down,held,up,aim,reload);

        void RangedTestWait(float seconds,bool held=false,bool aim=false)
        {
            for(int i=0;i<Mathf.CeilToInt(seconds/RangeTick);i++)RangedTestInput(held:held,aim:aim);
        }

        void RangedTestEquip(RangedItem equipment,int slot=0)
        {
            int id=equipment.Item;
            state.pack[id]=1;
            for(int n=0;n<state.packBelt.Length;n++)if(state.packBelt[n]==id+1)state.packBelt[n]=0;
            state.packBelt[slot]=id+1;
            SyncPackSlots();
            SelectBelt(slot);
            RefreshHeldItem();
            PoseHeldHand(0);
        }

        void RangedTestLook(Vector3 at)
        {
            Vector3 ray=at-eye.transform.position;
            yaw=Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg;
            pitch=-Mathf.Atan2(ray.y,Mathf.Sqrt(ray.x*ray.x+ray.z*ray.z))*Mathf.Rad2Deg;
            pawn.rotation=Quaternion.Euler(0,yaw,0);
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
        }

        static string RangedMeshProof(GameObject model)
        {
            var rows=new List<string>();
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var m=r.GetComponent<MeshFilter>();
                if(!m || !m.sharedMesh)continue;
                var mesh=m.sharedMesh;
                var row=new StringBuilder(mesh.vertexCount.ToString()).Append('/').Append(mesh.subMeshCount)
                    .Append(':').Append(mesh.bounds.size.ToString("F4")).Append(':')
                    .Append(model.transform.InverseTransformPoint(r.transform.position).ToString("F4"))
                    .Append(':').Append(r.transform.localScale.ToString("F4"));
                foreach(var mat in r.sharedMaterials)if(mat)
                {
                    row.Append('/').Append(mat.name);
                    if(mat.HasProperty("_Color"))row.Append(ColorUtility.ToHtmlStringRGBA(mat.GetColor("_Color")));
                }
                rows.Add(row.ToString());
            }
            rows.Sort(StringComparer.Ordinal);
            return string.Join(";",rows);
        }

        static string RangedIconProof(Texture2D icon,RenderTexture sample,Texture2D pixels)
        {
            if(!icon)return "";
            Graphics.Blit(icon,sample);
            RenderTexture.active=sample;
            pixels.ReadPixels(new Rect(0,0,sample.width,sample.height),0,0,false);
            pixels.Apply(false,false);
            var captured=pixels.GetPixels32();
            if(captured.Length==0)return "";
            var first=captured[0];
            bool populated=Array.Exists(captured,c=>!c.Equals(first));
            return populated?Convert.ToBase64String(pixels.GetRawTextureData()):"";
        }

        bool RangedIconGeometry(IEnumerable<RangedItem> equipment)
        {
            EnsurePackArt();
            var geometry=new HashSet<string>();
            var icons=new HashSet<string>();
            var lastActive=-1;
            var target=RenderTexture.GetTemporary(36,36,0,RenderTextureFormat.ARGB32);
            var pixels=new Texture2D(36,36,TextureFormat.RGBA32,false);
            var prior=RenderTexture.active;
            bool valid=true;
            int tested=0, supported=0;
            try
            {
                foreach(var item in equipment)
                {
                    RangedTestEquip(item,tested%BeltCount);
                    int id=item.Item;
                    var model=heldObjects[id];
                    bool uniquePrevious=lastActive<0 || (lastActive!=id && !heldObjects[lastActive].activeSelf);
                    bool held=model && HeldSupply==id && shownHeld==id && model.activeInHierarchy && uniquePrevious;
                    if(!held){valid=false;continue;}
                    var parts=model.GetComponentsInChildren<MeshRenderer>();
                    bool camera=Array.Exists(parts,r=>{
                        var p=eye.WorldToViewportPoint(r.bounds.center);
                        return r.enabled && p.z>.025f && p.z<2.9f && p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1;
                    });
                    string shape=RangedMeshProof(model);
                    string icon=RangedIconProof(packIcons[id],target,pixels);
                    valid &= camera && shape.Length>8 && geometry.Add(shape) && icon.Length>8 && icons.Add(icon) &&
                        model.transform.Find(RangedArt.FrontMarker)!=null && model.transform.Find(RangedArt.SightMarker)!=null &&
                        !Array.Exists(model.GetComponentsInChildren<Collider>(),c=>c.enabled);
                    if(model.transform.Find(RangedArt.SupportMarker))supported++;
                    tested++;
                    lastActive=id;
                }
            }
            finally
            {
                RenderTexture.active=prior;RenderTexture.ReleaseTemporary(target);Destroy(pixels);
            }
            Debug.Log($"Sector 17 ranged art telemetry: held models={tested}; unique mesh/material sets={geometry.Count}; distinct rendered icons={icons.Count}");
            return valid && tested>=12 && geometry.Count==tested && icons.Count==tested && supported>=4;
        }

        bool RangedSaveMigration(RangedItem example)
        {
            if(!SaveDisk.TestMode)return false;
            const int olderSeed=78411831;
            string prev=SaveDisk.SlotTestDirectory;
            string own=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Ranged-"+Guid.NewGuid().ToString("N"));
            SaveDisk.SlotTestDirectory=own;
            try
            {
                var older=new ExpeditionSave{seed=olderSeed,role=AntiMemory,pack=new int[18],packLayout=new int[18],
                    packBelt=new int[6],skills=new bool[Skills.Length],worldLayoutVersion=0,rangedLoaded=null};
                older.pack[Supplies.Flashlight]=1;older.pack[Supplies.Hatchet]=1;older.pack[0]=3;
                older.packBelt[2]=Supplies.Hatchet+1;older.packLayout[4]=Supplies.Flashlight+1;
                bool wrote=SaveDisk.Write(older);
                var migrated=SaveDisk.Read(olderSeed);
                bool good=wrote && migrated!=null && migrated.pack.Length==Supplies.Id.Length &&
                    migrated.packBelt[2]==Supplies.Hatchet+1 && migrated.packLayout[4]==Supplies.Flashlight+1 &&
                    migrated.pack[0]==3 && migrated.pack[Supplies.Hatchet]==1 &&
                    migrated.pack[Supplies.Flashlight]==1 && migrated.rangedLoaded!=null &&
                    migrated.rangedLoaded.Length==Supplies.Id.Length &&
                    Array.TrueForAll(migrated.rangedLoaded,count=>count==0);
                if(good)for(int i=18;i<migrated.pack.Length;i++)good &= migrated.pack[i]==0;
                Check(good,RangeTest+"an original 18-item checkpoint preserves belt/inventory IDs and acquires no phantom equipment, loaded rounds or reserve");

                state.pack[example.Item]=1;state.pack[example.Ammo]=9;
                SetLoadedRanged(example.Item,Mathf.Min(2,example.Capacity));
                int expected=LoadedRanged(example.Item);
                var imported=SaveDisk.ReadSlot(1);
                bool created=SaveDisk.CreateSlot(2,state);
                var restored=SaveDisk.ReadSlot(2).State;
                bool kept=imported.Imported && imported.State?.seed==olderSeed && created && restored!=null && restored.rangedLoaded!=null &&
                    restored.rangedLoaded[example.Item]==expected && restored.pack[example.Ammo]==9 &&
                    restored.pack[example.Item]==1;
                Check(kept,RangeTest+"actual slotted checkpoint roundtrip keeps one equipped item, its loaded count and independent spare stock");
                return good && kept;
            }
            finally {SaveDisk.SlotTestDirectory=prev;}
        }

        void VerifyRangedCrate(RangedItem item,Transform sandbox)
        {
            var node=PlaceHouseCrate(sandbox,new Vector3(3,.23f,2),"qa/ranged",91203);
            if(!node){Check(false,RangeTest+"test stash can be placed");return;}
            RangedTestEquip(item);
            OpenHouseCrate(node);
            var box=activeHouseCrate;
            if(box==null){Check(false,RangeTest+"real house inventory can open");return;}
            Array.Clear(box.slots,0,box.slots.Length);Array.Clear(box.counts,0,box.counts.Length);
            int loaded=Mathf.Min(3,item.Capacity);
            int cap=RangedCatalog.AmmoCapacity(item.Ammo);
            SetLoadedRanged(item.Item,loaded);state.pack[item.Ammo]=cap;
            int blocked=QuickPackAt(PackRect(true,0).center);
            Check(blocked==0 && state.pack[item.Item]==1 && state.pack[item.Ammo]==cap &&
                LoadedRanged(item.Item)==loaded && Array.TrueForAll(box.counts,n=>n==0),
                RangeTest+"when reserve cannot accept the loaded units, H refuses the complete transfer without losing any state");
            state.pack[item.Ammo]=8;
            int moved=QuickPackAt(PackRect(true,0).center);
            int cell=Array.IndexOf(box.slots,item.Item+1);
            Check(moved==1 && cell>=0 && state.pack[item.Item]==0 && LoadedRanged(item.Item)==0 &&
                state.pack[item.Ammo]==8+loaded && box.counts[cell]==1,
                RangeTest+"H stores one unloaded item and returns its loaded units to reserve exactly once");
            if(cell>=0)
            {
                state.pack[item.Item]=1;SyncPackSlots();
                int noCopy=QuickPackAt(HouseCrateRect(cell).center);
                bool retained=noCopy==0 && box.counts[cell]==1 && state.pack[item.Item]==1;
                state.pack[item.Item]=0;SyncPackSlots();
                int got=QuickPackAt(HouseCrateRect(cell).center);
                Check(retained && got==1 && state.pack[item.Item]==1 && box.counts[cell]==0 &&
                    LoadedRanged(item.Item)==0 && state.pack[item.Ammo]==8+loaded,
                    RangeTest+"an existing copy blocks withdrawal; taking the stored item later returns it empty without changing reserve");
            }
            Open(null);
        }

        // Real on-foot contact, normal input, actual ammo, no live save edits.
        void VerifyAirborneShots()
        {
            var list=new List<RangedItem>(RangedCatalog.All);
            var burst=list.Find(w=>w.Mode==RangedMode.Burst);
            var auto=list.Find(w=>w.Mode==RangedMode.Auto && FiresBrass(w));
            var old=state;var oldPanel=panel;var pos=pawn.position;float oldYaw=yaw,oldPitch=pitch,oldGrace=damageGrace;
            int oldShots=rangedShotsFired;bool oldSpent=airBulletSpent;GameObject floor=null;
            try
            {
                state=JsonUtility.FromJson<ExpeditionSave>(JsonUtility.ToJson(old));
                Open(null);
                Vector3 center=pos+new Vector3(12,30,7);
                floor=art.Box(generated,"Airborne shot fixture",center,new Vector3(12,.4f,12),art.Concrete,true);
                Teleport(center+Vector3.up*.4f,0);Physics.SyncTransforms();
                controller.Move(Vector3.down*.8f);RangedTestInput();
                bool startGround=controller.isGrounded;controller.Move(Vector3.up*3);
                RangedTestLook(eye.transform.position+Vector3.up*50+Vector3.forward);
                RangedTestEquip(burst);SetLoadedRanged(burst.Item,0);
                state.pack[burst.Ammo]=6;int shots=rangedShotsFired;
                RangedTestInput(down:true,held:true);RangedTestWait(.35f);
                RangedTestInput(reload:true);RangedTestWait(burst.Reload+.2f);
                int ready=LoadedRanged(burst.Item);
                Check(startGround && !controller.isGrounded && !airBulletSpent && ready>=3 && rangedShotsFired==shots,
                    "air shots: leaving ground, dry fire and a real reload do not spend the allowance");
                RangedTestInput(down:true,held:true);RangedTestWait(.65f,held:true);
                RangedTestInput(down:true,held:true);
                Check(airBulletSpent && rangedShotsFired==shots+1 && LoadedRanged(burst.Item)==ready-1,
                    "air shots: burst, held click and repeated click spend exactly one round in flight");
                RangedTestEquip(auto,1);SetLoadedRanged(auto.Item,5);
                RangedTestInput(down:true,held:true);RangedTestWait(.65f,held:true);
                Check(rangedShotsFired==shots+1 && LoadedRanged(auto.Item)==5,
                    "air shots: switching weapons and holding automatic fire cannot create a second shot");
                controller.Move(Vector3.down*5);RangedTestInput();
                bool landed=controller.isGrounded && !airBulletSpent;
                RangedTestInput(down:true,held:true);RangedTestWait(.27f,held:true);
                Check(landed && rangedShotsFired>=shots+3 && !airBulletSpent,
                    "air shots: landing immediately restores normal ground fire");
                RangedTestWait(.8f);SetLoadedRanged(auto.Item,4);shots=rangedShotsFired;
                controller.Move(Vector3.up*3);
                RangedTestInput(down:true,held:true);RangedTestWait(.5f,held:true);
                Check(!controller.isGrounded && rangedShotsFired==shots+1 && LoadedRanged(auto.Item)==3,
                    "air shots: the next flight has its own single allowance");
            }
            finally
            {
                CancelRanged();rangedShotsFired=oldShots;airBulletSpent=oldSpent;
                if(floor!=null){floor.SetActive(false);Destroy(floor);}
                state=old;Teleport(pos,oldYaw);pitch=oldPitch;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);damageGrace=oldGrace;
                RefreshHeldItem();Open(oldPanel);Physics.SyncTransforms();
            }
        }

        IEnumerator VerifyRangedWeapons()
        {
            var catalogue=new List<RangedItem>();
            var ids=new HashSet<int>();var names=new HashSet<string>();var families=new HashSet<RangedFamily>();
            var modes=new HashSet<RangedMode>();var ammos=new HashSet<int>();bool legal=true;
            RangedItem single=default,automatic=default,burst=default,bow=default,spread=default;
            bool haveSingle=false,haveAuto=false,haveBurst=false,haveBow=false,haveSpread=false;
            foreach(var item in RangedCatalog.All)
            {
                catalogue.Add(item);families.Add(item.Family);modes.Add(item.Mode);ammos.Add(item.Ammo);
                legal &= item.Item>Supplies.Workbench && item.Item<Supplies.Id.Length && item.Ammo>Supplies.Workbench &&
                    item.Ammo<Supplies.Id.Length && item.Item!=item.Ammo && ids.Add(item.Item) && names.Add(item.Code) &&
                    Supplies.Id[item.Item]==item.Code && item.Capacity>0 &&
                    RangedCatalog.TryGet(item.Item,out var same) && same.Code==item.Code;
                if(!haveSingle && item.Family==RangedFamily.Pistol && item.Capacity>=3 && item.Pellets==1 &&
                    item.Mode!=RangedMode.Auto && item.Mode!=RangedMode.Burst && item.Mode!=RangedMode.Charge){single=item;haveSingle=true;}
                if(!haveAuto && item.Mode==RangedMode.Auto && item.Capacity>=4){automatic=item;haveAuto=true;}
                if(!haveBurst && item.Mode==RangedMode.Burst && item.Capacity>=3){burst=item;haveBurst=true;}
                if(!haveBow && item.Family==RangedFamily.Bow && item.Mode==RangedMode.Charge){bow=item;haveBow=true;}
                if(!haveSpread && item.Family==RangedFamily.Shotgun && item.Pellets>1 &&
                    item.Mode!=RangedMode.Auto && item.Mode!=RangedMode.Burst && item.Mode!=RangedMode.Charge){spread=item;haveSpread=true;}
            }
            Check(legal && catalogue.Count>=30 && families.Count>=12 && modes.Count>=4 && ammos.Count>=8,
                RangeTest+"the live catalogue has independent items, ammo classes, and a wide range of fictional weapon families and interaction modes");
            Check(haveSingle && haveAuto && haveBurst && haveBow && haveSpread,RangeTest+"all expected playable controls have dedicated catalogue entries");
            if(!legal || !haveSingle || !haveAuto || !haveBurst || !haveBow || !haveSpread)yield break;

            var savedPack=state.pack;var savedBag=state.packLayout;var savedBelt=state.packBelt;var savedLoaded=state.rangedLoaded;
            var savedBoxes=state.houseCrates;int savedSlot=state.activeBeltSlot;
            var savedPosition=pawn.position;float savedYaw=yaw,savedPitch=pitch,savedFov=eye.fieldOfView,savedWait=rangedWait;
            int savedCounter=rangedShotsFired;bool savedCreative=creativeMode;
            var priorDropIds=new HashSet<string>();
            if(state.droppedItems!=null)foreach(var row in state.droppedItems)if(row!=null)priorDropIds.Add(row.id);
            Transform area=null;Creature dummy=null;
            state.pack=new int[Supplies.Id.Length];state.packLayout=new int[Rows*PackColumns];
            state.packBelt=new int[BeltCount];state.rangedLoaded=new int[Supplies.Id.Length];
            state.houseCrates=new List<HouseCrateRecord>();
            try
            {
                bool sounds=true;
                foreach(string effect in new[]{"range-pistol","range-smg","range-shotgun","range-rifle",
                    "range-sniper","range-machine","range-bow","range-crossbow","range-tool","range-heavy","range-dry","range-reload"})
                    sounds &= clips.TryGetValue(effect,out var clip) && clip!=null && clip.length>0;
                Check(sounds,RangeTest+"all original fictional feedback and reload clips are loaded by the shipped Unity Resources");
                Check(RunCommand("arsenal pistols").Contains(single.Code) && RunCommand("arsenal ammo").Contains(Supplies.Id[single.Ammo]),
                    RangeTest+"the real arsenal screen commands enumerate a known model and its matching in-game supply");

                Check(RangedIconGeometry(catalogue),RangeTest+"every equipped model renders in the first-person camera with its own mesh/material silhouette and distinct real inventory icon");
                yield return VerifyFrontierWeapons(catalogue);
                yield return VerifyCinder(catalogue);
                Array.Clear(state.pack,0,state.pack.Length);Array.Clear(state.packLayout,0,state.packLayout.Length);
                Array.Clear(state.packBelt,0,state.packBelt.Length);Array.Clear(state.rangedLoaded,0,state.rangedLoaded.Length);
                RangedTestEquip(single,0);RangedTestEquip(automatic,1);RangedTestEquip(burst,2);RangedTestEquip(bow,3);RangedTestEquip(spread,4);
                SelectBelt(0);PoseHeldHand(0);
                noticeUntil=0;
                yield return CaptureFrame("sketch-ranged-first-person");
                SelectBelt(4);PoseHeldHand(0);
                yield return CaptureFrame("sketch-ranged-shotgun");
                Open(Panel.Inventory);
                yield return CaptureFrame("sketch-ranged-inventory");
                Open(null);

                Vector3 arenaAt=savedPosition+new Vector3(22,25,17);
                area=IndustrialArt.Group(generated,"Проверка игровых предметов",arenaAt);
                art.Box(area,"Игровой тестовый пол",Vector3.zero,new Vector3(17,.44f,33),art.Concrete,true);
                Vector3 feet=arenaAt+Vector3.up*.28f;
                Teleport(feet,0);Physics.SyncTransforms();controller.Move(Vector3.down*.24f);
                dummy=Creature.Create(art,area,new Vector3(0,.24f,5.3f),"173");
                dummy.Stun=30;dummy.HitPoints=800;Encounter.Creatures.Add(dummy);
                var body=dummy.GetComponent<CharacterController>();
                body.Move(Vector3.down*.14f);Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();
                var target=body.bounds.center;
                RangedTestEquip(single);SetLoadedRanged(single.Item,3);
                state.pack[single.Ammo]=5;RangedTestWait(1f,aim:true);PoseHeldHand(0);
                RangedTestLook(target);
                Check(RangedAiming && RangedAimBlend>.8f && eye.fieldOfView<70 && HeldSupply==single.Item,
                    RangeTest+"actual right-button aiming refocuses the camera without consuming a loaded unit");
                bool lineToCreature=RangedRay(eye.transform.position,eye.transform.forward,single.Range,out var before) &&
                    before.collider.GetComponentInParent<Creature>()==dummy;
                float hp=dummy.HitPoints;int shots=rangedShotsFired;
                RangedTestInput(down:true,held:true,aim:true);
                RangedTestWait(single.Interval*3+.25f,held:true,aim:true);
                bool hit=lineToCreature && dummy.HitPoints<hp && Vector3.Distance(rangedLastImpact,before.point)<.13f;
                Debug.Log($"Sector 17 ranged hit telemetry: sceneRay={lineToCreature}; collider={(before.collider?before.collider.name:"none")}; HP={hp:F1}->{dummy.HitPoints:F1}; fired={rangedShotsFired-shots}; loaded={LoadedRanged(single.Item)}; reserve={state.pack[single.Ammo]}");
                Check(rangedShotsFired==shots+1 && LoadedRanged(single.Item)==2 && state.pack[single.Ammo]==5 && hit,
                    RangeTest+"one click of a single-shot mode spends one loaded unit and hits the actual game creature; holding does not repeat");

                var barrier=art.Box(area,"Игровая преграда",new Vector3(0,1.15f,2.4f),new Vector3(2.4f,2.5f,.22f),art.Concrete,true);
                Physics.SyncTransforms();
                RangedTestInput(up:true);RangedTestWait(single.Interval+.2f);
                hp=dummy.HitPoints;shots=rangedShotsFired;
                int dents=nextScar;
                RangedTestInput(down:true,held:true);
                Check(dummy.HitPoints==hp && rangedShotsFired==shots+1 && LoadedRanged(single.Item)==1 &&
                    Vector3.Distance(rangedLastImpact,barrier.transform.position)<1.05f,
                    RangeTest+"a solid in-game wall stops the real hit; the attempted shot still spends just its own loaded unit");
                for(int i=0;i<12;i++)StepEffects(.05f);
                yield return new WaitForSeconds(.10f);
                RangedTestWait(.45f);
                yield return CaptureWeapon("concrete");
                int mark=dents%craters.Length;
                Check(nextScar==dents+1&&craters[mark].Surface==barrier.transform&&
                    Vector3.Distance(craters[mark].Body.position,rangedLastImpact)<.012f,
                    "cinder: one impact mark remains on the solid barrier at the actual hit");
                barrier.SetActive(false);StepEffects(.016f);
                Check(!craters[mark].Body.gameObject.activeSelf,"cinder: unloaded surfaces leave no floating decals");
                Destroy(barrier);Physics.SyncTransforms();

                RangedTestEquip(automatic,1);int ready=Mathf.Min(automatic.Capacity,6);SetLoadedRanged(automatic.Item,ready);
                RangedTestWait(1f);shots=rangedShotsFired;
                RangedTestInput(down:true,held:true);RangedTestWait(automatic.Interval*3.25f+.14f,held:true);
                int automaticSpent=rangedShotsFired-shots;
                RangedTestInput(up:true);RangedTestWait(.30f);
                Check(automaticSpent>=3 && automaticSpent<=ready && LoadedRanged(automatic.Item)==ready-automaticSpent &&
                    rangedShotsFired==shots+automaticSpent,
                    RangeTest+"the automatic game mode repeats during a held click, spends once per event and stops on release");

                RangedTestEquip(burst,2);ready=Mathf.Min(burst.Capacity,7);SetLoadedRanged(burst.Item,ready);
                int burstCount=Mathf.Min(ready,Mathf.Clamp(burst.Burst,2,5));RangedTestWait(1f);shots=rangedShotsFired;
                RangedTestInput(down:true,held:true);RangedTestInput(up:true);RangedTestWait(burst.Interval*(burstCount+2)+.32f);
                Check(rangedShotsFired==shots+burstCount && LoadedRanged(burst.Item)==ready-burstCount,
                    RangeTest+"a burst commits a bounded sequence from a single click and never exceeds its loaded stock");

                RangedTestEquip(spread,4);SetLoadedRanged(spread.Item,2);RangedTestWait(1f);shots=rangedShotsFired;
                int spreadReady=LoadedRanged(spread.Item);
                RangedTestInput(down:true,held:true);RangedTestInput(up:true);
                Check(spread.Pellets>1 && rangedShotsFired==shots+1 && spreadReady>0 && LoadedRanged(spread.Item)==spreadReady-1,
                    RangeTest+"a spread-mode click can emit multiple in-game traces but spends just one loaded unit");

                RangedTestEquip(bow,3);SetLoadedRanged(bow.Item,0);state.pack[bow.Ammo]=2;
                RangedTestWait(1f);shots=rangedShotsFired;
                RangedTestLook(body.bounds.center);
                RangedTestInput(down:true,held:true);RangedTestWait(Mathf.Max(.20f,bow.Charge)*.85f,held:true);
                bool drawn=RangedCharge>.58f && rangedShotsFired==shots && state.pack[bow.Ammo]==2;
                float beforeArrow=dummy.HitPoints;
                RangedTestInput(up:true);
                Check(drawn && RangedCharge==0 && rangedShotsFired==shots+1 && state.pack[bow.Ammo]==1,
                    RangeTest+"holding a charge does not fire or spend any reserve; releasing it commits one game action");
                bool inFlight=dummy.HitPoints==beforeArrow && Array.Exists(flyingRounds,f=>f.Remaining>0);
                RangedTestWait(.45f);
                Check(inFlight && dummy.HitPoints<beforeArrow && !Array.Exists(flyingRounds,f=>f.Remaining>0),
                    "frontier: a released arrow travels, reaches the test creature and retires");

                RangedTestEquip(single);SetLoadedRanged(single.Item,0);state.pack[single.Ammo]=2;
                RangedTestWait(1f);shots=rangedShotsFired;
                RangedTestInput(reload:true);
                bool preparing=RangedReloading && LoadedRanged(single.Item)==0 && state.pack[single.Ammo]==2;
                RangedTestWait(single.Reload*.28f);preparing &= LoadedRanged(single.Item)==0 && state.pack[single.Ammo]==2;
                RangedTestWait(single.Reload+.2f);
                Check(preparing && !RangedReloading && LoadedRanged(single.Item)==2 && state.pack[single.Ammo]==0 &&
                    rangedShotsFired==shots,RangeTest+"R transfers exactly the available reserve when the reload completes, never before");
                for(int i=0;i<2;i++){
                    RangedTestInput(down:true,held:true);RangedTestInput(up:true);RangedTestWait(single.Interval+.2f);
                }
                RangedTestInput(down:true,held:true);RangedTestInput(up:true);RangedTestInput(reload:true);
                RangedTestWait(single.Reload+.5f);
                Check(LoadedRanged(single.Item)==0 && state.pack[single.Ammo]==0 && rangedShotsFired==shots+2 &&
                    !RangedReloading,RangeTest+"spent stock stays at zero; an empty click and reload cannot create an extra shot or a negative count");

                state.pack[single.Ammo]=3;SetLoadedRanged(single.Item,0);
                RangedTestInput(reload:true);bool queued=RangedReloading;
                SelectBelt(1);RangedTestWait(single.Reload+.2f);
                Check(queued && !RangedReloading && LoadedRanged(single.Item)==0 && state.pack[single.Ammo]==3,
                    RangeTest+"switching the active hotbar item cancels a pending reload without shifting any stock");
                RangedTestEquip(single);SetLoadedRanged(single.Item,2);
                shots=rangedShotsFired;
                bool blocked=true;
                foreach(var overlay in new[]{Panel.Inventory,Panel.Console,Panel.Pause,Panel.Main})
                {
                    Open(overlay);
                    RangedTestInput(down:true,held:true,aim:true,reload:true);
                    RangedTestWait(single.Reload+.28f,held:true,aim:true);
                    blocked &= panel==overlay && rangedShotsFired==shots && LoadedRanged(single.Item)==2 &&
                        state.pack[single.Ammo]==3 && !RangedAiming && !RangedReloading;
                }
                Check(blocked,RangeTest+"game input cannot fire, aim, consume or reload underneath inventory, console, pause or the title UI");
                Open(null);
                RangedTestWait(.22f);

                creativeMode=true;
                int cart=state.pack[single.Item],magazine=LoadedRanged(single.Item);
                RunCommand("give "+single.Code+" 9");
                Check(cart==1 && state.pack[single.Item]==1 && LoadedRanged(single.Item)==magazine &&
                    Array.IndexOf(state.packBelt,single.Item+1)>=0 && Array.IndexOf(state.packLayout,single.Item+1)<0,
                    RangeTest+"giving a model already held cannot duplicate its stack, its magazine or its inventory placement");
                VerifyRangedCrate(single,area);
                RangedSaveMigration(single);
            }
            finally
            {
                // Bow range checks use a temporary elevated platform, not persistent world loot.
                state.droppedItems?.RemoveAll(row=>row!=null && row.stuckArrow && !priorDropIds.Contains(row.id));
                RefreshDroppedItems(true);
                if(dummy){Encounter.Creatures.Remove(dummy);dummy.gameObject.SetActive(false);Destroy(dummy.gameObject);}
                if(area){area.gameObject.SetActive(false);Destroy(area.gameObject);}
                Open(null);
                Array.Clear(flyingRounds,0,flyingRounds.Length);
                CancelRanged();rangedShotsFired=savedCounter;rangedWait=savedWait;creativeMode=savedCreative;
                state.pack=savedPack;state.packLayout=savedBag;state.packBelt=savedBelt;
                state.rangedLoaded=savedLoaded;state.houseCrates=savedBoxes;
                Teleport(savedPosition,savedYaw);pitch=savedPitch;eye.fieldOfView=savedFov;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                SelectBelt(savedSlot);SyncPackSlots();RefreshHeldItem();Physics.SyncTransforms();
            }
        }

        // CaptureFrame waits until the next render. Preserve the scripted input
        // until that render so real mouse buttons cannot cancel a test pose.
        bool testAimHeld,testDrawHeld;
        IEnumerator VerifyFrontierWeapons(List<RangedItem> equipment)
        {
            bool joints=true,feed=true;
            foreach(var spec in equipment)
            {
                var rig=heldObjects[spec.Item].GetComponent<FieldWeaponRig>();
                if(!rig){joints=false;continue;}
                rig.Animate(1,0,0,0,1,.02f);
                var rest=rig.Support.localPosition;
                var mouth=rig.Front.localPosition;
                rig.Animate(.42f,.8f,.48f,.94f,0,.02f);
                joints &= rig.Sight && rig.Front;
                if(spec.Family==RangedFamily.Bow)
                    joints &= rig.HasCord && !rig.HasRound && rig.Front.localPosition.z<mouth.z-.14f;
                if(spec.Family==RangedFamily.Crossbow)joints &= rig.HasCord&&!rig.HasRound;
                if(spec.Family==RangedFamily.Rifle||spec.Family==RangedFamily.Smg||spec.Family==RangedFamily.Sniper||
                   spec.Family==RangedFamily.MachineGun||spec.Family==RangedFamily.Nail||spec.Family==RangedFamily.FireProjector)
                    feed &= (rest-rig.Support.localPosition).sqrMagnitude>.001f;
                rig.Animate(1,0,0,0,1,.02f);
            }
            Check(joints&&feed,"frontier: all weapons have live joints, strings and moving reload grips");
            Array.Clear(state.pack,0,state.pack.Length);
            Array.Clear(state.packLayout,0,state.packLayout.Length);
            Array.Clear(state.packBelt,0,state.packBelt.Length);
            foreach(string code in new[]{"sniper_heavy","rifle_issued","bow_compound","revolver_power","shotgun_pump","mg_rotor","launcher_guided"})
            {
                var spec=equipment.Find(d=>d.Code==code);
                RangedTestEquip(spec);
                SetLoadedRanged(spec.Item,spec.Capacity);state.pack[spec.Ammo]=5;
                RangedTestWait(1.6f);PoseHeldHand(0);noticeUntil=0;
                if(code=="sniper_heavy"||code=="rifle_issued")
                {
                    yield return CaptureFrame("frontier-"+code);
                    testAimHeld=true;
                    RangedTestWait(.31f,aim:true);PoseHeldHand(0);
                    yield return CaptureFrame("frontier-"+code+"-ads");
                    testAimHeld=false;
                    if(code=="sniper_heavy")Check(opticShade&&eye.fieldOfView<26,"frontier: heavy scope renders and narrows the camera");
                    RangedTestWait(.31f);
                }
                else if(code=="shotgun_pump")
                {
                    SetLoadedRanged(spec.Item,0);
                    RangedTestInput(reload:true);
                    RangedTestWait(spec.Reload*.48f);
                    bool one=RangedReloading&&LoadedRanged(spec.Item)==1&&state.pack[spec.Ammo]==4;
                    int old=rangedShotsFired;
                    RangedTestInput(down:true,held:true);
                    RangedTestWait(.34f);PoseHeldHand(0);
                    Check(one && !RangedReloading && LoadedRanged(spec.Item)==0 && state.pack[spec.Ammo]==4 &&
                        rangedShotsFired==old+1,"frontier: interrupting a shell reload fires exactly the inserted round");
                }
                else
                {
                    if(code=="bow_compound"){testDrawHeld=true;RangedTestInput(down:true,held:true);RangedTestWait(.72f,held:true);}
                    if(code=="revolver_power"){SetLoadedRanged(spec.Item,0);RangedTestInput(reload:true);RangedTestWait(.82f);}
                    PoseHeldHand(0);
                    yield return CaptureFrame("frontier-"+code);
                    testDrawHeld=false;
                }
                CancelRanged();
            }
        }
    }
}
