using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyGathering()
        {
            var oldBelt=(int[])state.packBelt.Clone(); int oldActive=state.activeBeltSlot;
            var baseP=world.Base; string prefix="forage/0/0/start/";
            Interaction Pick(string key)=>Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Key==key);
            FellableTree StartTree()=>Array.Find(generated.GetComponentsInChildren<FellableTree>(),t=>t.Key=="tree/0/0/start/0");
            void Aim(Vector3 at,Vector3 position)
            {
                position.y=world.Height(position.x,position.z)+.08f;
                Teleport(position,0);
                var rotation=Quaternion.LookRotation(at-eye.transform.position).eulerAngles;
                yaw=rotation.y; pitch=Mathf.DeltaAngle(0,rotation.x);
                pawn.rotation=Quaternion.Euler(0,yaw,0);
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                Physics.SyncTransforms();
            }
            var tree=StartTree();
            Check(tree!=null && Pick(prefix+0)!=null && Pick(prefix+3)!=null,"starter sticks, stones and fellable tree near spawn");
            var all=generated.GetComponentsInChildren<Interaction>();
            Check(Array.Exists(all,i=>i.Kind==ActionKind.Gather && i.Item=="stone" && i.Key.Contains("/wild/")) &&
                Array.Exists(all,i=>i.Kind==ActionKind.Gather && i.Item=="stick" && i.Key.Contains("/wild/")),
                "wild chunks generate both collectible resource types");
            for(int i=0;i<4;i++)
            {
                var pick=Pick(prefix+i); if(pick==null) continue;
                Aim(pick.transform.position,pick.transform.position+Vector3.back*1.15f);
                var aimed=FindInteraction();
                Check(aimed==pick,"pickup under real E ray "+i);
                if(aimed!=pick) continue;
                if(i==0){noticeUntil=0; yield return CaptureFrame("hatchet-forage");}
                int id=pick.Variant,before=state.pack[id];
                AdvanceInteraction(pick,true,true,.02f);
                AdvanceInteraction(pick,true,true,.02f);
                Check(Harvested(pick.Key) && !pick.gameObject.activeInHierarchy && state.pack[id]==before+1,
                    "collected node disappears and awards exactly one "+i);
            }
            ToggleInventory();
            var recipe=QuickRecipes[2];
            int stones=state.pack[Supplies.Stone], sticks=state.pack[Supplies.Stick];
            state.pack[Supplies.Stick]=1;
            Check(!QuickCraft(recipe) && state.pack[Supplies.Stone]==stones && state.pack[Supplies.Stick]==1,
                "missing ingredient never consumes the other one");
            state.pack[Supplies.Stick]=sticks;
            Check(stones==2 && sticks==2 && QuickCraft(recipe) && state.pack[Supplies.Stone]==0 && state.pack[Supplies.Stick]==0 &&
                state.pack[Supplies.Hatchet]==1 && !QuickCraft(recipe),"craft real hatchet from four gathered nodes exactly once");
            int slot=Array.IndexOf(state.packBelt,Supplies.Hatchet+1);
            Check(slot>=0 && state.packBelt[0]==oldBelt[0] && Array.LastIndexOf(state.packBelt,Supplies.Hatchet+1)==slot &&
                Array.IndexOf(state.packLayout,Supplies.Hatchet+1)<0 && state.pack[Supplies.Hatchet]==1,
                "crafted axe appears exactly once, in the hotbar, without displacing stocked slots");
            SyncPackSlots(); detailId=Supplies.Hatchet;
            noticeUntil=0; yield return CaptureFrame("hatchet-inventory");
            ToggleInventory();
            if(tree!=null && slot>=0)
            {
                var stump=tree.transform.position; var stand=stump+Vector3.back*1.72f;
                float meshHeight=tree.GetComponent<MeshFilter>().sharedMesh.bounds.size.y;
                void Look(Vector3 at) {
                    var q=Quaternion.LookRotation(at-eye.transform.position).eulerAngles;
                    yaw=q.y; pitch=Mathf.DeltaAngle(0,q.x); pawn.rotation=Quaternion.Euler(0,yaw,0);
                    eye.transform.localRotation=Quaternion.Euler(pitch,0,0); Physics.SyncTransforms();
                }
                // Synthetic input uses the exact player strike + impact method and production physics.
                void Click() { stamina=MaxStamina; meleeAt=0; Strike(); if(impactAt>=0)ResolveHeldImpact(impactAt); }
                int hp=tree.Health,wood=state.pack[Supplies.Wood];
                Aim(tree.Axis(1.25f),stand); SelectBelt(0); var initialCounts=(int[])state.pack.Clone(); var initialBinds=(int[])state.packBelt.Clone(); Click();
                state.pack=initialCounts; state.packBelt=initialBinds; RefreshHeldItem();
                Check(tree.Health==hp,"ordinary item cannot chop");
                SelectBelt(slot); Aim(tree.Axis(1.25f),stump+Vector3.back*4.4f); Click();
                Check(tree.Health==hp && AimTree(out _)==null,"equipped axe cannot hit a distant trunk");
                Aim(tree.Axis(1.25f),stand); UpdateTreeMark();
                Check(aimedTree==tree && markObject!=null && markObject.activeSelf && markObject.GetComponent<Collider>()==null &&
                    HeldSupply==Supplies.Hatchet && shownHeld==Supplies.Hatchet && heldObjects[Supplies.Hatchet].activeInHierarchy,
                    "real tree shows physical mark before any damage; marker cannot intercept a ray");
                if(aimedTree==tree) Look(markPoint);
                var cover=GameObject.CreatePrimitive(PrimitiveType.Cube);
                cover.transform.position=Vector3.Lerp(eye.transform.position,markPoint,.56f); cover.transform.localScale=Vector3.one*.36f;
                Physics.SyncTransforms();Click();Check(tree.Health==hp && AimTree(out _)==null,"obstruction blocks actual impact ray");
                cover.SetActive(false);Destroy(cover);Physics.SyncTransforms();
                meleeAt=0;stamina=MaxStamina;Strike();SelectBelt(0);SelectBelt(slot);
                ResolveHeldImpact(Time.time+1);Check(tree.Health==hp && impactAt<0,"switching away and back cancels a pending impact");
                Look(tree.Axis(1.25f));UpdateTreeMark();Look(markPoint);noticeUntil=0;
                yield return CaptureFrame("hatchet-equipped");
                Look(markPoint);PoseHeldHand(0); Quaternion rest=viewArms.localRotation; var previous=markPoint;
                meleeAt=0; stamina=MaxStamina; Strike(); float scheduled=impactAt;
                Strike(); ResolveHeldImpact(scheduled-.02f);
                Check(tree.Health==hp && scheduled>Time.time && impactAt==scheduled,"no impact at mouse-down or before contact; double click rejected");
                Time.timeScale=.18f;
                yield return new WaitForSeconds(.14f);
                Check(tree.Health==hp && Quaternion.Angle(rest,viewArms.localRotation)>7,"real player wind-up visibly raises axe before damage");
                yield return CaptureFrame("hatchet-windup");
                Time.timeScale=1;
                yield return new WaitForSeconds(.28f);
                ResolveHeldImpact(Time.time+1);Strike();
                Check(tree.Health==hp-tree.Ordinary && (previous-markPoint).magnitude>.18f,"one live contact, exactly one precision hit; mark moves");
                int normalSwings=1;
                while(!tree.Felled && normalSwings<10)
                {
                    if(aimedTree!=tree) break;
                    Look(markPoint); Click(); normalSwings++;
                }
                Check(tree.Felled && normalSwings==tree.Perfect && !tree.Bark.enabled && Harvested(tree.Key) &&
                    state.pack[Supplies.Wood]==wood+4,"starter tree falls after exact marked count, gives four wood and loses collider");
                Click();Check(state.pack[Supplies.Wood]==wood+4,"fallen tree cannot grant duplicate wood");
                yield return CaptureFrame("hatchet-felled");
                // Exercise each mesh-height band, via real aim rays on independently spawned production trees.
                var fixtureHeights=new[]{7f,9f,11f,14f};
                for(int tier=0;tier<4;tier++)
                for(int mode=0;mode<(tier==1?3:2);mode++)
                {
                    var t=art.Woodland(generated,generated.InverseTransformPoint(stump),fixtureHeights[tier]/meshHeight,
                        37+tier*41,2,true).GetComponent<FellableTree>();
                    t.Key="check/bark/"+tier+"/"+mode;
                    Physics.SyncTransforms(); Aim(t.Axis(1.25f),stand); UpdateTreeMark();
                    bool ok=t.Perfect==tier+4 && aimedTree==t; int hits=0,expected=mode==0?t.Perfect:mode==1?t.Ordinary:
                        1+Mathf.CeilToInt((float)(t.Perfect*t.Ordinary-t.Ordinary)/t.Perfect);
                    while(ok && !t.Felled && hits<25)
                    {
                        bool precise=mode==0 || mode==2 && hits==0;
                        Vector3 point=precise?markPoint:t.Axis(.62f);
                        Look(point); var real=AimTree(out var ray);
                        ok=real==t && IsMarkedHit(t,ray)==precise;
                        if(!ok)break;
                        int oldHealth=t.Health; Click(); hits++;
                        ok=t.Health==Mathf.Max(0,oldHealth-(precise?t.Ordinary:t.Perfect));
                    }
                    Check(ok && t.Felled && hits==expected,"height "+fixtureHeights[tier]+"m; "+(mode==0?"on-mark":mode==1?"off-mark":"mixed")+" exact impacts "+hits+"/"+expected);
                    t.gameObject.SetActive(false);Destroy(t.gameObject);collected.Remove(t.Key); ClearTreeMark();
                }
                state.pack[Supplies.Wood]=wood+4;
                int[] beforePose=(int[])state.pack.Clone(); int[] beforeBindings=(int[])state.packBelt.Clone();
                var wrists=new System.Collections.Generic.HashSet<Vector3>(); bool fits=true;
                for(int id=0;id<=Supplies.Workbench;id++)
                {
                    state.pack[id]=Mathf.Max(1,state.pack[id]); state.packBelt[slot]=id+1; RefreshHeldItem(); PoseHeldHand(0);
                    var item=heldObjects[id].transform;var g=GripFor(id);
                    fits &= item.gameObject.activeInHierarchy && Vector3.Distance(item.TransformPoint(g.anchor),heldSocket.TransformPoint(g.contact))<.001f;
                    wrists.Add(heldSocket.localEulerAngles);
                }
                Check(fits && wrists.Count==Supplies.Workbench+1,"all original equipped meshes have unique wrist rotation and sit exactly at their own authored grip");
                state.pack=beforePose;state.packBelt=beforeBindings;RefreshHeldItem(); 
                // Synchronously stream away and return. No changes written to a real user save.
                world.LoadAround(baseP+Vector3.right*(WorldLayout.ChunkSize*8),true);
                world.LoadAround(baseP,true); Physics.SyncTransforms();
                Check(StartTree()==null && Pick(prefix+0)==null && Pick(prefix+1)==null && Pick(prefix+2)==null && Pick(prefix+3)==null,
                    "felled tree and gathered nodes never reappear after chunk unload/reload");
            }
            state.packBelt=oldBelt; SelectBelt(oldActive); stamina=MaxStamina; meleeAt=0;
            Teleport(baseP,0); noticeUntil=0; Physics.SyncTransforms();
        }

        void CheckThirteenSupplySave()
        {
            var fixture=new ExpeditionSave{seed=-9142043,pack=new int[13],storage=new int[65]};
            fixture.pack[11]=5; fixture.pack[Supplies.Flashlight]=0;
            for(int i=0;i<65;i++) fixture.storage[i]=i+1;
            var saved=SaveDisk.Write(fixture) ? SaveDisk.Read(fixture.seed) : null;
            bool ok=saved!=null && saved.pack.Length==Supplies.Id.Length && saved.pack[11]==5 && saved.pack[12]==0 &&
                saved.storage.Length==5*Supplies.Id.Length && saved.pack[Supplies.Stone]==0;
            for(int bag=0;bag<5 && ok;bag++)
                for(int id=0;id<Supplies.Id.Length;id++)
                    ok &= saved.storage[bag*Supplies.Id.Length+id]==(id<13 ? fixture.storage[bag*13+id] : 0);
            Check(ok,"13-item save retains every locker cell and never grants another flashlight");
        }
    }
}
