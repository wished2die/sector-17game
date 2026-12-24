using UnityEngine;

namespace Sector17
{
    // One 20 ms frame at a time: no transcription, recording file, preroll or replay.
    // The detector measures DC-free RMS across the same channel mix that the network codec sends.
    internal struct VoiceGate
    {
        internal const float PttFloor=-65f, DefaultDb=-40f, MinDb=-55f, MaxDb=-18f;
        int hold;
        internal static float Db(float[] pcm,int samples,int channels)
        {
            if(pcm==null||samples<1||channels<1||samples>pcm.Length/channels)return -100;
            double sum=0,power=0;
            for(int i=0;i<samples;i++){
                double v=0;for(int c=0;c<channels;c++)v+=pcm[i*channels+c];
                v/=channels;sum+=v;power+=v*v;
            }
            double mean=sum/samples,variance=power/samples-mean*mean;
            if(!(variance>1e-10)||double.IsInfinity(variance))return -100;
            return Mathf.Clamp(10f*Mathf.Log10((float)variance),-100f,0f);
        }
        internal bool Pass(float db,float thresholdDb)
        {
            if(!(db>=PttFloor&&db<=0) || float.IsNaN(thresholdDb)){if(hold>0)hold--;return false;}
            thresholdDb=Mathf.Clamp(thresholdDb,MinDb,MaxDb);
            if(db>=thresholdDb){hold=8;return true;}
            if(hold==0)return false;hold--;
            // A soft syllable after a louder one survives; actual silence is never forwarded.
            return db>=thresholdDb-6f;
        }
        internal void Reset(){hold=0;}
        internal static bool CanCapture(bool session,bool focused,bool muted,bool paused,bool testing,bool binding)
            =>session&&focused&&!muted&&!paused&&!testing&&!binding;
        internal static bool WantsCapture(bool permitted,bool automatic,bool held,bool down,ref bool armed)
        {
            if(!permitted){armed=false;return false;}
            if(automatic){armed=false;return true;}
            armed=held&&(down||armed);return armed;
        }
    }

