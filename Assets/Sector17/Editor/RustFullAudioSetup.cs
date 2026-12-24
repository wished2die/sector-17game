using System;
using System.IO;
using UnityEngine;
using UnityEditor;
namespace Sector17.EditorTools
{
    /// <summary>Idempotent build-time audio asset binding. Run after verified Staging/Ready has been copied into Rust_Full.</summary>
    public static class RustFullAudioSetup
    {
        const string Root="Assets/Audio/Rust_Full/";
        const string BankPath="Assets/Resources/Sector17/RustFullAudioBank.asset";
        static readonly string[] Stems={
            "Buildings/metal_creak_wind","Buildings/wood_creak_indoor","Buildings/fluorescent_hum","Buildings/generator_loop","Buildings/windmill_creak",
            "Doors_Locks/door_metal_open","Doors_Locks/door_metal_close","Doors_Locks/door_wood_open","Doors_Locks/door_wood_close","Doors_Locks/codelock_beep","Doors_Locks/codelock_success","Doors_Locks/codelock_denied",
            "Props/barrel_hit_metal","Props/barrel_break","Props/crate_open","../Environment/campfire_crackle","Props/furnace_fire","Props/geiger_click",
            "Ambience/wind_open_world","Ambience/forest_birds_day","../Environment/night_wind_ambience","Car/tire_roll_gravel",
            "Mechanisms/lift_door_open","Mechanisms/lift_door_close","Mechanisms/lift_drive_loop","Mechanisms/metro_train_running"
        };
        static readonly string[] Surfaces={"dirt","grass","wood","metal","concrete","water"};
        static string PathFor(string stem)=>stem.StartsWith("../",StringComparison.Ordinal)?"Assets/Audio/"+stem.Substring(3)+".wav":Root+stem+".wav";
        [MenuItem("Tools/Sector 17/Rust Audio/Configure recorded environment")]
        public static void Configure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode before audio import.");
            var paths=new string[Stems.Length+18];
            for(int i=0;i<Stems.Length;i++)paths[i]=PathFor(Stems[i]);
            for(int s=0;s<Surfaces.Length;s++)for(int j=0;j<3;j++)
                {
                    string stem="Footsteps/footstep_"+Surfaces[s]+"_"+(j+1).ToString("00");
                    string existing="Assets/Audio/"+stem+".wav";
                    paths[Stems.Length+s*3+j]=File.Exists(existing)?existing:PathFor(stem);
                }
            foreach(var path in paths)if(!File.Exists(path))throw new FileNotFoundException("Missing licensed recording",path);
            var all=new AudioClip[paths.Length];
            for(int i=0;i<paths.Length;i++){
                string path=paths[i];
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=AssetImporter.GetAtPath(path) as AudioImporter;
                if(!importer)throw new InvalidOperationException("Not an audio asset: "+path);
                bool alias=i==15||i==20;
                bool diffuse=i==18||i==19;
                bool longLoop=i==0||i==2||i==3||i==4||i==16||i==21||i==24||i==25;
                if(!alias){
                    var settings=importer.defaultSampleSettings;
                    settings.loadType=diffuse?AudioClipLoadType.Streaming:longLoop?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat=diffuse||longLoop?AudioCompressionFormat.Vorbis:AudioCompressionFormat.PCM;
                    settings.quality=.90f;
                    settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
                    settings.preloadAudioData=!diffuse;
                    bool mono=!diffuse; // Daytime birds source already mono; retain original stereo of outdoor wind.
                    if(importer.forceToMono!=mono||importer.loadInBackground!=diffuse||!importer.defaultSampleSettings.Equals(settings)){
                        importer.defaultSampleSettings=settings;importer.forceToMono=mono;importer.loadInBackground=diffuse;importer.SaveAndReimport();
                    }
                }
                var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(!clip||clip.samples<=0||clip.length<.12f||clip.frequency<=0||
                   ((!diffuse&&i!=20)&&clip.channels!=1))
                    throw new InvalidOperationException("Invalid real recording: "+path);
                all[i]=clip;
                Debug.Log($"Rust actual audio: {path} {clip.length:F3}s {clip.channels}ch {clip.frequency}Hz {clip.loadType}");
            }
            var bank=AssetDatabase.LoadAssetAtPath<RustFullAudioBank>(BankPath);
            if(!bank){bank=ScriptableObject.CreateInstance<RustFullAudioBank>();bank.name="RustFullAudioBank";AssetDatabase.CreateAsset(bank,BankPath);}
            var serialized=new SerializedObject(bank);
            var clips=serialized.FindProperty("recordings");clips.arraySize=Stems.Length;
            for(int i=0;i<Stems.Length;i++)clips.GetArrayElementAtIndex(i).objectReferenceValue=all[i];
            var steps=serialized.FindProperty("footsteps");steps.arraySize=18;
            for(int i=0;i<18;i++)steps.GetArrayElementAtIndex(i).objectReferenceValue=all[Stems.Length+i];
            serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
            Debug.Log("RustFullAudioBank: 26 event/ambient references (two old assets reused) and 18 distinct surface steps. No generated audio.");
        }
    }
}
