using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    /// <summary>A standardized, genuinely traversable room aperture registered by the module builder.
    /// Position is at floor level in building-local metres; the slab itself stays on either side.</summary>
    public readonly struct RadtownDoorway
    {
        public readonly Vector3 Position;
        public readonly float Yaw,Width,Height;
        public readonly string Id;
        internal RadtownDoorway(Vector3 p,float yaw,float w,float h,string id){Position=p;Yaw=yaw;Width=w;Height=h;Id=id;}
    }

    /// <summary>Detailed bevelled door leaf, pressed panels and handles in one shared UV-mapped mesh.
    /// No primitive renderer, per-door material instance or per-frame allocation.</summary>
    internal static class BranchDoorMesh
    {
        static Mesh mesh;
        const float W=1.13f,H=2.16f,Depth=.058f;
        internal const float LeafW=W,LeafH=H,LeafDepth=Depth;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){if(mesh)Object.Destroy(mesh);mesh=null;}
        internal static Mesh Shared
        {
            get {
                if(mesh)return mesh;
                var verts=new List<Vector3>(640);
                var uv=new List<Vector2>(640);
                var tris=new[]{new List<int>(1200),new List<int>(480)};
                void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat){
                    int n=verts.Count;verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
                    // World-scale local projections prevent a texture squeezed across bevels.
                    var nrm=Vector3.Cross(b-a,c-a);
                    Vector2 UV(Vector3 p)=>Mathf.Abs(nrm.z)>=Mathf.Abs(nrm.x)&&Mathf.Abs(nrm.z)>=Mathf.Abs(nrm.y)?
                        new Vector2(p.x,p.y):Mathf.Abs(nrm.x)>=Mathf.Abs(nrm.y)?new Vector2(p.z,p.y):new Vector2(p.x,p.z);
                    uv.Add(UV(a));uv.Add(UV(b));uv.Add(UV(c));uv.Add(UV(d));
                    tris[mat].Add(n);tris[mat].Add(n+1);tris[mat].Add(n+2);tris[mat].Add(n);tris[mat].Add(n+2);tris[mat].Add(n+3);
                }
                // Extrude an octagonal bevel in XZ over the panel height. Ends capped by
                // two eight-sided fans; trim strips and handle fittings use the same topology.
                void Profile(float x0,float x1,float y0,float y1,float z0,float z1,float bevel,int mat){
                    bevel=Mathf.Min(bevel,Mathf.Min((x1-x0)*.24f,(z1-z0)*.24f));
                    var outline=new[]{new Vector2(x0+bevel,z0),new Vector2(x0,z0+bevel),new Vector2(x0,z1-bevel),new Vector2(x0+bevel,z1),
                        new Vector2(x1-bevel,z1),new Vector2(x1,z1-bevel),new Vector2(x1,z0+bevel),new Vector2(x1-bevel,z0)};
                    Vector3 P(int i,float y)=>new Vector3(outline[i].x,y,outline[i].y);
                    var center=new Vector3((x0+x1)*.5f,y0,(z0+z1)*.5f);
                    for(int i=0;i<8;i++){
                        int j=(i+1)%8;Quad(P(i,y0),P(j,y0),P(j,y1),P(i,y1),mat);
                        // A four-vertex triangle fan wedge avoids degenerate faces.
                        if(i%2==0){
                            int k=(i+2)%8;
                            Quad(center,P(k,y0),P(j,y0),P(i,y0),mat);
                            Quad(center+Vector3.up*(y1-y0),P(i,y1),P(j,y1),P(k,y1),mat);
                        }
                    }
                }
                // Recessed centre of the pressed sheet, thicker folded perimeter ribs.
                Profile(.012f,W-.012f,.012f,H-.012f,-.020f,.020f,.012f,0);
                Profile(0,.098f,0,H,-Depth*.5f,Depth*.5f,.012f,0);
                Profile(W-.098f,W,0,H,-Depth*.5f,Depth*.5f,.012f,0);
                Profile(.092f,W-.092f,0,.112f,-Depth*.5f,Depth*.5f,.012f,0);
                Profile(.092f,W-.092f,H-.112f,H,-Depth*.5f,Depth*.5f,.012f,0);
                Profile(.092f,W-.092f,.96f,1.05f,-Depth*.5f,Depth*.5f,.009f,0);
                for(int sign=-1;sign<=1;sign+=2){
                    float z=sign*.037f;
                    Profile(W-.215f,W-.105f,1.00f,1.22f,z-.012f,z+.012f,.007f,1);
                    float handleZ=sign*.076f;
                    Profile(W-.215f,W-.105f,1.090f,1.135f,Mathf.Min(z,handleZ),Mathf.Max(z,handleZ),.007f,1);
                    Profile(W-.295f,W-.123f,1.09f,1.135f,handleZ-.011f,handleZ+.011f,.006f,1);
                }
                for(int i=0;i<3;i++)Profile(-.009f,.038f,.24f+i*.79f,.34f+i*.79f,-.039f,.039f,.009f,1);
                mesh=new Mesh{name="V6 shared bevelled survival door leaf"};
                mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.subMeshCount=2;mesh.SetTriangles(tris[0],0);mesh.SetTriangles(tris[1],1);
                mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();mesh.UploadMeshData(false);
                return mesh;
            }
        }
    }

    /// <summary>A real solid hinged leaf and two-sided F interaction. Only moving leaves tick.
    /// A bounded sweep rejects occupied motion; nearby dynamic bodies are never crushed by it.</summary>
    internal sealed class BranchDoorLeaf : MonoBehaviour
    {
        readonly Collider[] blockers=new Collider[20];
        SectorGame game;
        Interaction action;
        BoxCollider solid;
        Quaternion closed;
        bool wood,moving;
        float angle,target;
        string key;
        internal bool IsMoving=>moving;
        internal float Angle=>angle;
        internal BoxCollider Solid=>solid;

        internal static BranchDoorLeaf Create(Transform root,RadtownDoorway door,SectorGame game,string key,Material finish,Material hardware,bool wooden)
        {
            var node=IndustrialArt.Group(root,"rt_leaf_"+door.Id,door.Position);
            var turn=Quaternion.Euler(0,door.Yaw,0);
            node.localRotation=turn;node.localPosition+=turn*new Vector3(-BranchDoorMesh.LeafW*.5f,.02f,0);
            node.gameObject.layer=8;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=BranchDoorMesh.Shared;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{finish,hardware};
            var c=node.gameObject.AddComponent<BoxCollider>();
            c.center=new Vector3(BranchDoorMesh.LeafW*.5f,BranchDoorMesh.LeafH*.5f,0);
            c.size=new Vector3(BranchDoorMesh.LeafW,BranchDoorMesh.LeafH,BranchDoorMesh.LeafDepth);
            var action=node.gameObject.AddComponent<Interaction>();
            action.Kind=ActionKind.UrbanDoor;action.Key=key;
            var leaf=node.gameObject.AddComponent<BranchDoorLeaf>();
            leaf.game=game;leaf.action=action;leaf.solid=c;leaf.closed=turn;leaf.key=key;leaf.wood=wooden;
            leaf.angle=leaf.target=game.BranchDoorAngle(key);
            leaf.ApplyAngle();leaf.Label();leaf.enabled=false;game.RegisterBranchDoor(key,leaf);
            return leaf;
        }
        void OnDestroy(){if(game)game.UnregisterBranchDoor(key,this);}
        internal void ApplyAuthorityAngle(float value,bool live){
            if(live&&Mathf.Abs(angle-value)>45)RustDoorAudio.Transition(transform,Mathf.Abs(value)>45,wood);
            angle=target=value;moving=false;ApplyAngle();Label();enabled=false;
        }
        void ApplyAngle(){transform.localRotation=closed*Quaternion.Euler(0,angle,0);}
        void Label(){if(action)action.Label=Mathf.Abs(angle)>45?"Закрыть дверь":"Открыть дверь";}
        bool Occupied(float prospective){
            var rot=transform.parent.rotation*closed*Quaternion.Euler(0,prospective,0);
            var pos=transform.position+rot*solid.center;
            // Expand only enough to protect dynamic bodies from the edge and handle.
            int n=Physics.OverlapBoxNonAlloc(pos,solid.size*.5f+new Vector3(.02f,.01f,.025f),blockers,rot,~0,QueryTriggerInteraction.Ignore);
            if(n>=blockers.Length||game.BranchDoorRemoteOccupied(pos,rot,solid.size*.5f+new Vector3(.02f,.01f,.025f)))return true;
            for(int i=0;i<n;i++){
                var c=blockers[i];if(!c||c==solid)continue;
                if(c is CharacterController || c.attachedRigidbody || c.GetComponentInParent<Creature>())return true;
            }
            return false;
        }
        bool ClearSweep(float end){
            int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(end-angle)/13));
            for(int i=1;i<=steps;i++)if(Occupied(Mathf.Lerp(angle,end,i/(float)steps)))return false;
            return true;
        }
        internal bool Toggle(Vector3 player){
            if(moving||!solid||!gameObject.activeInHierarchy)return false;
            float next=0;
            if(Mathf.Abs(angle)<5){
                Vector3 local=Quaternion.Inverse(transform.parent.rotation*closed)*(player-transform.position);
                next=local.z>=0?94:-94; // open away from the requester first
                if(!ClearSweep(next)){next=-next;if(!ClearSweep(next))return false;}
            }else if(!ClearSweep(next))return false;
            target=next;moving=true;enabled=true;RustDoorAudio.Transition(transform,target!=0,wood);return true;
        }
        void Update(){
            if(!moving){enabled=false;return;}
            float next=Mathf.MoveTowards(angle,target,Time.deltaTime*175);
            if(Occupied(next))return; // retry safely; no collider is disabled.
            angle=next;ApplyAngle();
            if(Mathf.Abs(angle-target)>.01f)return;
            moving=false;Label();game.SetBranchDoorAngle(key,angle);enabled=false;
        }
    }

    internal sealed partial class SectorGame
    {
        internal float BranchDoorAngle(string key){
            if(LanActive&&!LanIsHost)return lan.UrbanDoorAngle(key);
            if(state?.openBranchDoors==null)return 0;
            foreach(string record in state.openBranchDoors){
                if(record==null||record.Length!=key.Length+1)continue;
                if(string.CompareOrdinal(record,1,key,0,key.Length)==0)return record[0]=='+'?94:record[0]=='-'?-94:0;
            }
            return 0;
        }
        internal void SetBranchDoorAngle(string key,float angle){
            if(LanActive&&!LanIsHost)return;
            if(state==null||state.worldLayoutVersion<SketchUrbanPlan.BranchLayout||string.IsNullOrEmpty(key)||key.Length>128)return;
            if(state.openBranchDoors==null)state.openBranchDoors=new List<string>();
            state.openBranchDoors.RemoveAll(r=>r!=null&&r.Length==key.Length+1&&string.CompareOrdinal(r,1,key,0,key.Length)==0);
            if(Mathf.Abs(angle)>45&&state.openBranchDoors.Count<16384)state.openBranchDoors.Add((angle>0?"+":"-")+key);
            if(LanIsHost)lan.PublishUrbanDoor(key,angle);
        }
        void ActivateBranchDoor(Interaction action){
            var door=action? action.GetComponent<BranchDoorLeaf>():null;
            if(!door||!door.gameObject.activeInHierarchy||Vector3.Distance(eye.transform.position,door.Solid.bounds.center)>3.75f)return;
            if(RouteBranchDoor(action,door))return;
            if(!door.Toggle(PlayerPosition))Notice("Отойдите от двери — проход занят");
        }
    }
}
