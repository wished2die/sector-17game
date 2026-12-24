using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Sector17.EditorTools
{
    /// <summary>Idempotent import setup for the seven licensed recordings and the one physical pickup rig.</summary>
    public static class RustRecordedAudioSetup
    {
        const string BankPath = "Assets/Resources/Sector17/RustRecordedAudioBank.asset";
        const string PickupPath = "Assets/Prefabs/RustCar.prefab";
        static readonly string[] Stems = {
            "Car/engine_idle", "Car/engine_high", "Car/tire_skid", "Car/crash_impact", "Car/headlight_switch",
            "Environment/night_wind_ambience", "Environment/campfire_crackle"
        };
        static readonly string[] Fields = {"engineIdle","engineHigh","tireSkid","crashImpact","headlightSwitch","nightWindAmbience","campfireCrackle"};

        [MenuItem("Tools/Sector 17/Recorded Audio/Configure recorded clips and pickup")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before configuring imported assets.");
            // Resolve every path before modifying import settings. Never create placeholder AudioClips.
            var paths = new string[Stems.Length];
            for (int i = 0; i < Stems.Length; i++)
            {
                string stem = "Assets/Audio/" + Stems[i];
                bool wav = File.Exists(stem + ".wav"), ogg = File.Exists(stem + ".ogg");
                if (wav == ogg) throw new InvalidOperationException("Expected precisely one licensed .wav or .ogg recording at " + stem);
                paths[i] = stem + (wav ? ".wav" : ".ogg");
            }

            var clips = new AudioClip[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(paths[i]) as AudioImporter;
                if (!importer) throw new InvalidOperationException("Not a Unity audio import: " + paths[i]);
                bool wind = i == 5, fire = i == 6, oneShot = i == 3 || i == 4;
                // Diffuse wind retains its original channels; all positional recordings are mono.
                var settings = importer.defaultSampleSettings;
                settings.loadType = wind ? AudioClipLoadType.Streaming : (fire || i == 0) ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = oneShot ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                settings.quality = .88f;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                settings.preloadAudioData = !wind;
                if (importer.forceToMono != !wind || importer.loadInBackground != wind ||
                    !importer.defaultSampleSettings.Equals(settings))
                {
                    importer.forceToMono = !wind;
                    importer.loadInBackground = wind;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
                if (!clips[i] || clips[i].length < .035f || clips[i].samples <= 0 ||
                    (!wind && clips[i].channels != 1))
                    throw new InvalidOperationException("Invalid imported recording " + paths[i]);
                Debug.Log($"Recorded audio {paths[i]} seconds={clips[i].length:F3}, channels={clips[i].channels}, rate={clips[i].frequency}, load={clips[i].loadType}");
            }

            var bank = AssetDatabase.LoadAssetAtPath<RustRecordedAudioBank>(BankPath);
            if (!bank)
            {
                bank = ScriptableObject.CreateInstance<RustRecordedAudioBank>();
                bank.name = "RustRecordedAudioBank";
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            var serial = new SerializedObject(bank);
            for (int i = 0; i < Fields.Length; i++)
                serial.FindProperty(Fields[i]).objectReferenceValue = clips[i];
            if (serial.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(bank);

            var root = PrefabUtility.LoadPrefabContents(PickupPath);
            try
            {
                if (!root.GetComponent<RustCarController>()) throw new InvalidOperationException("RustCar controller is missing from its master prefab.");
                if (!root.GetComponent<RustCarAudio>())
                {
                    root.AddComponent<RustCarAudio>();
                    PrefabUtility.SaveAsPrefabAsset(root, PickupPath);
                }
                if (root.GetComponentsInChildren<RustCarAudio>(true).Length != 1)
                    throw new InvalidOperationException("Master pickup must own exactly one sound rig.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Sector17/RustCar.prefab");
            if (!pickup || pickup.GetComponentsInChildren<RustCarAudio>(true).Length != 1)
                throw new InvalidOperationException("Expedition pickup variant must inherit exactly one recorded sound rig.");
            Debug.Log("Recorded audio setup complete: seven references, 3D mono/2D ambience, one pickup rig: " + BankPath);
        }
    }
}
