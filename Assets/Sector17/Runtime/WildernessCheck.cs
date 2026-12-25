using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string WildProof="wilderness: ";
        const int WildProofSeed=781433;
        bool OpenWildFixture(int slot,int seed)
        {
            if(started)BackToTitle();
            OpenWorldSlots();
            if(!SelectWorldSlot(slot)||!CreateWorldInSlot(slot,seed))return false;
            Open(null);
            return world!=null && world.Sketch!=null;
        }

        IEnumerator VerifyWildCountry()
        {
            if(!SaveDisk.TestMode){Check(false,WildProof+"requires disposable saves");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            var oldMenu=titleWorldSlots;
            bool oldSketch=verifySketchWorld, oldCreative=creativeMode;
            int tv=verifyTerrainVersion,lv=verifyWorldLayoutVersion,sv=verifyShopVersion,bv=verifyBridgeStyleVersion,uv=verifyUrbanStyleVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Wild-"+Guid.NewGuid().ToString("N"));
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyWorldLayoutVersion=verifyShopVersion=verifyBridgeStyleVersion=verifyUrbanStyleVersion=1;
                if(!OpenWildFixture(1,WildProofSeed)){Check(false,WildProof+"creates an isolated playable slot");yield break;}
                creativeMode=false;
                Check(state.terrainVersion==4 && world.TerrainVersion==4,WildProof+"new slot constructs collidable version-four landscape");
                if(world.TerrainVersion!=4)yield break;
                var origin=world.Base;
                var table=new List<WildernessSite>();
                foreach(WildernessKind kind in Enum.GetValues(typeof(WildernessKind)))
                    if(world.TryNearestWildernessRuin(origin,kind,out var entry,24))table.Add(entry);
                Check(table.Count==5,WildProof+"five separate discovery types occur in the starting region");
                RunCommand("ruins camp");
                bool guided=pinned && world.TryNearestWildernessRuin(PlayerPosition,WildernessKind.Firepit,out var atCamp,24) &&
                    (FlatPoint(landmark)-atCamp.Center).sqrMagnitude<.001f;
                Open(Panel.Console);consoleInput="ruins hou";ResetConsoleCompletion();
                CompleteConsoleToken(consoleInput.Length,consoleInput.Length,false);
                bool tab=consoleInput.Trim()=="ruins house";consoleInput="";ResetConsoleCompletion();Open(null);
                Check(guided && tab,WildProof+"test-console pin selects a real burnt camp and Tab completes the house command");
                bool dry=true,stable=true,different=true;float radius=0;
                foreach(var site in table)
                {
                    var q=site.Center;var p=new Vector3(q.x,world.Height(q.x,q.y),q.y);
                    dry &= world.Sketch.Water(q)<0 && world.Sketch.Road(q)<0 && world.Sketch.Rail(q)<0 && p.y>SketchRegion.WaterLevel;
                    stable &= world.TryWildernessRuin(world.Coordinate(p),out var same) && same.Kind==site.Kind && (same.Center-q).sqrMagnitude<.0001f && Mathf.Abs(Mathf.DeltaAngle(same.Yaw,site.Yaw))<.01f;
                    radius=Mathf.Max(radius,Vector2.Distance(FlatPoint(origin),q));
                    foreach(var other in table)if(other.Kind!=site.Kind && (other.Center-q).sqrMagnitude<64)different=false;
                    Debug.Log($"Sector 17 wilderness sample: seed={WildProofSeed} {site.Kind} x={q.x:F0} z={q.y:F0} y={p.y:F1}");
                }
                Check(table.Count>=4 && stable && dry && different && radius>60,WildProof+"native plans reconstruct deterministically on dry land clear of traffic, at distinct locations");
                foreach(var site in table)
                {
                    var q=site.Center;var p=new Vector3(q.x,world.Height(q.x,q.y),q.y);
                    TransportAt(p+Vector3.up*.25f);
                    var marks=Array.FindAll(generated.GetComponentsInChildren<WildernessRuinMarker>(),m=>(m.Site.Center-q).sqrMagnitude<.02f);
                    var mark=marks.Length>0?marks[0]:null;
                    var mf=mark?mark.GetComponent<MeshFilter>():null;
                    bool drawn=mf && mf.sharedMesh && mf.sharedMesh.vertexCount>36 && mark.GetComponentInChildren<MeshRenderer>()!=null;
                    bool solid=mark && Array.Exists(mark.GetComponentsInChildren<Collider>(),c=>c.enabled&&!c.isTrigger);
                    // Incoming natural hearths are true child RustCampfire prefabs rather than
                    // the old single root mesh. Require the exact streamed hearth, not the
                    // neighbouring forage props, so a missing rig or collider still fails.
                    if(site.Kind==WildernessKind.Firepit && mark){
                        var hearths=mark.GetComponentsInChildren<RustCampfire>(false);
                        var hearth=hearths.Length==1?hearths[0]:null;
                        int renderedParts=0,solidParts=0;
                        if(hearth){
                            foreach(var part in hearth.GetComponentsInChildren<MeshFilter>(false)){
                                var renderer=part.GetComponent<MeshRenderer>();
                                if(part.sharedMesh&&part.sharedMesh.vertexCount>36&&renderer&&renderer.enabled&&
                                    !renderer.forceRenderingOff&&renderer.gameObject.activeInHierarchy)renderedParts++;
                            }
                            foreach(var c in hearth.GetComponentsInChildren<Collider>(false))
                                if(c&&c.enabled&&!c.isTrigger&&c.gameObject.activeInHierarchy)solidParts++;
                        }
                        var cell=world.Coordinate(p);
                        string key="wildfire/"+state.seed+"/"+WorldLayout.Key(cell.x,cell.y);
                        var stoves=mark.GetComponentsInChildren<FieldStove>(false);
                        var stove=stoves.Length==1?stoves[0]:null;
                        var use=stove?stove.GetComponent<Interaction>():null;
                        var trigger=stove?stove.GetComponent<SphereCollider>():null;
                        bool linked=hearth&&stove&&stove.Device!=null&&stove.Device.campfire&&
                            stove.Device.wildernessKey==key&&stove.Fire==hearth.HotRoot&&
                            use&&use.Kind==ActionKind.Stove&&use.Key==key&&use.gameObject.activeInHierarchy&&
                            trigger&&trigger.enabled&&trigger.isTrigger;
                        drawn=hearths.Length==1&&renderedParts>0&&linked;
                        solid=solidParts>0;
                        Debug.Log(WildProof+$"natural hearth actual child rigs={hearths.Length} visible mesh parts >36 vertices={renderedParts} solid colliders={solidParts} stove actions={stoves.Length} linked={linked}");
                    }
                    Check(marks.Length==1 && drawn && solid,WildProof+site.Kind+" streams a unique rendered ruin with collision");
                    if(mark && (site.Kind==WildernessKind.Cottage||site.Kind==WildernessKind.Firepit))
                    {
                        bool home=site.Kind==WildernessKind.Cottage;
                        float reach=home?Mathf.Max(12f,site.Radius*1.6f):4.8f;
                        WildFrameSubject(mark.transform,p+Vector3.up*(home?1.5f:.25f),reach,home?1.9f:1.55f);
                        yield return CaptureFrame(home?"wilderness-cottage":"wilderness-firepit");
                    }
                }
                if(table.Count>0)
                {
                    var s=table[0];var q=s.Center;
                    var far=new Vector3(q.x+385,0,q.y+290);
                    world.LoadAround(far,true);Physics.SyncTransforms();
                    bool off=!Array.Exists(generated.GetComponentsInChildren<WildernessRuinMarker>(),m=>(m.Site.Center-q).sqrMagnitude<.02f);
                    world.LoadAround(new Vector3(q.x,0,q.y),true);Physics.SyncTransforms();
                    bool on=Array.FindAll(generated.GetComponentsInChildren<WildernessRuinMarker>(),m=>(m.Site.Center-q).sqrMagnitude<.02f && m.Site.Kind==s.Kind).Length==1;
                    Check(off&&on,WildProof+"leaving and returning streams the same scenery once");
                }
                yield return VerifyWildRelief();
                yield return VerifyWildRepair();
                // Check reconstruction on a real reopen, then compare the same parcels in a different seed.
                bool reopened=WriteCurrentCheckpoint() && SelectFixtureWorld(1);
                Open(null);
                bool sameSeed=reopened && state.seed==WildProofSeed && table.Count>0;
                foreach(var s in table)
                    sameSeed &= world.TryWildernessRuin(world.Coordinate(new Vector3(s.Center.x,0,s.Center.y)),out var rebuilt) && rebuilt.Kind==s.Kind && (rebuilt.Center-s.Center).sqrMagnitude<.0001f;
                Check(sameSeed,WildProof+"reopening a slot reconstructs its chosen ruins and locations");
                bool fresh=OpenWildFixture(2,WildProofSeed+1);int changes=0;
                if(fresh)foreach(var s in table)
                {
                    if(!world.TryWildernessRuin(world.Coordinate(new Vector3(s.Center.x,0,s.Center.y)),out var next) || next.Kind!=s.Kind || (next.Center-s.Center).sqrMagnitude>1)changes++;
                }
                Check(fresh && changes>=2,WildProof+"a second seed changes parcel locations or their contents");
                verifyTerrainVersion=3;
                bool legacy=OpenWildFixture(3,WildProofSeed) && world.TerrainVersion==3;
                if(legacy)foreach(var s in table)legacy &= !world.TryWildernessRuin(world.Coordinate(new Vector3(s.Center.x,0,s.Center.y)),out _);
                Check(legacy && world.RoadWreckSites.Count==0,WildProof+"v3 worlds acquire neither new ruins nor roadside wrecks");
            }
            finally
            {
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;titleWorldSlots=oldMenu;
                verifySketchWorld=oldSketch;verifyTerrainVersion=tv;verifyWorldLayoutVersion=lv;verifyShopVersion=sv;verifyBridgeStyleVersion=bv;verifyUrbanStyleVersion=uv;
                creativeMode=oldCreative;Open(Panel.Main);
            }
        }

        void WildFrameSubject(Transform subject,Vector3 aim,float distance,float eyeHeight)
        {
            Vector3 best=aim+Vector3.right*distance;float scoreBest=float.NegativeInfinity;
            for(int i=0;i<24;i++)
            {
                var off=Quaternion.Euler(0,subject.eulerAngles.y+36+i*15,0)*Vector3.forward*distance;
                var p=aim+off;p.y=world.Height(p.x,p.z)+.12f;
                var eyes=p+Vector3.up*eyeHeight;var ray=aim-eyes;
                float clearance=1;
                foreach(var hit in Physics.RaycastAll(eyes,ray.normalized,ray.magnitude-.15f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    if(hit.collider.transform==subject || hit.collider.transform.IsChildOf(subject) || hit.collider is CharacterController)continue;
                    clearance=Mathf.Min(clearance,hit.distance/ray.magnitude);
                }
                float score=clearance*12-Mathf.Abs(eyes.y-aim.y-eyeHeight*.5f)*.16f-i*.002f;
                if(score>scoreBest){scoreBest=score;best=p;}
            }
            world.LoadAround(best,true);Physics.SyncTransforms();
            var toward=aim-best;Teleport(best,Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg);
            toward=aim-eye.transform.position;
            pitch=-Mathf.Atan2(toward.y,new Vector2(toward.x,toward.z).magnitude)*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            SelectBelt(BeltCount-1);noticeUntil=0;clock=ShiftLength*.36f;UpdateAmbience();
        }
    }
}