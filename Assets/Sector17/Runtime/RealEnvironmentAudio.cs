using UnityEngine;

namespace Sector17
{
    /// <summary>Recorded outdoor ambience, deliberately separate from interior hum and voice/radio.</summary>
    public static class RealEnvironmentAudio
    {
        static readonly System.Collections.Generic.List<AudioSource> fires=new System.Collections.Generic.List<AudioSource>();
        internal static void RefreshFireGain(float gain)
        {
            for(int i=fires.Count-1;i>=0;i--){if(!fires[i])fires.RemoveAt(i);else fires[i].volume=.35f*gain;}
        }
        public const float FireNearDistance = 2f, FireFarDistance = 15f;
        internal static bool FireSourceRegistered(AudioSource source)
        {
            foreach(var registered in fires)if(object.ReferenceEquals(registered,source))return true;
            return false;
        }
        internal static void DetachFire(AudioSource source)
        {
            for(int i=fires.Count-1;i>=0;i--)
                if(!fires[i]||object.ReferenceEquals(fires[i],source))fires.RemoveAt(i);
        }

        public static AudioSource AttachFire(Transform flame)
        {
            if (!flame) return null;
            // Each flame is a persistent on/off object. Reuse its one source on relight/resume.
            var source=flame.GetComponent<AudioSource>();if(!source)source=flame.gameObject.AddComponent<AudioSource>();
            var bank = RustRecordedAudioBank.Current;
            source.clip = bank ? bank.CampfireCrackle : null;
            source.loop = true;
            source.playOnAwake = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = FireNearDistance;
            source.maxDistance = FireFarDistance;
            source.dopplerLevel = 0f;
            for(int i=fires.Count-1;i>=0;i--)if(!fires[i])fires.RemoveAt(i);
            if(!fires.Contains(source))fires.Add(source);
            source.volume = .35f * RustCategoryVolume.Environment;
            source.priority = 132;
            if (flame.gameObject.activeInHierarchy && source.clip && !source.isPlaying) source.Play();
            return source;
        }

        internal static AudioSource CreateNightWind(Transform parent)
        {
            var anchor = new GameObject("Recorded night wind");
            anchor.transform.SetParent(parent, false);
            var source = anchor.AddComponent<AudioSource>();
            var bank = RustRecordedAudioBank.Current;
            source.clip = bank ? bank.NightWindAmbience : null;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f; // Diffuse environment bed, not a wind source chasing the listener.
            source.dopplerLevel = 0f;
            source.priority = 182;
            source.volume = 0f;
            return source;
        }
    }

    internal sealed partial class SectorGame
    {
        AudioSource nightWind;
        internal AudioSource NightWind => nightWind;
        bool windPlaying;

        internal void UpdateNightWind(bool target,float exterior=1f)
        {
            target=target&&exterior>.01f;
            if (!nightWind)
            {
                if (!target) return;
                nightWind = RealEnvironmentAudio.CreateNightWind(transform);
            }
            if (!nightWind.clip) return;
            if (target && !windPlaying)
            {
                nightWind.Play();
                windPlaying = true;
            }
            nightWind.volume = Mathf.MoveTowards(nightWind.volume, target ? .22f*RustCategoryVolume.Environment*Mathf.Clamp01(exterior) : 0f, .48f * Time.unscaledDeltaTime);
            if (!target && windPlaying && nightWind.volume <= .001f)
            {
                nightWind.Stop();
                windPlaying = false;
            }
        }

        void StopNightWind()
        {
            if (nightWind) { nightWind.Stop(); nightWind.volume = 0f; }
            windPlaying = false;
        }
    }
}
