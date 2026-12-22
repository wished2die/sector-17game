using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    // Opt-in smoke test of the actual local loader. Never opens a player's music or save directory.
    internal sealed class CarRadioCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-radio-only")<0)return;
            new GameObject("Car radio fixture").AddComponent<CarRadioCheck>();
        }

        int errors;
        void Require(bool ok,string name){if(!ok)errors++;Debug.Log("Car radio "+(ok?"OK: ":"FAIL: ")+name);}

        IEnumerator Start()
        {
            string dir=Path.Combine(Application.temporaryCachePath,"S17-Radio-"+Guid.NewGuid().ToString("N"));
            var radio=gameObject.AddComponent<CarLocalRadio>();
            var checks=Verify(dir,radio);
            while(true)
            {
                bool more;
                try{more=checks.MoveNext();}
                catch(Exception e){Require(false,e.GetType().Name);break;}
                if(!more)break;
                yield return checks.Current;
            }
            radio.StopTrack();
            try{
                foreach(var name in new[]{"DINASTIYA.mp3","DINASTIYA.wav"}){
                    var path=Path.Combine(dir,name);if(File.Exists(path))File.Delete(path);
                }
                if(Directory.Exists(dir))Directory.Delete(dir,false);
            }catch(IOException){Require(false,"fixture cleanup");}
            Debug.Log("Sector 17 local car radio check complete. Errors: "+errors);
            Application.Quit(errors==0?0:1);
        }

        IEnumerator Verify(string dir,CarLocalRadio radio)
        {
            radio.ToggleDirectory(dir,null);
            Require(radio.Status==CarLocalRadio.Mode.Missing && !radio.Speaker,"missing track leaves navigation and audio alone");
            var bad=Path.Combine(dir,"DINASTIYA.mp3"); File.WriteAllBytes(bad,new byte[]{1,2,3});
            radio.ToggleDirectory(dir,null);
            Require(radio.Status==CarLocalRadio.Mode.Unreadable && !radio.Speaker,"short broken track is rejected without playback");
            File.Delete(bad);
            // 100 ms of silence solely to exercise the platform WAV decoder, not a substitute recording.
            using(var w=new BinaryWriter(File.Create(Path.Combine(dir,"DINASTIYA.wav")))){
                w.Write(0x46464952);w.Write(36+1600);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);
                w.Write((short)1);w.Write((short)1);w.Write(8000);w.Write(16000);w.Write((short)2);w.Write((short)16);
                w.Write(0x61746164);w.Write(1600);w.Write(new byte[1600]);
            }
            radio.ToggleDirectory(dir,null);radio.ToggleDirectory(dir,null);
            Require(radio.Status==CarLocalRadio.Mode.Off,"switching off during load cancels the request");
            radio.ToggleDirectory(dir,null);
            float end=Time.realtimeSinceStartup+20;
            while(radio.Status==CarLocalRadio.Mode.Loading && Time.realtimeSinceStartup<end)yield return null;
            Require(radio.Status==CarLocalRadio.Mode.Playing && radio.Speaker && radio.Speaker.clip &&
                radio.Speaker.clip.channels==1 && radio.Speaker.clip.samples==800,"real local file decodes into the looping cabin source");
            radio.StopTrack();
            Require(radio.Status==CarLocalRadio.Mode.Off && (!radio.Speaker||radio.Speaker.clip==null),"leaving the car releases playback");
        }
    }
}