    internal sealed partial class SectorGame
    {
        bool voiceAuto,voicePrefsRead,voiceSettings,voicePaused;
        float voiceThreshold=VoiceGate.DefaultDb,voiceMeter=-100;
        VoiceGate voiceGate;
        static readonly bool VoiceAutomation=System.Array.Exists(System.Environment.GetCommandLineArgs(),arg=>arg.StartsWith("-sector17-",System.StringComparison.OrdinalIgnoreCase));
        bool VoicePrefSafe=>!VoiceAutomation&&!verifying&&!SaveDisk.TestMode&&!Application.isBatchMode;
        void LoadVoicePrefs(){
            if(voicePrefsRead||!VoicePrefSafe)return;
            voiceAuto=PlayerPrefs.GetInt("s17.voice.vad",0)==1;
            float t=PlayerPrefs.GetFloat("s17.voice.threshold",VoiceGate.DefaultDb);
            voiceThreshold=float.IsNaN(t)?VoiceGate.DefaultDb:Mathf.Clamp(t,VoiceGate.MinDb,VoiceGate.MaxDb);
            lanVoiceMuted=PlayerPrefs.GetInt("s17.voice.muted",0)==1;voicePrefsRead=true;
        }
        void StoreVoicePrefs(){
            if(!VoicePrefSafe)return;
            PlayerPrefs.SetInt("s17.voice.vad",voiceAuto?1:0);PlayerPrefs.SetFloat("s17.voice.threshold",voiceThreshold);
            PlayerPrefs.SetInt("s17.voice.muted",lanVoiceMuted?1:0);PlayerPrefs.Save();
        }
        internal string VoiceHudLabel=>lanVoiceMuted?"МИКР. ВЫКЛ":lanVoiceLive?(LanActive?"МИКР. В ЭФИРЕ":"МИКР. СЛЫШНО"):
            Time.unscaledTime<lanFaultUntil?"МИКР. НЕДОСТУПЕН":lanMic?(voiceAuto?"МИКР. СЛУШАЕТ":"МИКР. ОТКРЫТ"):voiceAuto?"МИКР. НА ПАУЗЕ":"["+GameKeys.Label(KeyCode.V)+"] ГОЛОС";
        void DrawVoiceBadge(){
            if(!started||(!voiceAuto&&!lanMic&&!VoiceMimicConsent)||Event.current.type!=EventType.Repaint)return;
            // Keep the opt-in listening state visible even in on-session menus and with chat open.
            float x=16-uiPadX/uiScale,y=10-uiPadY/uiScale;
            Fill(new Rect(x,y,224,24),new Color(.024f,.04f,.035f,.93f));Fill(new Rect(x,y,3,24),lanVoiceLive?Signal:Moss);
            Label(x+9,y,211,24,VoiceHudLabel,small,lanVoiceLive?Signal:Ink);
            if(VoiceMimicConsent){Fill(new Rect(x,y+25,300,25),new Color(.024f,.04f,.035f,.93f));Fill(new Rect(x,y+25,3,25),Signal);Label(x+9,y+25,291,25,"939: фразы разрешены (F8 — выключить)",small,Signal);}
        }
        bool CloseVoiceSettings(){if(!voiceSettings)return false;voiceSettings=false;StoreVoicePrefs();return true;}
        void VoiceSettingsScreen(){
            LoadVoicePrefs();Frame("Микрофон","ГОЛОСОВОЙ ЧАТ  /  ЛОКАЛЬНЫЙ МИКРОФОН");
            Label(122,164,960,34,"Как включать микрофон",header);
            if(Button(122,222,426,50,"Удерживать ["+GameKeys.Label(KeyCode.V)+"]",!voiceAuto)&&voiceAuto){
                SuspendNoiseCapture();voiceAuto=false;StoreVoicePrefs();
            }
            if(Button(570,222,508,50,"По громкости голоса",voiceAuto)&&!voiceAuto){
                voiceAuto=true;StoreVoicePrefs();
            }
            Label(122,298,995,64,"В авторежиме игра локально слушает микрофон, пока вы в экспедиции и окно активно. Звук выше порога, в том числе фоновый шум, слышат игроки рядом. В одиночной игре звук остаётся на этом ПК. Запись не сохраняется.",body);
            Label(122,377,428,32,"Порог срабатывания: "+Mathf.RoundToInt(voiceThreshold)+" дБ",text);
            voiceThreshold=Mathf.Round(GUI.HorizontalSlider(new Rect(567,387,510,25),voiceThreshold,VoiceGate.MinDb,VoiceGate.MaxDb));
            Label(565,410,266,25,"Тише · выше чувствительность",small,Muted);
            Label(857,410,230,25,"Громче · меньше шума",small,Muted);
            Label(122,459,982,42,!started?"Микрофон не используется в главном меню.":LanVoiceStatus+(lanMic?"   /   "+Mathf.RoundToInt(voiceMeter)+" дБ":""),text,lanVoiceLive?Signal:Moss);
            if(Button(122,515,509,44,(lanVoiceMuted?"Включить":"Заглушить")+" голос ["+GameKeys.Label(KeyCode.F8)+"]",lanVoiceMuted))ToggleLanVoiceMute();
            if(started&&Button(650,515,428,44,VoiceMimicConsent?"939: остановить и удалить фразы":"939: разрешить короткие фразы",VoiceMimicConsent)){
                if(VoiceMimicConsent)Disable939Voice();else mimicConfirm=true;
            }
            if(mimicConfirm&&!VoiceMimicConsent){
                Label(380,563,698,65,"Фразы 1–3 с из передаваемого чата; могут звучать рядом с 939. Только память игры, не файлы. До 45 с, до смены или отзыва. F8 отключает и удаляет.",small,Signal);
                if(Button(380,630,330,42,"Согласен: разрешить")){Enable939Voice();mimicConfirm=false;}
                if(Button(720,630,330,42,"Отмена"))mimicConfirm=false;
            }
            if(Button(122,587,240,46,"Готово",true)){mimicConfirm=false;CloseVoiceSettings();}
        }
    }
}
