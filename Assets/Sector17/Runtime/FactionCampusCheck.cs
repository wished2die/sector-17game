using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Called only by the disposable faction verification player; inspect the actual streamed meshes,
        // door colliders, anchoring and saved site identities, not the planning tables in isolation.
        // Test actual streamed surfaces/physics, not merely the planned dimensions.
        bool VerifyOutpostFabric(Transform central,Vector2 hq,int owner,out bool gates,out bool activity){
            var shift=central.GetComponentInChildren<OutpostShift>(false);
            gates=activity=false;if(!world.HasOutpost(owner)||!shift)return false;
            var shell=shift.GetComponent<MeshRenderer>();var skin=shift.GetComponent<MeshFilter>();
            if(!shell||!skin||!skin.sharedMesh)return false;
            var h=ZoneWorld.OutpostHalf;var a=shift.transform;
            bool surface=shell.bounds.size.x>=224&&shell.bounds.size.z>=176&&shell.bounds.size.y>=11;
            // Unique upward vertices of the real continuous apron span all 28x22 asphalt tiles.
            int tileCount=0;var mesh=skin.sharedMesh;
            var verts=mesh.vertices;var indices=mesh.triangles;
            for(int j=0;j+5<indices.Length;j+=6){
                var p0=verts[indices[j]];var p1=verts[indices[j+1]];var p2=verts[indices[j+2]];
                if(Mathf.Abs(p0.y-.012f)<.001f&&Mathf.Abs(p1.y-p0.y)<.001f&&Mathf.Abs(p2.y-p0.y)<.001f&&
                   Mathf.Abs(Vector3.Cross(p1-p0,p2-p0).y-64)<.1f)tileCount++;
            }
            surface&=tileCount==616;
            float floor=world.Height(hq.x,hq.y);
            foreach(float x in new[]{-98f,0f,98f})foreach(float z in new[]{-75f,0f,75f})
                surface&=Mathf.Abs(world.Height(hq.x+x,hq.y+z)-floor)<.05f;
            gates=true;
            foreach(int s in new[]{-1,1})foreach(bool end in new[]{false,true}){
                Vector3 normal=end?Vector3.right*s:Vector3.forward*s,tangent=end?Vector3.forward:Vector3.right;
                var gate=end?new Vector3(s*h.x,0,0):new Vector3(35,0,s*h.y);
                bool cast(Vector3 point,float y,float radius){
                    var at=a.TransformPoint(point+Vector3.up*y+normal*3.1f);
                    foreach(var hit in Physics.SphereCastAll(at,radius,-normal,6.2f,1<<8,QueryTriggerInteraction.Ignore))
                        if(hit.transform.IsChildOf(a))return true;
                    return false;
                }
                var gps=hq+new Vector2(gate.x,gate.z);var n=new Vector2(normal.x,normal.z);var t=new Vector2(tangent.x,tangent.z);
                gates&=!cast(gate,1.3f,.43f)&&!cast(gate+tangent*4,2.4f,.55f)&&!cast(gate-tangent*4,2.4f,.55f)&&
                    cast(gate+tangent*18,8,.35f)&&!world.FactionStepAllowed(gps+t*18)&&world.FactionStepAllowed(gps)&&
                    world.TryFactionGateOrCrossing(gps+t*18+n*2.7f,gps-n*18,out var entry,out var exit)&&
                    Vector2.Distance((entry+exit)*.5f,gps)<.5f;
            }
            if(shift.Trolley&&shift.Porter&&shift.Resident&&shift.Load&&shift.Fan){
                shift.Pose(1);var start=shift.Trolley.localPosition;var feet=shift.Porter.localPosition;var lift=shift.Load.localPosition;
                shift.Pose(9);activity=Vector3.Distance(start,shift.Trolley.localPosition)>10&&Vector3.Distance(feet,shift.Porter.localPosition)>2&&
                    Mathf.Abs(lift.y-shift.Load.localPosition.y)>.3f;
                shift.Pose(Time.time+shift.Offset);
            }
            return surface;
        }

        void VerifyFactionCampus()
        {
            const string proof="Faction campus: ";
            var war=state?.factionWar;
            if(war?.bases==null||war.bases.Length!=4||world==null){Check(false,proof+"expected four HQs in the disposable expedition");return;}
            var old=PlayerPosition;float oldYaw=yaw;bool draw=factionFieldVisible;
            bool compatibility=true;var copy=JsonUtility.FromJson<FactionWarSave>(JsonUtility.ToJson(war));
            foreach(int layout in new[]{1,2}){
                copy.version=layout;using(var mem=new System.IO.MemoryStream())using(var writer=new System.IO.BinaryWriter(mem,System.Text.Encoding.UTF8,true)){
                    LanSession.FactionWire.Write(writer,copy);writer.Flush();mem.Position=0;
                    using(var reader=new System.IO.BinaryReader(mem,System.Text.Encoding.UTF8,true)){var decoded=LanSession.FactionWire.Read(reader);
                        compatibility&=decoded.version==layout&&FactionWar.Valid(decoded,war.seed)&&decoded.bases[0].position==war.bases[0].position&&mem.Position==mem.Length;}
                }
            }
            Check(compatibility,proof+"v1 and v2 faction save layouts round-trip over the existing LAN payload and retain their HQ identity");
            bool estate=true,physics=true,identity=true,scale=true,paving=true,gates=true,shift=true,lofts=true;var signatures=new HashSet<string>();
            try{
                foreach(var b in war.bases){
                    var hq=FactionFloor(b.position);
                    world.LoadAround(hq,true);Teleport(hq+Vector3.up*.20f,0);RefreshFactionViews(true,0);Physics.SyncTransforms();
                    var root=factionBases[b.id];if(!root){estate=paving=gates=shift=lofts=false;continue;}
                    paving&=VerifyOutpostFabric(root,b.position,b.id,out var open,out var busy);gates&=open;shift&=busy;
                    var wings=root.GetComponentsInChildren<CampusWing>(false);
                    var c0=world.Coordinate(hq-new Vector3(122,0,98));var c1=world.Coordinate(hq+new Vector3(122,0,98));
                    for(int zz=c0.y;zz<=c1.y;zz++)for(int xx=c0.x;xx<=c1.x;xx++)
                        if(world.TryWildernessRuin(new Vector2Int(xx,zz),out var ruin))
                            paving&=Mathf.Abs(ruin.Center.x-b.position.x)>=112+ruin.Radius||Mathf.Abs(ruin.Center.y-b.position.y)>=88+ruin.Radius;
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
                        bool gallery=false,ramp=false;
                        foreach(var hit in Physics.RaycastAll(tr.TransformPoint(new Vector3(0,4.7f,-wing.Depth*.345f)),Vector3.down,2,1<<8,QueryTriggerInteraction.Ignore))
                            if(hit.transform.IsChildOf(tr)&&hit.normal.y>.9f)gallery=true;
                        foreach(var hit in Physics.RaycastAll(tr.TransformPoint(new Vector3(-wing.Width*.29f,3.8f,-wing.Depth*.215f+5.8f)),Vector3.down,3,1<<8,QueryTriggerInteraction.Ignore))
                            if(hit.transform.IsChildOf(tr)&&hit.normal.y>.78f&&hit.normal.y<.995f)ramp=true;
                        lofts&=gallery&&ramp;
                    }
                    signatures.Add(signature);scale&=wings.Length==6&&bounds.size.x>=180&&floorSpace>=9000&&top>=25;
                    Debug.Log(proof+b.creator+" buildings="+wings.Length+" bounds="+bounds.size+" ground floor area="+floorSpace+" m2, max height="+top);
                }
                Check(estate&&signatures.Count==4,proof+"all four streamed campuses have at least four individual enterable, faction-specific building meshes and their own service roads");
                Check(scale,proof+"all four compounds span at least 180 m with over 9000 square metres of building floors and a 25 m skyline");
                Check(physics,proof+"built floors match their terraces; standing doorways are unobstructed and shell floors and rear walls collide");
                Check(paving&&war.version==2,proof+"four real continuous 224 x 176 m asphalt estates share level ground, excluding old save geometry");
                Check(gates,proof+"all sixteen gate lanes pass player-width physics casts, adjacent tall wall panels block, and squads can route through the opening");
                Check(shift,proof+"all four outposts have animated cargo trolleys, lifting freight and staff moving across the yard");
                Check(lofts,proof+"all twenty-four buildings have a solid upper gallery and a walkable connecting ramp");
                Check(identity,proof+"each original HQ centre, central gate and RT arrival neighbourhood remains in place");
            }finally{
                world.LoadAround(old,true);Teleport(old,oldYaw);RefreshFactionViews(draw,0);Physics.SyncTransforms();
            }
        }
    }
}
