using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    // All geometry and textures are imported references, never generated or combined in Unity.
    // The presence of this complete asset is the switch for the new visual branch.
    public sealed class Fix14VegetationLibrary : ScriptableObject
    {
        [Serializable] public sealed class Part
        {
            public string name;
            public Mesh mesh;
            public Material[] materials;
            public Matrix4x4 local;
        }
        [Serializable] public sealed class Level
        {
            public float threshold, groundY, height;
            public int triangles;
            public Part[] parts;
        }
        [Serializable] public sealed class Record
        {
            public string species, variant;
            public GameObject prefab;
            public Level[] levels;
        }
        public Record[] records;
        static Fix14VegetationLibrary current;
        static bool checkedResource;
        internal static Fix14VegetationLibrary Ready
        {
            get {
                if(!checkedResource) {
                    checkedResource=true;
                    current=Resources.Load<Fix14VegetationLibrary>("Sector17/Fix14Vegetation");
                    if(current && !current.Complete) {
                        Debug.LogError("FIX14 vegetation catalog incomplete; legacy visuals retained.");
                        current=null;
                    }
                }
                return current;
            }
        }
        public bool Complete {
            get {
                if(records==null || records.Length!=12)return false;
                foreach(var r in records){
                    if(r==null||r.levels==null||r.levels.Length<3)return false;
                    foreach(var l in r.levels){if(l==null||l.parts==null||l.parts.Length==0)return false;foreach(var p in l.parts)
                        if(p==null||!p.mesh||p.materials==null||p.materials.Length!=p.mesh.subMeshCount||Array.Exists(p.materials,m=>!m))return false;}
                    if((r.variant=="harvest"||r.species=="SpruceA"||r.species=="PineB"||r.species=="Birch")&&!r.prefab)return false;
                }
                return true;
            }
        }
        internal int Id(string name,string variant="base"){
            for(int i=0;i<records.Length;i++)if(records[i].species==name&&records[i].variant==variant)return i;
            return -1;
        }
        internal static string TreeName(int variant) => variant>=0&&variant<4?"SpruceA":variant==9?"PineB":variant==11?"Birch":null;
        internal static string ShrubName(int oldSpecies) => oldSpecies==2?"Blackberry":oldSpecies==3?"Raspberry":oldSpecies==6?"Fern":null;
        internal static readonly string[] Grass={"MeadowFine_A","ForestRibbon_B","GoldenSedge_C","CarpetMoss_D"};
        internal static bool AttachTree(GameObject trunk,int variant,float legacyHeight)
            => AttachTree(trunk,variant,legacyHeight,out _);

        internal static bool AttachTree(GameObject trunk,int variant,float legacyHeight,out GameObject visual)
        {
            visual=null;
            var lib=Ready;string species=TreeName(variant);if(!lib||species==null)return false;
            int id=lib.Id(species);if(id<0)return false;
            var r=lib.records[id];visual=Instantiate(r.prefab,trunk.transform,false);
            visual.name="FIX14 "+species;
            var group=visual.GetComponent<LODGroup>();
            if(group){
                group.fadeMode=LODFadeMode.CrossFade;
                group.animateCrossFading=true;
                var lods=group.GetLODs();
                for(int l=0;l<Mathf.Min(2,lods.Length);l++)
                    foreach(var part in lods[l].renderers)if(part){part.shadowCastingMode=ShadowCastingMode.On;part.receiveShadows=true;}
            }
            foreach(var renderer in visual.GetComponentsInChildren<MeshRenderer>(true)){
                // Keep actual trunk shadows through the final geometric LOD.
                if(renderer.name.Contains("Bark"))renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            }
            float scale=legacyHeight/Mathf.Max(.1f,r.levels[0].height);
            visual.transform.localScale=Vector3.one*scale;
            visual.transform.localPosition=Vector3.up*(-r.levels[0].groundY*scale);
            foreach(var t in visual.GetComponentsInChildren<Transform>(true))t.gameObject.layer=trunk.layer;
            // Keep the original root, collider and FellableTree untouched; only its old renderer is inactive.
            var old=trunk.GetComponent<Renderer>();if(old)old.enabled=false;
            return true;
        }
        internal static GameObject BerryPrefab(uint stableRoll)
        {
            var lib=Ready;if(!lib)return null;
            int id=lib.Id(((stableRoll>>26)&1u)==0?"Raspberry":"Blackberry","harvest");
            return id<0?null:lib.records[id].prefab;
        }
    }
}
