using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyShyRecordedVoice()
        {
            if(!verifying||!SaveDisk.TestMode){Check(false,"096 voice requires isolated fixture");yield break;}
            const string mark="096 recorded audio: ";
            float originalListener=AudioListener.volume;
            var stage=new GameObject("096 recorded voice verification");
            try{
                // The engine plays and decodes each source; the output is silenced before any emitter starts.
                // No microphone, AudioListener capture, player file, network request, or external decoder.
                AudioListener.volume=0;
                var profile=Array.Find(Profiles,p=>p.code=="096");
                var actor=Creature.Create(art,stage.transform,PlayerPosition+Vector3.right*3f,"096",profile);
                var voice=actor.GetComponent<Scp096Voice>();
                var mouth=actor.transform.Find("096: Voice")?.GetComponent<AudioSource>();
                var feet=actor.transform.Find("096: Footfalls")?.GetComponent<AudioSource>();
                Check(voice && mouth && feet && mouth!=feet && !mouth.playOnAwake && !feet.playOnAwake &&
                    mouth.spatialBlend==1 && feet.spatialBlend==1 && mouth.dopplerLevel==0 &&
                    mouth.rolloffMode==AudioRolloffMode.Linear && feet.rolloffMode==AudioRolloffMode.Linear &&
                    mouth.minDistance>0 && feet.maxDistance>feet.minDistance,mark+"real creature has separate local spatial mouth and foot emitters");
                if(!voice||!mouth||!feet)yield break;
                // This allowlist is intentionally independent from the production selector: the previous
                // synthetic vocal resources must not pass merely because an AudioClip was assigned.
                const string sob="Sector17/Shy096/recorded-sobs",scream="Sector17/cry";
                string[][] paths={new[]{sob},new[]{sob},new[]{scream}};
                Check(Scp096Voice.VoiceResource(Scp096VoiceState.Idle,0,0)==sob &&
                    Scp096Voice.VoiceResource(Scp096VoiceState.Distress,1,0)==sob &&
                    Scp096Voice.VoiceResource(Scp096VoiceState.Distress,54,0)==scream &&
                    Scp096Voice.VoiceResource(Scp096VoiceState.Distress,54,3)==sob &&
                    Scp096Voice.VoiceResource(Scp096VoiceState.Chase,0,1)==scream,
                    mark+"production selector builds from sobs to recorded screams during the warning and pursues with a scream");
                bool obsolete=false;
                foreach(string old in new[]{"sobs-a","sobs-b","distress-a","distress-b","chase-a","chase-b"})
                    if(Resources.Load<AudioClip>("Sector17/Shy096/"+old))obsolete=true;
                Check(!obsolete,mark+"no former synthesized vocal clip remains in shipped Resources");
                var recordings=new AudioClip[paths.Length][];
                for(int phase=0;phase<paths.Length;phase++){
                    recordings[phase]=Array.ConvertAll(paths[phase],p=>Resources.Load<AudioClip>(p));
                    if(phase==1)continue; // warning opens with the same recorded sobs
                    foreach(var clip in recordings[phase]){
                        bool valid=clip && clip.frequency>=16000 && clip.channels>=1 && clip.channels<=2 &&
                            clip.samples>clip.frequency/5 && Mathf.Abs(clip.length-(phase==0?7.758f:2.256f))<.08f;
                        Check(valid,mark+"packaged "+((Scp096VoiceState)phase)+" recording has decodable audio metadata");
                        if(!valid)yield break;
                        clip.LoadAudioData();
                        float until=Time.realtimeSinceStartup+4f;
                        while(clip.loadState==AudioDataLoadState.Loading&&Time.realtimeSinceStartup<until)yield return null;
                        var pcm=new float[clip.samples*clip.channels];
                        bool decoded=clip.loadState==AudioDataLoadState.Loaded && clip.GetData(pcm,0);
                        float peak=0;double sum=0;
                        if(decoded)foreach(float sample in pcm){sum+=sample*sample;peak=Mathf.Max(peak,Mathf.Abs(sample));}
                        Check(decoded&&peak>.025f&&sum/pcm.Length>.000002,mark+"decoded recording contains audible, non-silent PCM");
                    }
                }
                var radii=new float[3];
                IEnumerator Phase(Scp096VoiceState value,float speed){
                    var allowed=recordings[(int)value];
                    float deadline=Time.realtimeSinceStartup+8f;var lastClip=(AudioClip)null;
                    int prior=-1;bool advanced=false;
                    while(Time.realtimeSinceStartup<deadline){
                        // Just as in normal Creature.Tick: setting the same state every frame must not restart it.
                        voice.SetState(value,speed);yield return null;
                        var clip=mouth.clip;
                        if((value==Scp096VoiceState.Distress && mouth.maxDistance<=radii[0]) || voice.Current!=value || !clip || Array.IndexOf(allowed,clip)<0 || !mouth.isPlaying)continue;
                        int cursor=mouth.timeSamples;
                        if(lastClip==clip && prior>=0 && cursor>prior){advanced=true;break;}
                        lastClip=clip;prior=cursor;
                    }
                    radii[(int)value]=mouth.maxDistance;
                    Check(advanced && mouth.clip && mouth.clip.loadState==AudioDataLoadState.Loaded &&
                        mouth.volume>0 && mouth.pitch>0 && mouth.spatialBlend==1 && !mouth.loop,
                        mark+value+" plays its approved resource through the actual moving audio cursor without restarting");
                }
                yield return Phase(Scp096VoiceState.Idle,0);
                var rig=actor.GetComponentInChildren<Shy096Rig>();
                Check(rig && Vector3.Distance(mouth.transform.position,rig.Jaw.position)<.035f &&
                    Mathf.Abs(feet.transform.localPosition.y-.17f*Shy096Rig.WorldScale)<.005f,mark+"world-space voice follows the resized jaw, footfalls stay at ankle height");
                yield return Phase(Scp096VoiceState.Distress,0);
                yield return Phase(Scp096VoiceState.Chase,10);
                Check(radii[0]>mouth.minDistance && radii[2]>radii[0] && radii[1]>=radii[0] && mouth.maxDistance>=radii[1],
                    mark+"warning and chase carry at least as far as the quiet voice in player space");
                yield return Phase(Scp096VoiceState.Idle,0);
                Check(!feet.isPlaying,mark+"recovery drops the running footfalls");
                actor.gameObject.SetActive(false);
                Check(!mouth.isPlaying && !feet.isPlaying,mark+"unloading the creature silences both emitters");
            }finally{stage.SetActive(false);Destroy(stage);AudioListener.volume=originalListener;}
        }
    }
}
