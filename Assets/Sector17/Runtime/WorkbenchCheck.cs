using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyTierOneWorkbench()
        {
            var savedPack=(int[])state.pack.Clone();var savedBag=(int[])state.packLayout.Clone();
            var savedBelt=(int[])state.packBelt.Clone();int slot=state.activeBeltSlot;
            var savedPos=pawn.position;float savedYaw=yaw;bool oldMode=creativeMode;
            int id=Supplies.Workbench,w=Supplies.Wood;
            var recipe=Array.Find(QuickRecipes,r=>r.Result==id);
            Open(Panel.Inventory);creativeMode=false;
            state.pack[id]=0;state.pack[w]=20;state.pack[6]=3;
            Check(!QuickCraft(recipe) && state.pack[w]==20 && state.pack[6]==3 && state.pack[id]==0,"T1 bench: hand crafting refuses missing parts without spending wood");
            state.pack[6]=4;state.pack[w]=19;
            Check(!QuickCraft(recipe) && state.pack[w]==19 && state.pack[6]==4 && state.pack[id]==0,"T1 bench: hand crafting refuses missing wood without spending parts");
            state.pack[w]=20;
            Check(QuickCraft(recipe) && state.pack[id]==1 && state.pack[w]==0 && state.pack[6]==0,"T1 bench: 20 wood and 4 parts pay once for one real kit");
            Check(!QuickCraft(recipe) && state.pack[id]==1,"T1 bench: no repeated craft without resources");
            creativeMode=true;
            Check(QuickCraft(recipe) && state.pack[id]==2 && state.pack[w]==0 && state.pack[6]==0,"T1 bench: creative uses same recipe without material charge");
            creativeMode=false;
            if(Array.IndexOf(state.packBelt,id+1)<0)MoveInPack(false,Array.IndexOf(state.packLayout,id+1),true,4);
            SelectBelt(Array.IndexOf(state.packBelt,id+1));detailId=id;
            yield return CaptureFrame("workbench1-inventory");
            Open(null);
            bool found=false;Vector3 locationHint=default;Quaternion rotation=default;benchTurns=0;
            // Seek an actually clear patch in the level, not a mock collider or a forced valid flag.
            foreach(var off in new[]{new Vector3(-2,0,-7),new Vector3(-2,0,-6),new Vector3(-2,0,-5),new Vector3(-3,0,-4),new Vector3(-5,0,-5),new Vector3(4,0,-6),new Vector3(-6,0,-1),Vector3.zero})
            {
                var v=world.Base+off;v.y=world.Height(v.x,v.z)+.05f;
                Teleport(v,197);Physics.SyncTransforms();
                if(WorkbenchSite(out locationHint,out rotation))
                {
                    benchTurns=1;bool both=WorkbenchSite(out _,out _);benchTurns=0;
                    if(both){found=true;break;}
                }
            }
            Check(found && HeldSupply==id,"T1 bench: real zone terrain accepts a held kit");
            if(found)
            {
                int n=state.devices.Count;
                var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);
                blocker.transform.position=locationHint+Vector3.up*.83f;
                blocker.transform.localScale=new Vector3(.35f,1.35f,.3f);Physics.SyncTransforms();
                UpdateWorkbenchPreview();
                Check(!PlaceWorkbench() && state.devices.Count==n && state.pack[id]==2,"T1 bench: occupied footprint vetoes placement without spending or duplicating");
                blocker.SetActive(false);Destroy(blocker);Physics.SyncTransforms();
                benchTurns=1;bool rotated=WorkbenchSite(out _,out var after);
                Check(rotated && Mathf.Abs(Quaternion.Angle(rotation,after)-90)<.1f,"T1 bench: secondary action rotates preview 90 degrees");
                benchTurns=0;UpdateWorkbenchPreview();noticeUntil=0;
                Check(benchGhost!=null && benchGhost.activeSelf && benchGhost.GetComponentInChildren<Collider>()==null,"T1 bench: non-colliding preview uses workbench geometry");
                yield return CaptureFrame("workbench1-preview");
                bool placed=PlaceWorkbench();Physics.SyncTransforms();
                Check(placed && state.pack[id]==1 && state.devices.Count==n+1 && state.devices[n].workbench,"T1 bench: confirm consumes exactly one kit and registers device");
                Check(!PlaceWorkbench() && state.pack[id]==1 && state.devices.Count==n+1,"T1 bench: repeated click cannot stack furniture in an occupied footprint");
                if(placed)
                {
                    var d=state.devices[n];var origin=pawn.position;
                    Interaction Node()=>Array.Find(generated.GetComponentsInChildren<Interaction>(),v=>v.Kind==ActionKind.Workbench && v.Code=="tier1" && Vector3.Distance(v.transform.position,d.position)<2);
                    var node=Node();
                    var face=Quaternion.Euler(0,d.yaw,0);
                    var cameraFeet=d.position+face*new Vector3(1.15f,0,-2.30f);
                    cameraFeet.y=world.Height(cameraFeet.x,cameraFeet.z)+.035f;
                    var aim=d.position+Vector3.up*.92f;
                    var forward=aim-(cameraFeet+Vector3.up*1.58f);
                    Teleport(cameraFeet,Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg);
                    pitch=-Mathf.Asin(forward.normalized.y)*Mathf.Rad2Deg;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                    SelectBelt((state.activeBeltSlot+1)%BeltCount); HideWorkbenchPreview(); noticeUntil=0;Physics.SyncTransforms();
                    yield return CaptureFrame("workbench1-placed");
                    var aimed=FindInteraction();
                    Check(aimed!=null && aimed==node,"T1 bench: front of physical model accepts production E ray");
                    if(aimed==node && node!=null)AdvanceInteraction(aimed,true,true,.02f);
                    Check(panel==Panel.Workbench && machine==node && node!=null,"T1 bench: E opens functional field recipes");
                    Open(null); machine=null;
                    var f=new ExpeditionSave{seed=-9142048,pack=(int[])state.pack.Clone(),devices=new System.Collections.Generic.List<FieldDevice>{d}};
                    var loaded=SaveDisk.Write(f)?SaveDisk.Read(f.seed):null;
                    Check(loaded!=null && loaded.pack[id]==1 && loaded.devices.Count==1 && loaded.devices[0].workbench && loaded.devices[0].position==d.position && Mathf.Abs(Mathf.DeltaAngle(loaded.devices[0].yaw,d.yaw))<.01f,"T1 bench: checkpoint preserves type, one item, floor position and rotated facing");
                    world.LoadAround(origin+Vector3.right*(WorldLayout.ChunkSize*8),true);world.LoadAround(origin,true);Physics.SyncTransforms();
                    Check(Node()!=null && Node()!=node,"T1 bench: streamed-out chunk rebuilds functioning bench");
                    state.devices.Remove(d);
                }
            }
            var legacy=new ExpeditionSave{seed=-9142049,pack=new int[17],storage=new int[85]};
            for(int i=0;i<85;i++)legacy.storage[i]=i+1;
            var migrated=SaveDisk.Write(legacy)?SaveDisk.Read(legacy.seed):null;
            bool ok=migrated!=null && migrated.pack.Length==Supplies.Id.Length && migrated.pack[id]==0 && migrated.storage.Length==Supplies.Id.Length*5;
            for(int bag=0;bag<5 && ok;bag++)for(int item=0;item<17;item++)ok &= migrated.storage[bag*Supplies.Id.Length+item]==legacy.storage[bag*17+item];
            Check(ok,"T1 bench: previous Guard 17-item save preserves every locker slot");
            Open(null);HideWorkbenchPreview();creativeMode=oldMode;benchTurns=0;state.pack=savedPack;state.packLayout=savedBag;state.packBelt=savedBelt;SelectBelt(slot);Teleport(savedPos,savedYaw);noticeUntil=0;Physics.SyncTransforms();
        }
    }
}
