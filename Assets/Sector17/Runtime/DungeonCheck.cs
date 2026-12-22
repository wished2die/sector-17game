using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string DungeonProofTag="seeded dungeon: ";
        const string DungeonUrbanKey="urban-dungeon/";

        Transform ActiveDungeonRoot()
        {
            // Structure names have an rt_ prefix. Follow the actual active interior,
            // including the service hatch in a still-visible research building.
            if(location!=Location.Dungeon||interior==null)return null;
            var dungeon=interior.Structure;
            return dungeon&&dungeon.gameObject.activeInHierarchy?dungeon:null;
        }

        bool DungeonAim(Interaction target,Vector3 feet)
        {
            if(target==null)return false;
            var ray=target.transform.position-feet;
            Teleport(feet,Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg);
            ray=target.transform.position-eye.transform.position;
            pitch=-Mathf.Atan2(ray.y,Mathf.Sqrt(ray.x*ray.x+ray.z*ray.z))*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
            return FindInteraction()==target;
        }

        bool DungeonProbeAround(Interaction target,out Vector3 feet)
        {
            if(target!=null)
            {
                var look=target.transform.position;
                foreach(float radius in new[]{1.35f,1.75f,.91f,2.1f,2.5f,.66f})
                for(int direction=0;direction<12;direction++)
                {
                    var ray=look+Quaternion.Euler(0,direction*30,0)*Vector3.forward*radius+Vector3.up*.39f;
                    if(!Physics.Raycast(ray,Vector3.down,out var hit,2.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        hit.collider is CharacterController || hit.normal.y<.8f || look.y-hit.point.y<.055f || look.y-hit.point.y>1.8f)continue;
                    var stand=hit.point+Vector3.up*.065f;
                    if(Physics.CheckCapsule(stand+Vector3.up*.32f,stand+Vector3.up*1.46f,.29f,1<<8,QueryTriggerInteraction.Ignore))continue;
                    if(DungeonAim(target,stand)){feet=stand;return true;}
                }
            }
            feet=default;
            return false;
        }

        bool DungeonUse(Interaction action,Vector3 feet)
        {
            if(!DungeonAim(action,feet))return false;
            var aimed=FindInteraction();
            AdvanceInteraction(aimed,true,true,.02f);
            if(aimed.Hold>0 && holding==aimed)AdvanceInteraction(aimed,false,true,4+aimed.Hold);
            return true;
        }

        bool DungeonFindUrban(out Interaction door,out Vector3 feet,out Vector3 around)
        {
            foreach(var lot in world.UrbanPlan.Buildings)
            {
                if(!lot.Dungeon)continue;
                around=new Vector3(lot.Center.x,world.Height(lot.Center.x,lot.Center.y),lot.Center.y);
                world.LoadAround(around,true);Physics.SyncTransforms();
                string key=DungeonUrbanKey+lot.City+"/"+lot.Id;
                door=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.DungeonEnter &&
                    (i.Key==key || i.Key.EndsWith("/"+key,StringComparison.Ordinal)));
                if(door!=null && DungeonProbeAround(door,out feet))return true;
            }
            door=null;feet=around=default;
            return false;
        }

        static string DungeonTopology(DungeonLayout plan)
        {
            var topology=new List<string>();
            foreach(var room in plan.Rooms)topology.Add("room:"+room.Cell+"/"+room.Depth);
            foreach(var edge in plan.Links)
            {
                string a=plan.Rooms[edge.A].Cell.ToString(),b=plan.Rooms[edge.B].Cell.ToString();
                if(string.CompareOrdinal(a,b)>0){string s=a;a=b;b=s;}
                topology.Add("link:"+a+"/"+b+"/"+edge.Door);
            }
            topology.Add("goal:"+plan.Rooms[plan.Goal].Cell);
            topology.Sort(StringComparer.Ordinal);
            return string.Join(";",topology);
        }

        // Room positions and the native meshes, materials, lights, and props, not a second generator.
        static string DungeonAppearance(Transform root,bool exact)
        {
            if(root==null)return "";
            var rows=new List<string>();
            foreach(var m in root.GetComponentsInChildren<MeshRenderer>())
            {
                var node=m.transform;var filter=m.GetComponent<MeshFilter>();
                var item=new StringBuilder(node.name).Append('/').Append(filter && filter.sharedMesh?filter.sharedMesh.vertexCount:0);
                if(exact)item.Append('/').Append(root.InverseTransformPoint(node.position).ToString("F4"))
                    .Append(node.rotation.eulerAngles.ToString("F2")).Append(node.lossyScale.ToString("F3"));
                foreach(var material in m.sharedMaterials)
                    if(material)item.Append('/').Append(material.name).Append(':').Append(material.shader.name)
                        .Append(material.HasProperty("_Color")?ColorUtility.ToHtmlStringRGBA(material.GetColor("_Color")):"");
                rows.Add(item.ToString());
            }
            foreach(var light in root.GetComponentsInChildren<Light>())
            {
                string point=exact?root.InverseTransformPoint(light.transform.position).ToString("F4"):"";
                rows.Add("light:"+point+ColorUtility.ToHtmlStringRGBA(light.color)+":"+light.range.ToString("F2"));
            }
            foreach(var item in root.GetComponentsInChildren<TextMesh>())rows.Add("sign:"+item.text);
            rows.Sort(StringComparer.Ordinal);
            return string.Join(";",rows);
        }

        bool DungeonExit(Vector3 outside)
        {
            var root=ActiveDungeonRoot();
            var exit=root?Array.Find(root.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Exit):null;
            return DungeonProbeAround(exit,out var stand) && DungeonUse(exit,stand) && !Indoor &&
                Vector3.Distance(PlayerPosition,outside)<.48f;
        }
        bool DungeonWalkTo(Vector3 goal)
        {
            int stuck=0;
            for(int step=0;step<150;step++)
            {
                var before=PlayerPosition;
                var left=goal-before;left.y=0;
                if(left.sqrMagnitude<.075f)return controller.isGrounded;
                controller.Move(Vector3.ClampMagnitude(left,.18f)+Vector3.down*.038f);
                var actual=PlayerPosition-before;actual.y=0;
                if(actual.sqrMagnitude<.0003f){if(++stuck>8)return false;}
                else stuck=0;
            }
            return false;
        }

        bool DungeonReachRooms(DungeonLayout plan,Transform root)
        {
            string tag=DungeonProofTag;
            int n=0;foreach(var room in plan.Rooms)n++;
            if(n<2 || plan.Goal<=0 || plan.Goal>=n)return false;
            var adjacency=new List<int>[n];for(int i=0;i<n;i++)adjacency[i]=new List<int>();
            var gates=Array.FindAll(root.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.DungeonDoor);
            var tested=new HashSet<Door>();int opened=0,steps=0,gateLinks=0;
            bool edges=true,closedBlocked=false;
            Vector3 Center(int room)=>root.TransformPoint(plan.Rooms[room].Position)+Vector3.up*.13f;
            foreach(var edge in plan.Links)
            {
                if(edge.A<0 || edge.B<0 || edge.A>=n || edge.B>=n || edge.A==edge.B){edges=false;continue;}
                adjacency[edge.A].Add(edge.B);adjacency[edge.B].Add(edge.A);
                var a=Center(edge.A);var b=Center(edge.B);
                var mid=(a+b)*.5f;
                if(edge.Door)
                {
                    gateLinks++;
                    var gate=Array.Find(gates,d=>d.Door!=null && FlatDistance(d.transform.position,mid)<2.45f);
                    if(gate==null || !tested.Add(gate.Door)){edges=false;continue;}
                    if(!closedBlocked && !gate.Door.Open)
                    {
                        Teleport(a,0);controller.Move(Vector3.down*.23f);
                        closedBlocked=!DungeonWalkTo(b);
                    }
                    if(!gate.Door.Open && DungeonProbeAround(gate,out var stand) && DungeonUse(gate,stand) && gate.Door.Open)opened++;
                    for(int i=0;i<40;i++)gate.Door.Tick(.025f);
                    Physics.SyncTransforms();
                }
                Teleport(a,0);controller.Move(Vector3.down*.23f);
                bool outward=DungeonWalkTo(b);
                bool returning=outward && DungeonWalkTo(a);
                if(outward && returning)steps++;else edges=false;
            }
            var parent=new int[n];for(int i=0;i<n;i++)parent[i]=-1;
            var queue=new Queue<int>();queue.Enqueue(0);parent[0]=0;
            int reached=0,branch=0;
            while(queue.Count>0)
            {
                int i=queue.Dequeue();reached++;
                if(adjacency[i].Count>2)branch++;
                foreach(int j in adjacency[i])if(parent[j]<0){parent[j]=i;queue.Enqueue(j);}
            }
            Check(reached==n && n>=6 && steps>=n-1 && branch>0,tag+"the generated rooms form a connected branched network");
            Check(opened==gateLinks && (gateLinks==0 || closedBlocked),
                tag+"lowered doors block the character controller and each gate can be opened through a real E-rayed button");
            bool walkedGoal=false;
            if(reached==n)
            {
                var route=new Stack<int>();int p=plan.Goal;
                while(p!=0){route.Push(p);p=parent[p];}
                Teleport(interior.Entrance,interior.Facing);controller.Move(Vector3.down*.23f);
                walkedGoal=DungeonWalkTo(Center(0));
                while(route.Count>0 && walkedGoal)walkedGoal=DungeonWalkTo(Center(route.Pop()));
            }
            Debug.Log($"Sector 17 dungeon topology: rooms={n}; reached={reached}; branches={branch}; physically crossed both ways={steps}; opened gates={opened}/{gateLinks}");
            Check(edges && walkedGoal,tag+"the player walks from arrival to the generated deepest room using real collidable corridors, with no noclip");
            return edges && walkedGoal;
        }

        static float FlatDistance(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));

        bool DungeonEnterLab(bool expectHatch)
        {
            var approach=world.Nearest(world.Base,SiteKind.Laboratory);
            world.LoadAround(approach,true);Physics.SyncTransforms();
            var entrance=Array.Find(generated.GetComponentsInChildren<Interaction>(),a=>a.Kind==ActionKind.Enter && 
                a.Variant==(int)SiteKind.Laboratory && a.Code!="retail");
            if(!TestLabEntry(entrance))return false;
            var live=interior.Structure.GetComponentsInChildren<Interaction>();
            bool oldCameras=Array.Exists(live,i=>i.Kind==ActionKind.Camera);
            bool originalAccess=Array.Exists(live,i=>i.Kind==ActionKind.LowerLevel);
            var hatch=Array.Find(live,i=>i.Kind==ActionKind.DungeonEnter && i.Key!=null && i.Key.EndsWith("/service",StringComparison.Ordinal));
            bool pass=oldCameras && originalAccess && ((hatch!=null)==expectHatch);
            if(expectHatch && hatch!=null)
            {
                var lab=interior;
                if(DungeonProbeAround(hatch,out var labFeet) && DungeonUse(hatch,labFeet) && location==Location.Dungeon)
                {
                    var r=ActiveDungeonRoot();
                    var exit=r?Array.Find(r.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Exit):null;
                    pass &= DungeonProbeAround(exit,out var exitFeet) && DungeonUse(exit,exitFeet) &&
                        location==Location.Laboratory && interior==lab && Vector3.Distance(PlayerPosition,labFeet)<.48f;
                    if(location==Location.Dungeon)Leave();
                }
                else pass=false;
            }
            if(location==Location.Laboratory)TestLabExit();
            return pass && location==Location.Zone;
        }

        IEnumerator VerifyDungeons()
        {
            string tag=DungeonProofTag;
            const int seedA=931643,seedB=931649,legacySeed=931655;
            int restoredSeed=state.seed,layoutFlag=verifyWorldLayoutVersion;
            bool retained=SaveDisk.Write(state);
            try
            {
                verifyWorldLayoutVersion=1;
                Begin(seedA,AntiMemory,newWorld:true,respawn:true);
                if(world.WorldLayoutVersion!=1 || world.UrbanPlan==null)
                {Check(false,tag+"fresh map enables independent dungeon generation");yield break;}
                var cities=new HashSet<int>();int hatches=0;
                foreach(var lot in world.UrbanPlan.Buildings)if(lot.Dungeon){cities.Add(lot.City);hatches++;}
                bool hit=DungeonFindUrban(out var outsideAction,out var outsideFeet,out var block);
                Check(cities.Count==3 && hatches>=6 && hit,tag+"seeded cities contain real streamed hatches with reachable E prompts");
                if(!hit)yield break;
                string dungeonKey=outsideAction.Key;
                Vector3 hatchPosition=outsideAction.transform.position;
                bool entered=DungeonUse(outsideAction,outsideFeet) && location==Location.Dungeon && interior?.DungeonPlan!=null;
                var r=ActiveDungeonRoot();
                Check(entered && r,tag+"production ray and E descend into a real generated underground level");
                if(!entered || !r)yield break;
                var plan=interior.DungeonPlan;
                string topology=DungeonTopology(plan),materials=DungeonAppearance(r,false),full=DungeonAppearance(r,true);
                DungeonReachRooms(plan,r);
                var caches=Array.FindAll(r.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Supply &&
                    i.Key.StartsWith(dungeonKey+"/dungeon-cache/",StringComparison.Ordinal) && Supplies.Slot(i.Item)>=0);
                var deepest=Array.Find(caches,i=>i.Key.EndsWith("/"+plan.Goal,StringComparison.Ordinal));
                Check(deepest!=null && r.GetComponentsInChildren<MeshRenderer>().Length>plan.Rooms.Count*8 &&
                    r.GetComponentsInChildren<Light>().Length>=plan.Rooms.Count,tag+"rooms have real lit, rendered props and a stocked cache at the goal");
                if(!DungeonProbeAround(deepest,out var cacheFeet)){Check(false,tag+"deep cache accepts an E-ray");yield break;}
                noticeUntil=0;UpdateAmbience();
                yield return CaptureFrame("sketch-procedural-dungeon");
                int item=Supplies.Slot(deepest.Item),stock=state.pack[item];
                string lootKey=deepest.Key;
                bool took=DungeonUse(deepest,cacheFeet);
                bool manual=panel==Panel.Inventory && activeHouseCrate?.key==lootKey && state.pack[item]==stock;
                int moved=TakeHouseStack(0);
                Open(null);
                int after=state.pack[item];
                bool empty=DungeonUse(deepest,cacheFeet) && activeHouseCrate?.key==lootKey && TakeHouseStack(0)==0;
                Open(null);
                Check(took && manual && empty && moved>0 && after>stock && state.pack[item]==after && collected.Contains(lootKey),
                    tag+"the real lit cache awards loot once; repeating E never duplicates it");
                bool exited=DungeonExit(outsideFeet);
                Check(exited,tag+"the interior exit's E prompt returns to the exact original exterior hatch position");
                if(!exited){if(Indoor)Leave();yield break;}
                Dispatch();
                bool saved=SaveDisk.Read(seedA)?.found.Contains(lootKey)==true;
                Begin(seedA,-1,respawn:true);
                world.LoadAround(block,true);Physics.SyncTransforms();
                var again=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.DungeonEnter && i.Key==dungeonKey);
                bool rebuilt=again && Vector3.Distance(again.transform.position,hatchPosition)<.035f && DungeonUse(again,outsideFeet) &&
                    location==Location.Dungeon && interior?.DungeonPlan!=null;
                var fresh=ActiveDungeonRoot();
                Check(saved && rebuilt && DungeonTopology(interior.DungeonPlan)==topology && DungeonAppearance(fresh,true)==full,
                    tag+"same-seed Continue exactly rebuilds the entrance, room graph, geometry and materials");
                if(!rebuilt || !fresh)yield break;
                var spent=Array.Find(fresh.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Supply && i.Key==lootKey);
                if(DungeonProbeAround(spent,out var spentFeet))DungeonUse(spent,spentFeet);
                bool depleted=activeHouseCrate?.key==lootKey && TakeHouseStack(0)==0;
                Open(null);
                Check(depleted && collected.Contains(lootKey) && state.pack[item]==after,tag+"spent cache remains depleted after an actual checkpoint roundtrip");
                if(!DungeonExit(outsideFeet) && Indoor)Leave();
                Check(DungeonEnterLab(true),tag+"a new laboratory retains its story gates and adds a real optional annex with correct nested return");
                Begin(seedB,AntiMemory,newWorld:true,respawn:true);
                bool other=DungeonFindUrban(out var second,out var nextFeet,out _) && DungeonUse(second,nextFeet) &&
                    location==Location.Dungeon && interior?.DungeonPlan!=null;
                Check(other && DungeonTopology(interior.DungeonPlan)!=topology && DungeonAppearance(ActiveDungeonRoot(),false)!=materials,
                    tag+"another seed changes the real room links and rendered props/markers within the same cellar theme");
                if(other)Leave();

                verifyWorldLayoutVersion=0;
                Begin(legacySeed,AntiMemory,newWorld:true,respawn:true);
                var priorLaboratory=world.Nearest(world.Base,SiteKind.Laboratory);
                bool historical=SaveDisk.Write(state);
                verifyWorldLayoutVersion=1;
                Begin(legacySeed,-1,respawn:true);
                bool noHatches=true;
                foreach(var lot in world.UrbanPlan.Buildings)noHatches &= !lot.Dungeon;
                Check(historical && world.WorldLayoutVersion==0 && noHatches &&
                    Vector3.Distance(world.Nearest(world.Base,SiteKind.Laboratory),priorLaboratory)<.001f && DungeonEnterLab(false),
                    tag+"an older checkpoint keeps its original site position and story interior without new entrances");
            }
            finally
            {
                verifyWorldLayoutVersion=layoutFlag;
                if(retained)Begin(restoredSeed,-1,respawn:true);
            }
        }
    }
}
