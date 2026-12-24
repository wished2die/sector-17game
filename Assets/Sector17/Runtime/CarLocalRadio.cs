using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Sector17
{
    // Private, on-device deck. Never send paths, titles, samples or playback state over LAN.
    internal sealed class CarLocalRadio : MonoBehaviour
    {
        internal enum Mode { Off, Loading, Playing, Missing, Unreadable }
        internal const long MaxBytes=64L*1024*1024;
        internal const string JamTitle="ДЖЕМ · все записи";
        internal static string DirectoryPath=>Path.Combine(Application.persistentDataPath,"Radio");
        internal static string PackagedPath=>Path.Combine(Application.streamingAssetsPath,"Radio","DINASTIYA.mp3");
        internal Mode Status {get;private set;}
        internal AudioSource Speaker {get;private set;}
        internal bool IsBundled=>false;
        internal bool Active=>Status==Mode.Playing||Status==Mode.Loading;
        internal bool Jam {get;private set;}
        internal string CurrentTitle {get;private set;}="";
        internal float PlaybackSeconds=>Status==Mode.Playing && Speaker && Speaker.clip ? Speaker.time:0f;
        internal float Duration=>Speaker && Speaker.clip?Speaker.clip.length:0f;
        internal int TrackCount=>tracks.Count;
        internal int OptionCount=>tracks.Count==0?0:tracks.Count+1;
        internal int SelectedOption=>Jam?tracks.Count:Mathf.Max(0,tracks.IndexOf(selectedPath));
        readonly List<string> tracks=new List<string>();
        string selectedPath,playingPath;
        AudioClip owned;
        UnityWebRequest request;
        Coroutine loading;
        Action<string> notice;
        int jamAttempts;

        static AudioType TypeFor(string path)
        {
            switch(Path.GetExtension(path).ToLowerInvariant()){
                case ".mp3":return AudioType.MPEG;
                case ".ogg":return AudioType.OGGVORBIS;
                case ".wav":return AudioType.WAV;
                default:return AudioType.UNKNOWN;
            }
        }
        internal void Refresh()=>RefreshDirectory(DirectoryPath,true);
        internal void RefreshDirectory(string directory,bool allowLegacy)
        {
            tracks.Clear();
            try{
                Directory.CreateDirectory(directory);
                foreach(string file in Directory.EnumerateFiles(directory)){
                    if(TypeFor(file)!=AudioType.UNKNOWN)tracks.Add(file);
                }
                tracks.Sort((a,b)=>{int c=StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(a),Path.GetFileName(b));return c!=0?c:StringComparer.Ordinal.Compare(a,b);});
            }catch(Exception){/* inaccessible or missing folder: leave available files */}
            // Preserve a legacy user's working installation; the fallback remains private.
            // Only expose it when no personal entries are present, avoiding duplicate aliases.
            if(allowLegacy && tracks.Count==0 && File.Exists(PackagedPath))tracks.Add(PackagedPath);
        }
        internal string OptionTitle(int index)=>index==tracks.Count && tracks.Count>0?JamTitle:
            index>=0 && index<tracks.Count?Path.GetFileNameWithoutExtension(tracks[index]):"";

        internal void TogglePersonal(Action<string> say)=>ToggleDirectory(DirectoryPath,say,true);
        internal void ToggleDirectory(string directory,Action<string> say,bool allowLegacy=false)
        {
            if(Active){StopTrack();say?.Invoke("Музыка выключена");return;}
            RefreshDirectory(directory,allowLegacy);Select(SelectedOption,say);
        }
        internal void Select(int option,Action<string> say)
        {
            if(tracks.Count==0){StopTrack();Status=Mode.Missing;say?.Invoke("Добавьте MP3, OGG или WAV в папку Radio (LocalLow)");return;}
            option=Mathf.Clamp(option,0,tracks.Count);
            bool jam=option==tracks.Count;
            string file=jam?tracks[0]:tracks[option];
            if(Active && Jam==jam && (jam||playingPath==file))return;
            StopTrack();Jam=jam;selectedPath=jam?null:file;notice=say;jamAttempts=0;
            Begin(file);
        }
        void Begin(string file)
        {
            ReleaseClip();playingPath=file;CurrentTitle=Path.GetFileNameWithoutExtension(file);
            try{
                string path=Path.GetFullPath(file);
                if(!File.Exists(path)){Failed(Mode.Missing);return;}
                var uri=new Uri(path);long size=new FileInfo(path).Length;
                if(!uri.IsFile || uri.IsUnc || size<44 || size>MaxBytes){Failed(Mode.Unreadable);return;}
                var type=TypeFor(path);
                if(type==AudioType.UNKNOWN){Failed(Mode.Unreadable);return;}
                request=UnityWebRequestMultimedia.GetAudioClip(uri.AbsoluteUri,type);
                request.timeout=12;request.SendWebRequest();Status=Mode.Loading;
                loading=StartCoroutine(FinishLoading());
            }catch(Exception){Failed(Mode.Unreadable);}
        }
        IEnumerator FinishLoading()
        {
            yield return null;
            float deadline=Time.realtimeSinceStartup+15f;
            while(!request.isDone && Time.realtimeSinceStartup<deadline)yield return null;
            try{if(request.isDone && request.result==UnityWebRequest.Result.Success)owned=DownloadHandlerAudioClip.GetContent(request);}
            catch(Exception){/* invalid audio */}
            ReleaseRequest();
            while(owned && owned.loadState==AudioDataLoadState.Loading && Time.realtimeSinceStartup<deadline)yield return null;
            loading=null;
            if(!owned || owned.loadState!=AudioDataLoadState.Loaded || owned.samples<=0 || owned.channels<1 || owned.length<=0f){Failed(Mode.Unreadable);yield break;}
            if(!Speaker){Speaker=gameObject.AddComponent<AudioSource>();VehicleSoundEmitter.Configure(Speaker,VehicleSoundEmitter.RadioRadius,.42f);}
            Speaker.clip=owned;Speaker.loop=!Jam;Speaker.Play();Status=Mode.Playing;jamAttempts=0;
            notice?.Invoke("Сейчас играет: "+CurrentTitle);
        }
        void Failed(Mode reason)
        {
            ReleaseClip();Status=reason;
            if(!Jam){notice?.Invoke(reason==Mode.Missing?"Аудиофайл не найден":"Не удалось прочитать запись (MP3, OGG или WAV до 64 МБ)");return;}
            // At most one traversal of bad files. Schedule next in Update, never recurse.
            if(++jamAttempts>=tracks.Count){notice?.Invoke("ДЖЕМ: нет доступных записей");return;}
            advance=true;
        }
        bool advance;
        void Update()
        {
            if(!Jam)return;
            if(advance || (Status==Mode.Playing && Speaker && !Speaker.isPlaying)){
                advance=false;
                if(tracks.Count==0){StopTrack();return;}
                int next=(tracks.IndexOf(playingPath)+1)%tracks.Count;
                Begin(tracks[next]);
            }
        }
        void ReleaseRequest()
        {
            if(request==null)return;
            if(!request.isDone)request.Abort();request.Dispose();request=null;
        }
        void ReleaseClip()
        {
            if(loading!=null){StopCoroutine(loading);loading=null;}
            ReleaseRequest();
            if(Speaker){Speaker.Stop();Speaker.clip=null;}
            if(owned){Destroy(owned);owned=null;}
        }
        internal void StopTrack()
        {
            advance=false;ReleaseClip();playingPath=null;CurrentTitle="";Status=Mode.Off;
            // Keep the prior selection/mode for the next short tap.
            notice=null;jamAttempts=0;
        }
        void OnDisable()=>StopTrack();
    }
}
