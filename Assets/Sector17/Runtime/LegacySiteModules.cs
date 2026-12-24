using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Sector17
{
    internal enum LegacySitePanelAxis { WallX=0,WallZ=1,RoofZ=2 }

    /// <summary>The already-created, code-owned physical panel and its source-module orientation.</summary>
    internal readonly struct LegacySitePanelBinding
    {
        internal readonly GameObject Node;
        internal readonly LegacySitePanelAxis Axis;
        internal LegacySitePanelBinding(GameObject node,LegacySitePanelAxis axis){Node=node;Axis=axis;}
    }

    /// <summary>
    /// Exact-envelope geometry from the existing Blender architecture kit, adapted in metres
    /// to all sixteen Legacy BuildSite panel dimensions. The only production write is replacing
    /// the original eight MeshFilter.sharedMesh references after whole-shell validation.
    /// No new object, collider, trigger, material, save version or per-frame work.
    /// </summary>
    internal sealed partial class IndustrialArt
    {
        internal const string LegacyModulePrefix="Rust Site Module | ";
        const string LegacyPanelBankPath="Sector17/RustArchitecture/LegacySitePanels";
        const string LegacyPanelBankSha="e361b9d3b2293b5d8ce5fb1b4182426bfa839a9a85a85b8716cabe0d6cbe820e";
        const int LegacyPanelBankBytes=1144912,LegacyPanelModuleCount=16;
        readonly Dictionary<SitePanelKey,Mesh> legacySiteModules=new Dictionary<SitePanelKey,Mesh>(LegacyPanelModuleCount);
        bool legacySiteBankRead,legacySiteBankWarned,legacySitePanelWarned;
        // Opt-in regression only; normal gameplay never changes this.
        internal bool LegacySiteAuditOriginal {get;set;}
        internal int LegacySiteModuleCount=>legacySiteModules.Count;
        internal static bool IsSiteModule(Mesh mesh)=>mesh&&mesh.name.StartsWith(LegacyModulePrefix,StringComparison.Ordinal);

        readonly struct SitePanelKey:IEquatable<SitePanelKey>
        {
            internal readonly int Axis,X,Y,Z;
            internal SitePanelKey(int a,int x,int y,int z){Axis=a;X=x;Y=y;Z=z;}
            internal SitePanelKey(LegacySitePanelBinding p):this((int)p.Axis,
                Mathf.RoundToInt(p.Node.transform.localScale.x*1000),Mathf.RoundToInt(p.Node.transform.localScale.y*1000),
                Mathf.RoundToInt(p.Node.transform.localScale.z*1000)){}
            internal Vector3 Metres=>new Vector3(X,Y,Z)*.001f;
            public bool Equals(SitePanelKey b)=>Axis==b.Axis&&X==b.X&&Y==b.Y&&Z==b.Z;
            public override bool Equals(object obj)=>obj is SitePanelKey b&&Equals(b);
            public override int GetHashCode(){unchecked{return (((Axis*397)^X)*397^Y)*397^Z;}}
            public override string ToString()=>Axis+"_"+X+"x"+Y+"x"+Z;
        }

        static void ModuleRequire(bool value,string label){if(!value)throw new InvalidDataException(label);}
        static bool ModuleFinite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool ModuleFinite(Vector3 p)=>ModuleFinite(p.x)&&ModuleFinite(p.y)&&ModuleFinite(p.z);
        static Vector3 ModuleReadVector(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());

        bool EnsureLegacySiteModules()
        {
            if(legacySiteBankRead)return legacySiteModules.Count==LegacyPanelModuleCount;
            legacySiteBankRead=true;
            TextAsset asset=null;
            Mesh pending=null;
            try
            {
                asset=Resources.Load<TextAsset>(LegacyPanelBankPath);
                ModuleRequire(asset!=null,"missing visual module bank");
                byte[] bytes=asset.bytes;
                ModuleRequire(bytes!=null&&bytes.Length==LegacyPanelBankBytes,"module bank length");
                using(var hash=SHA256.Create())
                    ModuleRequire(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()==LegacyPanelBankSha,
                        "module bank SHA256 mismatch");
                using(var input=new MemoryStream(bytes,false))
                using(var r=new BinaryReader(input))
                {
                    ModuleRequire(new string(r.ReadChars(8))=="S17PNL01"&&r.ReadInt32()==1&&r.ReadInt32()==LegacyPanelModuleCount,
                        "module header/version or inventory");
                    for(int i=0;i<LegacyPanelModuleCount;i++)
                    {
                        var key=new SitePanelKey(r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
                        int count=r.ReadInt32(),indexCount=r.ReadInt32();
                        ModuleRequire(key.Axis>=0&&key.Axis<=2&&key.X>0&&key.Y>0&&key.Z>0&&
                            !legacySiteModules.ContainsKey(key)&&count>=16&&count<65535&&indexCount>=48&&indexCount%3==0&&indexCount<30000,
                            "module descriptor "+key);
                        var verts=new Vector3[count];var normals=new Vector3[count];var tangents=new Vector4[count];var uv=new Vector2[count];
                        Vector3 preferred=key.Axis==0?Vector3.right:key.Axis==1?Vector3.back:Vector3.forward;
                        Vector3 secondary=key.Axis==2?Vector3.right:Vector3.up;
                        for(int v=0;v<count;v++)
                        {
                            var p=ModuleReadVector(r);var n=ModuleReadVector(r);var t=new Vector2(r.ReadSingle(),r.ReadSingle());
                            ModuleRequire(ModuleFinite(p)&&ModuleFinite(n)&&ModuleFinite(t.x)&&ModuleFinite(t.y)&&
                                Mathf.Abs(p.x)<=.50001f&&Mathf.Abs(p.y)<=.50001f&&Mathf.Abs(p.z)<=.50001f&&
                                n.sqrMagnitude>.98f&&n.sqrMagnitude<1.02f,"module vertex "+key);
                            verts[v]=p;normals[v]=n.normalized;uv[v]=t;
                            var tangent=Vector3.ProjectOnPlane(preferred,normals[v]);
                            if(tangent.sqrMagnitude<.001f)tangent=Vector3.ProjectOnPlane(secondary,normals[v]);
                            tangent.Normalize();tangents[v]=new Vector4(tangent.x,tangent.y,tangent.z,1);
                        }
                        var indices=new int[indexCount];
                        for(int j=0;j<indices.Length;j++)
                        {
                            int index=r.ReadInt32();ModuleRequire(index>=0&&index<count,"module index "+key);indices[j]=index;
                        }
                        var mesh=pending=new Mesh{name=LegacyModulePrefix+key};
                        mesh.vertices=verts;mesh.normals=normals;mesh.tangents=tangents;mesh.uv=uv;
                        mesh.SetTriangles(indices,0,false);mesh.RecalculateBounds();
                        ModuleRequire(mesh.bounds.center.sqrMagnitude<.0000001f&&(mesh.bounds.size-Vector3.one).sqrMagnitude<.0000001f,
                            "module unit envelope "+key);
                        // Only the isolated built-player acceptance check needs CPU geometry. In
                        // normal expeditions release the CPU copy of the render-only shared mesh.
                        mesh.UploadMeshData(!SaveDisk.TestMode);
                        legacySiteModules.Add(key,mesh);pending=null;
                    }
                    ModuleRequire(input.Position==input.Length,"unexpected trailing module bank bytes");
                }
                return true;
            }
            catch(Exception e)
            {
                if(pending)Object.Destroy(pending);
                DisposeLegacySitePanelMeshes();
                if(!legacySiteBankWarned)
                {
                    legacySiteBankWarned=true;
                    Debug.LogWarning("Legacy Site visual modules unavailable; original shell retained: "+e.Message);
                }
                return false;
            }
            finally{if(asset)Resources.UnloadAsset(asset);}
        }

        /// <summary>Atomically install the exact matching visual modules; physical objects are untouched.</summary>
        internal bool ApplyLegacySitePanels(List<LegacySitePanelBinding> panels)
        {
            if(LegacySiteAuditOriginal||panels==null||panels.Count!=8||!EnsureLegacySiteModules())return false;
            var filters=new MeshFilter[8];var meshes=new Mesh[8];var seen=new HashSet<MeshFilter>();
            for(int i=0;i<panels.Count;i++)
            {
                var p=panels[i];
                if(!p.Node||!p.Node.TryGetComponent<BoxCollider>(out var physics)||
                   !p.Node.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||
                   !p.Node.TryGetComponent<MeshRenderer>(out var render)||!render.sharedMaterial||
                   !render.sharedMaterial.name.StartsWith("Rust Architecture | CorrugatedRust | ",StringComparison.Ordinal)||
                   !render.sharedMaterial.shader||render.sharedMaterial.shader.name!="HDRP/Lit"||
                   !physics.enabled||physics.isTrigger||p.Node.layer!=8||physics.center.sqrMagnitude>.0000001f||
                   (physics.size-Vector3.one).sqrMagnitude>.0000001f||!seen.Add(filter))
                    return DeclineLegacySiteModule("original physical/render panel contract");
                var key=new SitePanelKey(p);
                if((key.Metres-p.Node.transform.localScale).sqrMagnitude>.0000001f||
                    !legacySiteModules.TryGetValue(key,out var mesh)||!mesh)
                    return DeclineLegacySiteModule("unmatched exact dimensions "+key);
                filters[i]=filter;meshes[i]=mesh;
            }
            // All eight guaranteed. Do not remove/destroy the old shared mesh asset; it can
            // still be used by unconverted generations. Do not change the renderer/material.
            for(int i=0;i<filters.Length;i++)filters[i].sharedMesh=meshes[i];
            return true;
        }

        bool DeclineLegacySiteModule(string why)
        {
            if(!legacySitePanelWarned)
            {
                legacySitePanelWarned=true;
                Debug.LogWarning("Legacy Site panel contract changed; retaining original entire shell: "+why);
            }
            return false;
        }
        void DisposeLegacySitePanelMeshes()
        {
            foreach(var mesh in legacySiteModules.Values)if(mesh)Object.Destroy(mesh);
            legacySiteModules.Clear();
        }
    }

    internal sealed partial class ZoneWorld
    {
        // Re-run the exact same original BuildSite producer at an isolated fixture
        // origin for A/B verification without a second gameplay version or new save.
        internal Transform LegacySiteAuditReference(Transform fixture,Vector2Int cell,Vector3 localCenter,SiteKind kind,bool home)
        {
            if(!SaveDisk.TestMode||!fixture)return null;
            bool old=art.LegacySiteAuditOriginal;
            try
            {
                art.LegacySiteAuditOriginal=true;
                int before=fixture.childCount;
                BuildSite(fixture,cell,localCenter,kind,home);
                return fixture.childCount==before+1?fixture.GetChild(before):null;
            }
            finally{art.LegacySiteAuditOriginal=old;}
        }
    }
}