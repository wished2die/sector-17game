using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    /// <summary>Explicit references to the licensed visual prefabs and recorded sounds.
    /// The existing Creature retains sole ownership of movement, hitboxes and behavior.</summary>
    public sealed class SCPVisualRegistry : ScriptableObject
    {
        [Serializable] public sealed class Entry
        {
            public string code;
            public GameObject prefab;
            public float modelHeight;
            public bool animated;
            public bool preserveAuthoredSize;
            public AudioClip[] stepSounds = Array.Empty<AudioClip>();
            public AudioClip[] voiceSounds = Array.Empty<AudioClip>();
            public AudioClip[] attackSounds = Array.Empty<AudioClip>();
        }
        public Entry[] entries = Array.Empty<Entry>();
        static SCPVisualRegistry bank;
        static bool attempted;
        static readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
        public static SCPVisualRegistry Bank
        {
            get
            {
                if (!attempted) { attempted = true; bank = Resources.Load<SCPVisualRegistry>("Sector17/ScpVisualBank"); }
                return bank;
            }
        }
        public Entry Find(string code)
        {
            if (entries == null) return null;
            foreach (var e in entries) if(e != null && e.code == code) return e;
            return null;
        }
        public static bool Handles(string code) => code == "173" || code == "049" || code == "106" || code == "939" || code == "049-2" || code == "682" || code == "1048" || code == "1048-A" || code == "017" || code == "280" || code == "966" || code == "529" || code == "524" || code == "2295";
        // The current catalog gives normal/A/C the same code. Preserve C's existing visual.
        public static string VisualCode(string code,string profileKey)
        {
            if(code!="1048")return code;
            if(profileKey=="ld_builder_bear_a")return "1048-A";
            if(profileKey=="ld_builder_bear_c")return "1048-C";
            return "1048";
        }
        internal static SCPVisualActor Attach(string code, Transform shell, float gameplayHeight)
        {
            // Do not touch the specialized 4m 096 or any other unconverted roster member.
            if (!Handles(code) || !shell) return null;
            var registry = Bank;
            var entry = registry ? registry.Find(code) : null;
            if (entry == null || !entry.prefab || entry.modelHeight <= 0f)
            { Missing(code); return null; }
            var visual = Instantiate(entry.prefab, shell, false);
            visual.name = "SCP-" + code + " | imported visual";
            var actor = visual.GetComponent<SCPVisualActor>();
            if (!actor || !actor.Initialize(entry, gameplayHeight, shell.gameObject.layer))
            {
                visual.SetActive(false);
                Destroy(visual);
                Missing(code);
                return null;
            }
            return actor;
        }
        static void Missing(string code)
        {
            if(reported.Add(code)) Debug.LogWarning("SCP visual asset missing/invalid: " + code + ". Preserving existing visuals and behavior.");
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBank() { bank = null; attempted = false; reported.Clear(); }
    }
}
