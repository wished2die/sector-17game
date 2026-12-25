using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyBranchBuildings()
        {
            var types=new[]{UrbanBuildingKind.RowHouse,UrbanBuildingKind.Apartment,UrbanBuildingKind.PanelTower,
                UrbanBuildingKind.Office,UrbanBuildingKind.Workshop,UrbanBuildingKind.School,
                UrbanBuildingKind.Service,UrbanBuildingKind.Clinic,UrbanBuildingKind.Retail,UrbanBuildingKind.Garage};
            var fixture=IndustrialArt.Group(null,"V6 door and room QA",PlayerPosition+Vector3.up*260);
            float oldScale=Time.timeScale;Time.timeScale=1;bool doorTested=false;
            try{
                for(int i=0;i<types.Length;i++){
                    var host=IndustrialArt.Group(fixture,"Fixture "+types[i],Vector3.zero);
                    try{
                        var lot=new UrbanLot{Id=700000+i,Kind=types[i],Size=new Vector2(16.2f,16.0f),
                            Floors=i==2?7:i==1?4:i==3||i==5||i==7?3:2,Style=781433+i*923,Crate=true};
                        var result=BranchBuildingMaterialization.Build(host,lot,art);
                        Physics.SyncTransforms();
                        var colliders=result.Root.GetComponentsInChildren<Collider>();
                        // Existing release's real physics stair/landing/roof tests, not a second simplified implementation.
                        RadtownSystemCheck.WalkRoute((ok,msg)=>Check(ok,"V6 "+types[i]+": "+msg),
                            result,result.Root,colliders,types[i].ToString());
                        bool sizes=result.Doorways.Count>=3;
                        bool portals=true;
                        foreach(var p in result.Doorways){
                            sizes&=Mathf.Abs(p.Width-1.2f)<.005f&&Mathf.Abs(p.Height-2.2f)<.005f;
                            var q=result.Root.TransformPoint(p.Position);
                            var normal=result.Root.TransformDirection(Quaternion.Euler(0,p.Yaw,0)*Vector3.forward);
                            // Three samples across doorway width at head and waist height.
                            var side=Vector3.Cross(Vector3.up,normal);
                            for(int x=-1;x<=1;x++)for(int y=0;y<2;y++){
                                var ray=new Ray(q+side*(x*.43f)+Vector3.up*(y==0?.85f:1.75f)-normal*.32f,normal);
                                foreach(var c in colliders)if(c&&c.Raycast(ray,out _,.64f)){portals=false;break;}
                            }
                        }
                        Check(sizes&&portals,"V6 "+types[i]+": measured 1.2×2.2 door openings and six clear probes per portal");
                        var sockets=BranchBuildingMaterialization.LootSelection(result);
                        var ids=new HashSet<string>();
                        foreach(var socket in sockets)ids.Add(socket.Id);
                        Check(sockets.Count>=1&&sockets.Count<=3&&ids.Count==sockets.Count,"V6 "+types[i]+": distinct reachable floor loot sockets");
                        string prefix="qa/v6/"+i;
                        var doors=BranchBuildingMaterialization.AttachDoors(result,this,prefix,art,types[i]);
                        Check(doors.Count==result.Doorways.Count,"V6 "+types[i]+": all measured room/entrance/roof openings receive a real solid door leaf");
                        if(!doorTested&&doors.Count>0){
                            doorTested=true;var d=doors[0];var portal=result.Doorways[0];var key=prefix+"/"+portal.Id;
                            var origin=result.Root.TransformPoint(portal.Position);
                            var normal=result.Root.TransformDirection(Quaternion.Euler(0,portal.Yaw,0)*Vector3.forward);
                            Collider c=d.Solid;
                            Physics.SyncTransforms();
                            bool Closed()=>c.Raycast(new Ray(origin+Vector3.up*1.1f-normal*.55f,normal),out _,1.1f);
                            Interaction AtLeaf(float side){
                                // Aim the real gameplay interaction ray at the actual solid leaf;
                                // restore camera immediately, so no remote terrain/GPU work is requested.
                                var p=eye.transform.position;var r=eye.transform.rotation;
                                try{
                                    Vector3 n=d.transform.forward*side;
                                    eye.transform.position=c.bounds.center+n*.74f;
                                    eye.transform.rotation=Quaternion.LookRotation(-n);
                                    Physics.SyncTransforms();
                                    var action=FindInteraction(false);
                                    if(action&&action.Kind==ActionKind.UrbanDoor)Activate(action);
                                    return action;
                                }finally{eye.transform.SetPositionAndRotation(p,r);}
                            }
                            Check(Closed(),"V6 real closed leaf blocks the doorway");
                            Interaction actionOpen=AtLeaf(1);
                            Check(actionOpen&&actionOpen.Key==key&&d.IsMoving,"V6 real F interaction reaches the leaf from its front and dispatches open");
                            float deadline=Time.unscaledTime+3;
                            while(d.IsMoving&&Time.unscaledTime<deadline)yield return null;
                            Physics.SyncTransforms();
                            Check(!d.IsMoving&&!Closed()&&Mathf.Abs(BranchDoorAngle(key))>90,
                                "V6 fully open door physically clears its centre and stores the signed open angle");
                            Interaction actionClose=AtLeaf(-1);
                            Check(actionClose&&actionClose.Key==key&&d.IsMoving,"V6 real F interaction reaches the reverse side and dispatches close");
                            deadline=Time.unscaledTime+3;
                            while(d.IsMoving&&Time.unscaledTime<deadline)yield return null;
                            Physics.SyncTransforms();
                            Check(!d.IsMoving&&Closed()&&BranchDoorAngle(key)==0,"V6 fully closed door restores collision and removes open-state key");
                        }
                    }finally{host.gameObject.SetActive(false);Destroy(host.gameObject);}
                    yield return null;
                }
            }finally{Time.timeScale=oldScale;Destroy(fixture.gameObject);}
        }
    }
}
