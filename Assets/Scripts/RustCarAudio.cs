using UnityEngine;

/// <summary>One spatial recording rig per physical vehicle or bounded network proxy.
/// No synthesized loops, radio playback or microphone input are owned by this component.</summary>
[DisallowMultipleComponent]
public sealed class RustCarAudio : MonoBehaviour
{
    public const float NearDistance = 3f, FarDistance = 60f, MinPitch = .85f, MaxPitch = 2.1f;
    public const float ImpactCooldown = .25f, MotorFadeTime = .3f, SlipThreshold = .22f;
    const float IdleRpm = 900f, RedlineRpm = 6300f;
    RustCarController controller;
    bool managed, requestedRunning, loopsPlaying, skidPlaying;
    float requestedSpeed, requestedThrottle, impactAfter, skidVolume;
    public AudioSource EngineIdle { get; private set; }
    public AudioSource EngineHigh { get; private set; }
    public AudioSource TireSkid { get; private set; }
    public AudioSource Impact { get; private set; }
    public AudioSource HeadlightClick { get; private set; }
    public bool EngineRunning { get; private set; }
    public float EngineRpm { get; private set; } = IdleRpm;
    public float Slip { get; private set; }
    public int ImpactPlayCount { get; private set; }
    public int HeadlightPlayCount { get; private set; }

    void Awake()
    {
        controller = GetComponent<RustCarController>();
    }

    void OnEnable()
    {
        if (controller) controller.HeadlightsToggled += HeadlightToggled;
        if (managed && requestedRunning) ApplyState(true, true);
    }

    void OnDisable()
    {
        if (controller) controller.HeadlightsToggled -= HeadlightToggled;
        StopAll();
    }

    /// <summary>Transfers engine lifecycle ownership to the Expedition seat/remote proxy.
    /// The same physical rig remains on the pickup; a second set of sources is never constructed.</summary>
    public void SetManaged(bool value)
    {
        if (managed == value) return;
        managed = value;
        requestedRunning = false;
        requestedSpeed = requestedThrottle = 0f;
        StopAll();
    }

    /// <summary>Drive the recorded engine from the local seat or the existing bounded network pose.
    /// Real WheelCollider RPM takes precedence whenever this rig owns an active physical pickup.</summary>
    public void SetMotor(bool running, float speed, float throttle = 0f)
    {
        if (!managed) SetManaged(true);
        requestedRunning = running;
        requestedSpeed = float.IsFinite(speed) ? speed : 0f;
        requestedThrottle = float.IsFinite(throttle) ? Mathf.Clamp01(Mathf.Abs(throttle)) : 0f;
        if (!running)
        {
            StopLoops();
            return;
        }
        if (isActiveAndEnabled && !EngineRunning) ApplyState(true, true);
    }

    void EnsureSources()
    {
        if (EngineIdle) return;
        var recordings = RustRecordedAudioBank.Current;
        // Local positions are in the pickup's coordinates; network/old cars use their existing speaker transform.
        Vector3 engine = controller ? new Vector3(0f, .20f, .62f) : Vector3.zero;
        Vector3 tires = controller ? new Vector3(0f, -.34f, -.40f) : Vector3.zero;
        Vector3 dashboard = controller ? new Vector3(-.25f, .55f, .08f) : Vector3.zero;
        EngineIdle = Source("Recorded engine idle", engine, recordings ? recordings.EngineIdle : null, true, 116);
        EngineHigh = Source("Recorded engine high", engine, recordings ? recordings.EngineHigh : null, true, 117);
        TireSkid = Source("Recorded tire skid", tires, recordings ? recordings.TireSkid : null, true, 122);
        Impact = Source("Recorded impact", Vector3.zero, recordings ? recordings.CrashImpact : null, false, 100);
        HeadlightClick = Source("Recorded headlight switch", dashboard, recordings ? recordings.HeadlightSwitch : null, false, 104);
    }

    AudioSource Source(string label, Vector3 local, AudioClip clip, bool loop, int priority)
    {
        var anchor = new GameObject(label);
        anchor.transform.SetParent(transform, false);
        anchor.transform.localPosition = local;
        var source = anchor.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 1f;
        source.minDistance = NearDistance;
        source.maxDistance = FarDistance;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f; // Do not bend the engine beyond the specified RPM pitch range.
        source.priority = priority;
        source.volume = loop ? 0f : 1f;
        return source;
    }

    static void PlayLoop(AudioSource source)
    {
        if (source && source.clip) source.Play();
    }

    static void Stop(AudioSource source)
    {
        if (source) source.Stop();
    }

    void StopLoops()
    {
        Stop(EngineIdle); Stop(EngineHigh); Stop(TireSkid);
        EngineRunning = loopsPlaying = skidPlaying = false;
        Slip = skidVolume = 0f;
        EngineRpm = IdleRpm;
        if (EngineIdle) EngineIdle.volume = 0;
        if (EngineHigh) EngineHigh.volume = 0;
        if (TireSkid) TireSkid.volume = 0;
    }

