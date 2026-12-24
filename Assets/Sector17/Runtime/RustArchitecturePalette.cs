using System.Collections.Generic;
using UnityEngine;
namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        const string RustArchitectureRoot="Sector17/RustArchitecture/";
        readonly HashSet<string> missingArchitectureStocks=new HashSet<string>();
        /// <summary>Shared per-world photographed PBR finish for explicitly surveyed building
        /// surfaces. Never mutates an old material, door, terrain, mesh or collider.</summary>
        internal Material ArchitecturePaint(string semantic,Material fallback)
        {
            if(!fallback)return fallback;
            string key="architecture/"+semantic+"/"+fallback.GetInstanceID();
            if(palette.TryGetValue(key,out var existing)&&existing)return existing;
            var photo=Resources.Load<Material>(RustArchitectureRoot+semantic);
            if(!photo||!photo.shader||!photo.shader.isSupported)
            {
                if(missingArchitectureStocks.Add(semantic))
                    Debug.LogWarning("Missing real architecture material: "+semantic+"; preserving previous building finish.");
                return fallback;
            }
            Color dye=fallback.HasProperty("_BaseColor")?fallback.GetColor("_BaseColor"):Color.white;
            var result=new Material(photo){name="Rust Architecture | "+semantic+" | "+fallback.name,enableInstancing=true};
            result.SetColor("_BaseColor",Color.Lerp(Color.white,dye,.30f));
            palette.Add(key,result);
            return result;
        }
    }
}
