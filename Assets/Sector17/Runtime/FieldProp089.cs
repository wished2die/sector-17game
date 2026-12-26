using System;
using UnityEngine;

namespace Sector17
{
    /// <summary>One opt-in, render-only resource per ordinary prop. No gameplay prefab or collision mesh is instantiated.</summary>
    public sealed class FieldProp089 : ScriptableObject
    {
        [Serializable] public sealed class Piece {
            public Mesh mesh;
            public Material[] materials;
            public Vector3 position, scale;
            public Quaternion rotation;
        }
        public string supplyKey, model;
        public Piece[] near, far;
        public Bounds bounds;
        public const string Directory="Sector17/Props089/";
        static readonly string[] allowed={"kit","cell","bandage","serum","adrenaline","food","scrap","sample","glue","raw_meat","cooked_meat","berries"};
        public static string[] Keys => (string[])allowed.Clone();
        static readonly FieldProp089[] cache=new FieldProp089[allowed.Length];
        static readonly bool[] checkedKeys=new bool[allowed.Length];

        static bool Valid(Piece[] parts){
            if(parts==null||parts.Length==0)return false;
            foreach(var p in parts){
                if(p==null||!p.mesh||p.mesh.vertexCount==0||p.materials==null||p.materials.Length!=p.mesh.subMeshCount)return false;
                foreach(var m in p.materials)if(!m)return false;
            }
            return true;
        }
        /// <summary>Whitelist + active Supplies key protect legacy IDs; a missing resource leaves the original art intact.</summary>
        internal static FieldProp089 For(int id){
            if((uint)id >= (uint)Supplies.Id.Length)return null;
            int slot=Array.IndexOf(allowed,Supplies.Id[id]);if(slot<0)return null;
            if(!checkedKeys[slot]){
                checkedKeys[slot]=true;
                var a=Resources.Load<FieldProp089>(Directory+allowed[slot]);
                if(a&&a.supplyKey==allowed[slot]&&a.bounds.size.sqrMagnitude>1e-8f&&Valid(a.near)&&Valid(a.far))cache[slot]=a;
                else Debug.LogWarning("Sector17: using original visual for "+allowed[slot]+": authored art missing or invalid.");
            }
            return cache[slot];
        }
        Renderer[] Make(Transform root,Piece[] parts){
            var rr=new Renderer[parts.Length];
            for(int i=0;i<parts.Length;i++){
                var p=parts[i];var node=new GameObject(p.mesh.name);var t=node.transform;
                node.layer=root.gameObject.layer;t.SetParent(root,false);t.localPosition=p.position;
                t.localRotation=p.rotation;t.localScale=p.scale;
                node.AddComponent<MeshFilter>().sharedMesh=p.mesh;
                var renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterials=p.materials;rr[i]=renderer;
            }
            return rr;
        }
        /// <summary>Portraits and inspection draw only the authored near meshes. World drops additionally get their light distant LOD.</summary>
        internal void Draw(Transform target,bool world){
            var node=IndustrialArt.Group(target,"Authored089_"+supplyKey,Vector3.zero);
            var first=Make(node,near);
            if(!world)return;
            var second=Make(node,far);var lod=node.gameObject.AddComponent<LODGroup>();
            lod.fadeMode=LODFadeMode.None;lod.SetLODs(new[]{new LOD(.045f,first),new LOD(.00001f,second)});
            lod.localReferencePoint=bounds.center;lod.size=Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z));
        }
    }
}