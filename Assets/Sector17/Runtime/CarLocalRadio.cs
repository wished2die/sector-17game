using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Sector17
{
    // Plays either the shipped recording or a manually selected personal file. Audio never traverses the network.
    internal sealed class CarLocalRadio : MonoBehaviour
    {
        internal enum Mode { Off, Loading, Playing, Missing, Unreadable }
        internal const string Title="ДИНАСТИЯ — madk1d, villian";
        internal const long MaxBytes=64L*1024*1024;
        static readonly string[] Names={"DINASTIYA.mp3","DINASTIYA.ogg","DINASTIYA.wav"};
        static readonly AudioType[] Types={AudioType.MPEG,AudioType.OGGVORBIS,AudioType.WAV};
        internal Mode Status {get; private set;}
        internal AudioSource Speaker {get; private set;}
        AudioClip owned;
        UnityWebRequest request;
        Coroutine loading;

        internal bool IsBundled {get; private set;}
        internal static string PackagedPath=>Path.Combine(Application.streamingAssetsPath,"Radio","DINASTIYA.mp3");
        float offset, requestedAt;
        internal float PlaybackSeconds=>Status==Mode.Playing && Speaker && Speaker.clip ? Speaker.time :
            Status==Mode.Loading ? offset+Mathf.Max(0f,Time.realtimeSinceStartup-requestedAt) : 0f;

        internal void Toggle(Action<string> say)
        {
            if(IsBundled && (Status==Mode.Loading || Status==Mode.Playing)){StopTrack();say?.Invoke("Музыка выключена");return;}
            PlayFile(PackagedPath,AudioType.MPEG,true,0f,say);
        }

        // Re-hydrate a shared car radio after joining or returning into earshot. Never read a peer's private file.
        internal void PlayBundled(float seconds=0f)
        {
            if(IsBundled && (Status==Mode.Loading || Status==Mode.Playing))return;
            PlayFile(PackagedPath,AudioType.MPEG,true,seconds,null);
        }

        internal void TogglePersonal(Action<string> say)=>ToggleDirectory(Path.Combine(Application.persistentDataPath,"Radio"),say);
        internal void ToggleDirectory(string directory,Action<string> say)
        {
            if(!IsBundled && (Status==Mode.Loading || Status==Mode.Playing)){StopTrack();say?.Invoke("Музыка выключена");return;}
            try
            {
                Directory.CreateDirectory(directory);
                for(int i=0;i<Names.Length;i++){
                    string f=Path.Combine(directory,Names[i]);
                    if(File.Exists(f)){PlayFile(f,Types[i],false,0f,say);return;}
                }
                // A missing private override must not interrupt a shared song that is already playing.
                if(!IsBundled)Status=Mode.Missing;
                say?.Invoke("Нет личной записи: положите DINASTIYA.mp3, .ogg или .wav в папку Radio игры (LocalLow)");
            }
            catch(Exception){if(!IsBundled)Fail(say);}
        }

        void PlayFile(string file,AudioType type,bool bundled,float seconds,Action<string> say)
        {
            StopTrack();
            try
            {
                string path=Path.GetFullPath(file);
                if(!File.Exists(path)){Status=Mode.Missing;say?.Invoke("Аудиофайл не найден");return;}
                var uri=new Uri(path);
                long size=new FileInfo(path).Length;
                if(!uri.IsFile || uri.IsUnc || size<44 || size>MaxBytes){Fail(say);return;}
                IsBundled=bundled;
                offset=float.IsNaN(seconds)||float.IsInfinity(seconds)?0f:Mathf.Max(0f,seconds);
                requestedAt=Time.realtimeSinceStartup;
                request=UnityWebRequestMultimedia.GetAudioClip(uri.AbsoluteUri,type);
                request.timeout=12;
                request.SendWebRequest();
                Status=Mode.Loading;
                loading=StartCoroutine(FinishLoading(say));
            }
            catch(Exception){Fail(say);}
        }

        IEnumerator FinishLoading(Action<string> say)
        {
            // Always return to the caller first: a cached local file may finish in this same frame.
            yield return null;
            float deadline=Time.realtimeSinceStartup+15f;
            while(!request.isDone && Time.realtimeSinceStartup<deadline)yield return null;
            try
            {
                if(request.isDone && request.result==UnityWebRequest.Result.Success)
                    owned=DownloadHandlerAudioClip.GetContent(request);
            }
            catch(Exception){ /* invalid or unsupported local audio */ }
            ReleaseRequest();
            while(owned && owned.loadState==AudioDataLoadState.Loading && Time.realtimeSinceStartup<deadline)yield return null;
            loading=null;
            if(!owned || owned.loadState!=AudioDataLoadState.Loaded || owned.samples<=0 || owned.channels<1){Fail(say);yield break;}
            if(!Speaker){Speaker=gameObject.AddComponent<AudioSource>();VehicleSoundEmitter.Configure(Speaker,VehicleSoundEmitter.RadioRadius,.42f);Speaker.loop=true;}
            Speaker.clip=owned;
            if(IsBundled && offset>0f && owned.length>0f)Speaker.time=Mathf.Repeat(PlaybackSeconds,owned.length);
            Speaker.Play();
            Status=Mode.Playing;
            say?.Invoke("Сейчас играет: "+(IsBundled?Title:"Личная запись"));
        }

        void Fail(Action<string> say)
        {
            StopTrack();
            Status=Mode.Unreadable;
            say?.Invoke("Не удалось прочитать DINASTIYA: нужен исправный MP3, OGG или WAV до 64 МБ");
        }

        void ReleaseRequest()
        {
            if(request==null)return;
            if(!request.isDone)request.Abort();
            request.Dispose();request=null;
        }

        internal void StopTrack()
        {
            if(loading!=null){StopCoroutine(loading);loading=null;}
            ReleaseRequest();
            if(Speaker){Speaker.Stop();Speaker.clip=null;}
            if(owned){Destroy(owned);owned=null;}
            IsBundled=false; offset=0f; Status=Mode.Off;
        }
        void OnDisable()=>StopTrack();
    }
}
