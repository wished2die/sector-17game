using UnityEngine;

/// <summary>One build-time reference bank for the seven licensed recordings. Audio files remain in Assets/Audio.</summary>
public sealed class RustRecordedAudioBank : ScriptableObject
{
    [SerializeField] AudioClip engineIdle, engineHigh, tireSkid, crashImpact, headlightSwitch;
    [SerializeField] AudioClip nightWindAmbience, campfireCrackle;
    static RustRecordedAudioBank cached;
    static uint warned;
    static bool missingBankWarned;

    public static RustRecordedAudioBank Current
    {
        get
        {
            if (!cached) cached = Resources.Load<RustRecordedAudioBank>("Sector17/RustRecordedAudioBank");
            if (!cached && !missingBankWarned)
            {
                missingBankWarned = true;
                Debug.LogWarning("Recorded audio bank is missing; the new vehicle and environmental sounds will remain silent.");
            }
            return cached;
        }
    }

    AudioClip Require(AudioClip clip, int index, string label)
    {
        uint bit = 1u << index;
        if (!clip && (warned & bit) == 0)
        {
            warned |= bit;
            Debug.LogWarning("Missing real recording: " + label + ". This source will remain silent.");
        }
        return clip;
    }

    public AudioClip EngineIdle => Require(engineIdle, 0, "engine_idle");
    public AudioClip EngineHigh => Require(engineHigh, 1, "engine_high");
    public AudioClip TireSkid => Require(tireSkid, 2, "tire_skid");
    public AudioClip CrashImpact => Require(crashImpact, 3, "crash_impact");
    public AudioClip HeadlightSwitch => Require(headlightSwitch, 4, "headlight_switch");
    public AudioClip NightWindAmbience => Require(nightWindAmbience, 5, "night_wind_ambience");
    public AudioClip CampfireCrackle => Require(campfireCrackle, 6, "campfire_crackle");
}
