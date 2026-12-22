using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Called only by the disposable faction verification player; inspect the actual streamed meshes,
        // door colliders, anchoring and saved site identities, not the planning tables in isolation.
        void VerifyFactionCampus()
        {
            const string proof="Faction campus: ";
            var war=state?.factionWar;
            if(war?.bases==null||war.bases.Length!=4||world==null){Check(false,proof+"expected four HQs in the disposable expedition");return;}
            var old=PlayerPosition;float oldYaw=yaw;bool draw=factionFieldVisible;
            bool estate=true,physics=true,identity=true,scale=true;var signatures=new HashSet<string>();
            try{
                foreach(var b in war.bases){
                    var hq=FactionFloor(b.position);
                    world.LoadAround(hq,true);Teleport(hq+Vector3.up*.20f,0);RefreshFactionViews(true,0);Physics.SyncTransforms();
                    var root=factionBases[b.id];if(!root){estate=false;continue;}
                    var wings=root.GetComponentsInChildren<CampusWing>(false);
                    var plan=world.CampusAt(b.id);var rig=factionCamps[b.id];var wantedGate=FactionFloor(b.position)+Vector3.forward*9.85f;
                    identity&=rig&&rig.Entry&&Vector2.Distance(FlatPoint(root.position),b.position)<.2f&&
                        Vector2.Distance(FlatPoint(rig.Entry.position),FlatPoint(wantedGate))<4;
                    estate&=wings.Length>=4&&wings.Length<=6&&plan!=null&&wings.Length==plan.Count&&rig&&rig.StreetMesh&&rig.StreetMesh.vertexCount>48;
                    var bounds=new Bounds(root.position,Vector3.zero);float top=0,floorSpace=0;
                    var kinds=new HashSet<int>();string signature="";
                    foreach(var wing in wings){
                        var shell=wing.GetComponent<MeshRenderer>();var skin=wing.GetComponent<MeshFilter>();
                        if(!shell||!skin||!skin.sharedMesh){estate=false;continue;}
                        estate&=kinds.Add(wing.Kind)&&skin.sharedMesh.vertexCount>350;
                        signature+=skin.sharedMesh.vertexCount+",";bounds.Encapsulate(shell.bounds);top=Mathf.Max(top,shell.bounds.size.y);
                        floorSpace+=wing.Width*wing.Depth;
                        var pos=wing.transform.position;physics&=Mathf.Abs(pos.y-world.Height(pos.x,pos.z))<.2f;
                        // A standing player can enter through the front, encounters a floor and a solid back wall.
                        var tr=wing.transform;var forward=tr.forward;float z=wing.Depth*.5f;
                        var door=tr.TransformPoint(new Vector3(0,1.3f,z+3.1f));
                        var inner=tr.TransformPoint(new Vector3(0,.70f,z-1.6f));
                        bool blocked=false,hasFloor=false,hasBack=false;
                        foreach(var hit in Physics.SphereCastAll(door,.35f,-forward,5.25f,1<<8,QueryTriggerInteraction.Ignore))
                            if(hit.collider.transform.IsChildOf(tr))blocked=true;
                        foreach(var hit in Physics.RaycastAll(inner,Vector3.down,1.45f,1<<8,QueryTriggerInteraction.Ignore))
                            if(hit.collider.transform.IsChildOf(tr)&&hit.normal.y>.7f)hasFloor=true;
                        foreach(var hit in Physics.RaycastAll(tr.TransformPoint(new Vector3(0,1.35f,-z+2)), -forward,3.8f,1<<8,QueryTriggerInteraction.Ignore))
                            if(hit.collider.transform.IsChildOf(tr))hasBack=true;
                        physics&=!blocked&&hasFloor&&hasBack;
                    }
                    signatures.Add(signature);scale&=Mathf.Max(bounds.size.x,bounds.size.z)>=68&&floorSpace>=1800&&top>=12;
                    Debug.Log(proof+b.creator+" buildings="+wings.Length+" bounds="+bounds.size+" ground floor area="+floorSpace+" m2, max height="+top);
                }
                Check(estate&&signatures.Count==4,proof+"all four streamed campuses have at least four individual enterable, faction-specific building meshes and their own service roads");
                Check(scale,proof+"all four compounds span at least 68 m with over 1800 square metres of building floors and a 12 m skyline");
                Check(physics,proof+"built floors match their terraces; standing doorways are unobstructed and shell floors and rear walls collide");
                Check(identity,proof+"each original HQ centre, central gate and RT arrival neighbourhood remains in place");
            }finally{
                world.LoadAround(old,true);Teleport(old,oldYaw);RefreshFactionViews(draw,0);Physics.SyncTransforms();
            }
        }
    }
}
