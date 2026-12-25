using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Sector17
{
    /// <summary>Shared, on-demand, credited UI resources. No per-frame lookups or generated audio.</summary>
    public static class RustUITheme
    {
        private const string Root = "Sector17/RustStyle/";
        private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>(16);
        private static Font font;
        private static TMP_FontAsset typeface;
        private static Texture2D grain;
        private static Sprite grainSprite;
        private static AudioClip clickClip, hoverClip;
        private static float lastHover = -1f;
        public static Font LegacyFont => font ? font : (font = Resources.Load<Font>(Root + "Fonts/RobotoCondensed"));
        public static TMP_FontAsset Typeface
        {
            get {
                if (!typeface && LegacyFont && Shader.Find("TextMeshPro/Mobile/Distance Field")){
                    typeface = TMP_FontAsset.CreateFontAsset(LegacyFont);
                    if(typeface){typeface.name="Sector17 Roboto Condensed Medium";typeface.TryAddCharacters("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyzАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя…—–·×°/%!?[]()");}
                }
                return typeface;
            }
        }
        public static Sprite Icon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!Icons.TryGetValue(id, out var result))
                Icons[id] = result = Resources.Load<Sprite>(Root + "Icons/" + id);
            return result;
        }
        public static Texture2D Grain => grain ? grain : (grain = Resources.Load<Texture2D>(Root + "Textures/metal-grain"));
        public static Sprite GrainSprite => grainSprite ? grainSprite : (grainSprite = Resources.Load<Sprite>(Root + "Textures/metal-grain"));
        public static void PlayFeedback(AudioSource source, bool hover)
        {
            if (!source || !source.isActiveAndEnabled || (hover && Time.unscaledTime < lastHover + .085f)) return;
            if (hover) lastHover = Time.unscaledTime;
            if (hover && !hoverClip) hoverClip = Resources.Load<AudioClip>(Root + "Audio/hover");
            if (!hover && !clickClip) clickClip = Resources.Load<AudioClip>(Root + "Audio/click");
            var clip = hover ? hoverClip : clickClip;
            if (clip) source.PlayOneShot(clip, hover ? .18f : .45f);
        }
    }
}