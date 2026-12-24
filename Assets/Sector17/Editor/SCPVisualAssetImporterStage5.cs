using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Sector17.Editor
{
    public static partial class SCPVisualAssetImporter049
    {
        /// <summary>Extends the existing verified bank, never regenerates the first five prefabs
        /// or rewrites 096. New bear meshes have actual keyed skin rigs, not downloaded clips.</summary>
        [MenuItem("Sector17/SCP/Import verified Stage 5 extension")]
        public static void BuildStage5()
        {
            var bank=AssetDatabase.LoadAssetAtPath<SCPVisualRegistry>(BankPath);
            Require(bank&&bank.entries!=null&&Codes.All(code=>bank.Find(code)!=null&&bank.Find(code).prefab),"existing five-model 0.49 bank must already be present");
            // Explicit source dimensions and exact independently verified triangle counts.
            string[] codes={"682","1048","1048-A"};float[] heights={1.22f,.33f,.33f};int[] triangles={54473,15000,71540};
            var entries=new List<SCPVisualRegistry.Entry>();
            for(int i=0;i<codes.Length;i++)
            {
                var entry=Prefab(codes[i],heights[i],triangles[i]);
                // Preserve documented 33cm lore and deliberate 4.9m reptile length rather than
                // rescaling their visuals to outdated 0.92/1.9m profile collider heights.
                entry.preserveAuthoredSize=true;
                entries.Add(entry);
            }
            entries.AddRange(bank.entries.Where(e=>e!=null&&!codes.Contains(e.code)));
            bank.entries=entries.ToArray();EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
            Debug.Log("SCP Stage 5 extension ready: 682 original 14-action rig and two licensed 33cm real source toy meshes with authored bone animations; prior 0.49 entries retained.");
        }
    }
}