    void StopAll()
    {
        StopLoops();
        Stop(Impact); Stop(HeadlightClick);
    }

    /// <summary>For legacy cars and remote poses no WheelCollider RPM is transmitted; estimate
    /// motor load locally from their existing speed/throttle fields without a network format change.</summary>
    static float EstimatedRpm(float speed, float throttle)
    {
        float speedFraction = Mathf.Clamp01(Mathf.Abs(speed) / 22.8f);
        return Mathf.Lerp(IdleRpm, RedlineRpm, Mathf.Clamp01(speedFraction * .84f + throttle * .16f));
    }

    void Update()
    {
        bool running = managed ? requestedRunning : controller && controller.isActiveAndEnabled;
        if (!running)
        {
            if (EngineRunning) StopLoops();
            return;
        }
        ApplyState(true, false);
    }

    void ApplyState(bool running, bool immediate)
    {
        if (!running || !isActiveAndEnabled) return;
        EnsureSources();
        bool physical = controller && controller.isActiveAndEnabled;
        float throttle = physical ? controller.AudioThrottle : requestedThrottle;
        float actual = physical ? Mathf.Clamp(Mathf.Max(IdleRpm, controller.Rpm), IdleRpm, RedlineRpm)
                                : EstimatedRpm(requestedSpeed, throttle);
        float dt = Time.unscaledDeltaTime;
        EngineRpm = immediate ? actual : Mathf.MoveTowards(EngineRpm, actual, (RedlineRpm - IdleRpm) / MotorFadeTime * dt);
        float rpmFraction = Mathf.InverseLerp(IdleRpm, RedlineRpm, EngineRpm);
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1400f, 4200f, EngineRpm));
        float pitch = Mathf.Lerp(MinPitch, MaxPitch, rpmFraction);
        // Equal-power blend, avoiding the abrupt level jumps caused by switching whole recordings.
        float gain = (.34f + .12f * rpmFraction + .08f * throttle) * Sector17.RustCategoryVolume.Vehicle;
        if (controller is RustVehiclePhysics fleet) pitch *= fleet.pitchScale;
        EngineIdle.pitch = EngineHigh.pitch = pitch;
        EngineIdle.volume = gain * Mathf.Cos(blend * Mathf.PI * .5f);
        EngineHigh.volume = gain * Mathf.Sin(blend * Mathf.PI * .5f);
        EngineRunning = true;
        if (!loopsPlaying)
        {
            PlayLoop(EngineIdle); PlayLoop(EngineHigh);
            loopsPlaying = true;
        }

        // A wheel in the air or an old kinematic/remote car never fabricates skid noise.
        float slip = 0f;
        if (physical && controller.TryGetTireSlip(out float groundSlip)) slip = groundSlip;
        Slip = Mathf.MoveTowards(Slip, slip, 6f * dt);
        float targetSkid = .50f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SlipThreshold, .90f, Slip));
        skidVolume = immediate ? targetSkid : Mathf.MoveTowards(skidVolume, targetSkid, 2f * dt);
        TireSkid.volume = skidVolume * Sector17.RustCategoryVolume.Vehicle;
        TireSkid.pitch = Mathf.Lerp(.9f, 1.18f, Mathf.Clamp01(Slip));
        if (skidVolume > .008f && !skidPlaying && TireSkid.clip)
        { TireSkid.Play(); skidPlaying = true; }
        else if (skidVolume <= .003f && skidPlaying)
        { TireSkid.Stop(); skidPlaying = false; }
    }

    /// <summary>One real crash at significant relative speed, with a shared 250 ms refractory interval.
    /// Legacy kinematic cars call the same gate with the actual speed at their swept collision.</summary>
    public bool PlayImpact(float relativeSpeed)
    {
        if (!isActiveAndEnabled || !float.IsFinite(relativeSpeed) || relativeSpeed < 1.75f ||
            Time.unscaledTime < impactAfter) return false;
        EnsureSources();
        if (!Impact.clip) return false;
        impactAfter = Time.unscaledTime + ImpactCooldown;
        Impact.PlayOneShot(Impact.clip, Sector17.RustCategoryVolume.Vehicle * Mathf.Lerp(.22f, .92f, Mathf.InverseLerp(1.75f, 18f, relativeSpeed)));
        ImpactPlayCount++;
        return true;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (controller && collision != null) PlayImpact(collision.relativeVelocity.magnitude);
    }

    // Subscribed only to the actual toggle method, never to brake lights, startup or seat resets.
    void HeadlightToggled()
    {
        if (!isActiveAndEnabled) return;
        EnsureSources();
        if (!HeadlightClick.clip) return;
        HeadlightClick.PlayOneShot(HeadlightClick.clip, .74f * Sector17.RustCategoryVolume.Vehicle);
        HeadlightPlayCount++;
    }
}
