using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Sector17
{
    // Optional personal recording, never a Resources/StreamingAssets dependency or a network URL.
    internal sealed class CarLocalRadio : MonoBehaviour
    {
        internal enum Mode { Off, Loading, Playing, Missing, Unreadable }
        internal const string Title="ДИНАСТИЯ · VILLIAN, madk1d";
        internal const long MaxBytes=64L*1024*1024;
        static readonly string[] Names={"DINASTIYA.mp3","DINASTIYA.ogg","DINASTIYA.wav"};
        static readonly AudioType[] Types={AudioType.MPEG,AudioType.OGGVORBIS,AudioType.WAV};
        internal Mode Status {get; private set;}
        internal AudioSource Speaker {get; private set;}
        AudioClip owned;
        UnityWebRequest request;
        Coroutine loading;

        internal void Toggle(Action<string> say)
        {
            ToggleDirectory(Path.Combine(Application.persistentDataPath,"Radio"),say);
        }

        // The player calls this only on an explicit Shift+U, not every frame or on game launch.
        internal void ToggleDirectory(string directory,Action<string> say)
        {
            if(Status==Mode.Loading || Status==Mode.Playing){ StopTrack();say?.Invoke("Музыка выключена");return; }
            try
            {
                Directory.CreateDirectory(directory);
                int i=0;
                for(;i<Names.Length;i++)if(File.Exists(Path.Combine(directory,Names[i])))break;
                if(i==Names.Length)
                {
                    Status=Mode.Missing;
                    say?.Invoke("Нет трека: положите DINASTIYA.mp3, .ogg или .wav в папку Radio игры (LocalLow)");
                    return;
                }
                string path=Path.GetFullPath(Path.Combine(directory,Names[i]));
                var uri=new Uri(path);
                long size=new FileInfo(path).Length;
                if(!uri.IsFile || uri.IsUnc || size<44 || size>MaxBytes){Fail(say);return;}
                request=UnityWebRequestMultimedia.GetAudioClip(uri.AbsoluteUri,Types[i]);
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
            if(!Speaker){Speaker=gameObject.AddComponent<AudioSource>();Speaker.playOnAwake=false;Speaker.loop=true;Speaker.spatialBlend=0;Speaker.volume=.42f;}
            Speaker.clip=owned;Speaker.Play();
            Status=Mode.Playing;
            say?.Invoke("Сейчас играет: "+Title);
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
            Status=Mode.Off;
        }
        void OnDisable()=>StopTrack();
    }
}
