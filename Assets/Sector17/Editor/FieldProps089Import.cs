using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Sector17.Editor
{
    /// <summary>Extracts visual mesh/material references only. Never moves or edits an FBX, material, scene, collider or game prefab.</summary>
    public static class FieldProps089Import
    {
        const string Folder="Assets/Resources/Sector17/Props089", Art="ArtSource/Items_Rust/";
        [Serializable] sealed class Record { public int index,triangles,distant; public string key,model; public Piece[] pieces; }
        [Serializable] sealed class Piece { public string name; public string[] materials; }
        [Serializable] sealed class ListFile { public Record[] items; }
        static void Need(bool condition,string message){if(!condition)throw new InvalidDataException("PROPS089: "+message);}
        static ListFile Read(string file)=>JsonUtility.FromJson<ListFile>(File.ReadAllText(Art+file));
        static void FolderFor(string path){
            if(AssetDatabase.IsValidFolder(path))return;
            int k=path.LastIndexOf('/');Need(k>0,path);FolderFor(path.Substring(0,k));
            Need(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(path.Substring(0,k),path.Substring(k+1))),path);
        }
        static bool Close(Matrix4x4 a,Matrix4x4 b){
            for(int i=0;i<16;i++)if(Mathf.Abs(a[i]-b[i])>1e-4f*Mathf.Max(1f,Mathf.Abs(a[i])))return false;
            return true;
        }
        static void RecordVisual(FieldProp089 a,Record row){
            string path="Assets/Models/Items_Rust/"+row.model+".fbx";
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Need(asset,path);
            var renderers=asset.GetComponentsInChildren<MeshRenderer>(true);
            var near=new List<FieldProp089.Piece>();var far=new List<FieldProp089.Piece>();
            bool seen=false;Bounds bounds=default;long n=0,f=0;
            foreach(var source in row.pieces){
                bool isNear=source.name.EndsWith("_Near",StringComparison.Ordinal);
                Need(isNear||source.name.EndsWith("_Far",StringComparison.Ordinal),source.name);
                var r=renderers.Single(x=>x.name==source.name);
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;var mats=r.sharedMaterials;
                Need(mesh&&AssetDatabase.GetAssetPath(mesh)==path&&mesh.subMeshCount==mats.Length,source.name+" submeshes");
                Need(mats.All(m=>m&&source.materials.Contains(m.name)&&m.shader.name=="HDRP/Lit" &&
                    AssetDatabase.GetAssetPath(m)=="Assets/Materials/Items_Rust/"+m.name+".mat"),source.name+" material");
                var mtx=asset.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;
                Vector3 x=mtx.GetColumn(0),y=mtx.GetColumn(1),z=mtx.GetColumn(2);
                Vector3 scale=new Vector3(x.magnitude*(mtx.determinant<0?-1:1),y.magnitude,z.magnitude);
                Need(Mathf.Min(Mathf.Abs(scale.x),Mathf.Min(scale.y,scale.z))>0,"singular "+source.name);
                var rot=Quaternion.LookRotation(z.normalized,y.normalized); Vector3 pos=mtx.GetColumn(3);
                Need(Close(mtx,Matrix4x4.TRS(pos,rot,scale)),"unsupported shear "+source.name);
                var part=new FieldProp089.Piece{mesh=mesh,materials=mats,rotation=rot,position=pos,scale=scale};
                (isNear?near:far).Add(part);
                for(int s=0;s<mesh.subMeshCount;s++){
                    Need(mesh.GetTopology(s)==MeshTopology.Triangles,source.name+" topology");
                    long tris=(long)mesh.GetIndexCount(s)/3;if(isNear)n+=tris;else f+=tris;
                }
                if(isNear){var b=mesh.bounds;
                    for(int i=0;i<8;i++){var pt=mtx.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                        if(!seen){seen=true;bounds=new Bounds(pt,Vector3.zero);}else bounds.Encapsulate(pt);}
                }
            }
            Need(seen&&n==row.triangles&&f==row.distant&&f<n&&f>0,"triangle parity "+row.key+" "+n+"/"+f);
            a.supplyKey=row.key;a.model=row.model;a.near=near.ToArray();a.far=far.ToArray();a.bounds=bounds;
        }
        static void Run(bool save){
            var catalog=Read("catalog.json");var assembly=Read("assembly.json");
            if(save)FolderFor(Folder);
            foreach(string k in FieldProp089.Keys){
                var row=assembly.items.Single(r=>r.key==k&&r.index>=0);
                Need(catalog.items.Count(r=>r.key==k&&r.index==row.index&&r.model==row.model)==1,"catalog "+k);
                var fresh=ScriptableObject.CreateInstance<FieldProp089>();
                try{
                    RecordVisual(fresh,row);
                    string path=Folder+"/"+k+".asset";var existing=AssetDatabase.LoadAssetAtPath<FieldProp089>(path);
                    if(save&&!existing){Need(!File.Exists(path),"refusing to overwrite "+path);
                            existing=ScriptableObject.CreateInstance<FieldProp089>();AssetDatabase.CreateAsset(existing,path);
                        EditorUtility.CopySerialized(fresh,existing);existing.name=k;EditorUtility.SetDirty(existing);
                    }
                    Need(existing&&existing.supplyKey==k&&existing.model==row.model&&existing.bounds==fresh.bounds,"resource "+k);
                    void Compare(FieldProp089.Piece[] x,FieldProp089.Piece[] y){
                        Need(x.Length==y.Length,"piece count "+k);
                        for(int i=0;i<x.Length;i++)Need(x[i].mesh==y[i].mesh&&x[i].materials.SequenceEqual(y[i].materials)&&
                            x[i].position==y[i].position&&x[i].scale==y[i].scale&&Quaternion.Angle(x[i].rotation,y[i].rotation)<.05f,"reference parity "+k);
                    }
                    Compare(existing.near,fresh.near);Compare(existing.far,fresh.far);
                } finally{UnityEngine.Object.DestroyImmediate(fresh);}
            }
            if(save)AssetDatabase.SaveAssets();
            Debug.Log("PROPS089_"+(save?"BUILD":"VERIFY")+"_OK: "+FieldProp089.Keys.Length+" exact supply visuals; original near/far meshes and HDRP materials.");
        }
        [MenuItem("Sector 17/Art/Build ordinary field props 089")] public static void Build(){Run(true);}
        [MenuItem("Sector 17/Art/Verify ordinary field props 089")] public static void Verify(){Run(false);}
    }
}