using UnityEngine;

namespace Sector17
{
    // One binding per original WorldKit prefab. Fix15WorldKitImport owns
    // materials, native LODs, axis conversion and all physical colliders.
    internal sealed class FieldKit
    {
        internal enum Piece { Station, Workshop, Tower, Fence, Crate, Barrier, Mouth, Tunnel }
        static readonly string[] Names={"AbandonedStation","MaintenanceWorkshop","WatchTower",
            "WoodFence","SupplyCrate","ConcreteBarrier","CaveEntrance","CaveTunnel"};
        static FieldKit current;
        static bool checkedSources;
        readonly GameObject[] models=new GameObject[Names.Length];
        float entryYaw;
        internal GameObject UtilityPole {get;private set;}

        internal static FieldKit Active {
            get {
                if(checkedSources)return current;
                checkedSources=true;
                var kit=new FieldKit();
                for(int i=0;i<Names.Length;i++){
                    var model=Resources.Load<GameObject>("Sector17/FIX15/WorldKit/S17_"+Names[i]);
                    if(!model || !model.GetComponent<LODGroup>() || !model.GetComponentInChildren<Collider>(true)){
                        Debug.LogError("Missing or incomplete FIX15 WorldKit import: "+Names[i]);
                        return null;
                    }
                    kit.models[i]=model;
                }
                // Identify the wider front of the asymmetric R2 portal in native
                // prefab space. Both ends of the passage must face outwards.
                var mouth=kit.models[(int)Piece.Mouth];
                var low=mouth.GetComponentInChildren<MeshCollider>(true);
                if(!low||!low.sharedMesh||!low.sharedMesh.isReadable){
                    Debug.LogError("FIX15 entrance needs the readable authored LOD1 collider");
                    return null;
                }
                var toRoot=mouth.transform.worldToLocalMatrix*low.transform.localToWorldMatrix;
                float width=0;
                foreach(var vertex in low.sharedMesh.vertices){
                    var q=toRoot.MultiplyPoint3x4(vertex);
                    if(Mathf.Abs(q.z)<2.47f||Mathf.Abs(q.x)<=width)continue;
                    width=Mathf.Abs(q.x);kit.entryYaw=q.z>0?0:180;
                }
                if(width<3.6f){Debug.LogError("Unexpected portal dimensions or axis conversion");return null;}
                // Optional separate Blender import. A missing pole must not suppress the
                // eight verified structures or introduce placeholder geometry.
                var pole=Resources.Load<GameObject>("Sector17/FIX15/WorldKit/S17_UtilityPole");
                if(pole&&pole.GetComponent<LODGroup>()&&pole.GetComponentInChildren<Collider>(true))kit.UtilityPole=pole;
                return current=kit;
            }
        }

        internal Transform Place(Transform parent,Piece piece,Vector3 position,float yaw)
        {
            var model=Object.Instantiate(models[(int)piece],parent,false);
            var pivot=model.transform;
            pivot.localPosition=position;
            pivot.localRotation=Quaternion.Euler(0,yaw+(piece==Piece.Mouth?entryYaw:0),0);
            var group=model.GetComponent<LODGroup>();
            group.fadeMode=LODFadeMode.CrossFade;group.animateCrossFading=true;
            // Keep a visible last LOD while a loaded obstacle still blocks movement.
            var levels=group.GetLODs();
            levels[levels.Length-1].screenRelativeTransitionHeight=.002f;
            group.SetLODs(levels);
            return pivot;
        }
    }
}