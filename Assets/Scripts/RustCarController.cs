using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public class RustCarController : MonoBehaviour
{
    [Header("Axle pairs, front to rear (left, right)")]
    [SerializeField] protected WheelCollider[] wheels;
    [SerializeField] Transform[] wheelMeshes;
    [SerializeField] Transform steeringWheel;
    [Header("Lighting")]
    [SerializeField] Light[] headlights;
    [SerializeField] Light[] brakeLights;
    [SerializeField] Renderer[] lenses;
    [SerializeField] Renderer chassis;
    [SerializeField] Material lensOn, lensOff, stopOn, stopOff;
    [Header("Drivetrain")]
    [SerializeField, Range(75, 85)] float topSpeed = 82;
    [SerializeField] float antiRoll = 9400;
    [SerializeField] AnimationCurve torque = new AnimationCurve(
        new Keyframe(900, 135), new Keyframe(2600, 198),
        new Keyframe(3900, 211), new Keyframe(5500, 155), new Keyframe(6300, 0));

    // Overall ratios including the final drive. First two gears favour traction.
    static readonly float[] Ratios = { 48.75f, 32.5f, 22.5f, 16.25f, 12.5f };
    static readonly Vector3 Column = new Vector3(0, .39f, -.921f).normalized;
    protected Rigidbody body;
    RustVehiclePhysics profile;
    float[] Gears => profile ? profile.gearRatios : Ratios;
    Quaternion wheelRest, flipFrom, flipTo;
    Vector3 flipOrigin;
    float steerInput, pedal, steering, shiftDelay, stoppedTime, flipTime;
    bool handbrake, reverse, lights, braking, pushing;
    int gear;
    public int Gear => reverse ? -1 : gear + 1;
    public float Rpm { get; private set; }
    public float SpeedKmh => body.linearVelocity.magnitude * 3.6f;
    public float ForwardSpeed => Vector3.Dot(body.linearVelocity, transform.forward);
    public bool IsPushing => pushing;
    public bool HeadlightsOn => lights;
    public bool HandbrakeOn => handbrake;
    public float AudioThrottle => handbrake ? 0f : Mathf.Abs(pedal);
    public event System.Action HeadlightsToggled;

    /// <summary>Grounded WheelHit data only; airborne or disabled wheels never create skid sound.</summary>
    public bool TryGetTireSlip(out float maxSlip)
    {
        maxSlip = 0f;
        bool grounded = false;
        if (wheels == null || !isActiveAndEnabled) return false;
        foreach (var wheel in wheels)
        {
            if (!wheel || !wheel.enabled || !wheel.GetGroundHit(out var hit)) continue;
            grounded = true;
            maxSlip = Mathf.Max(maxSlip, Mathf.Max(Mathf.Abs(hit.sidewaysSlip), .72f * Mathf.Abs(hit.forwardSlip)));
        }
        return grounded;
    }

    /// <summary>The only headlight toggle event; brake lights and seat resets do not click.</summary>
    public void ToggleHeadlights()
    {
        if (!isActiveAndEnabled) return;
        SetLights(!lights, braking);
        HeadlightsToggled?.Invoke();
    }
    public Transform SteeringWheel => steeringWheel;
    public Transform[] WheelMeshes => wheelMeshes;
    bool externalInput;
    int inputFrame;

    // The test range reads the keyboard directly. In Expedition the seat owns input.
    public void SetDriver(bool occupied)
    {
        var audio = GetComponent<RustCarAudio>();
        if (audio) audio.SetManaged(true);
        externalInput = true;
        pedal = steerInput = steering = stoppedTime = shiftDelay = 0;
        reverse = handbrake = pushing = false;
        gear = 0;
        if (!body.isKinematic)
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        if (!occupied)
        {
            // Finish interpolation before detaching the driver and recording the parking pose.
            body.interpolation = RigidbodyInterpolation.None;
            transform.SetPositionAndRotation(body.position, body.rotation);
        }
        else body.interpolation = RigidbodyInterpolation.Interpolate;
        body.isKinematic = !occupied;
        foreach (var wheel in wheels)
        {
            wheel.motorTorque = wheel.brakeTorque = wheel.steerAngle = 0;
            wheel.enabled = occupied;
        }
        steeringWheel.localRotation = wheelRest;
        SetLights(false, false);
        enabled = occupied;
        if (occupied){Sector17.RustRoadRollingAudio.Attach(this,wheels);body.WakeUp();}
    }

    public void Drive(Vector2 input, bool brake, bool toggleLights, bool push)
    {
        if (!enabled || !externalInput) return;
        inputFrame = Time.frameCount;
        pedal = Mathf.Clamp(input.y, -1, 1);
        steerInput = Mathf.Clamp(input.x, -1, 1);
        handbrake = brake;
        if (toggleLights) ToggleHeadlights();
        if (push) BeginPush();
    }

    protected virtual void Awake()
    {
        profile = this as RustVehiclePhysics;
        body = GetComponent<Rigidbody>();
        body.centerOfMass = new Vector3(0, -.56f, .125f);
        // Keep wheels outside the nonuniformly scaled body shell so steering and spin
        // never shear their geometry. Preserve each tire's enlarged mesh and pivot.
        foreach (var mesh in wheelMeshes) mesh.SetParent(transform, true);
        wheelRest = steeringWheel.localRotation;
        wheels[0].ConfigureVehicleSubsteps(5, 6, 3);
        lights = headlights[0].enabled;
        SetLights(lights, false);
        if (!GetComponent<RustCarAudio>()) gameObject.AddComponent<RustCarAudio>();
        // Physical wheel audio belongs to the actual wheel controller, not an engine/remote speaker.
        Sector17.RustRoadRollingAudio.Attach(this,wheels);
    }

    void Update()
    {
        if (externalInput || Time.timeScale == 0) return;
        bool toggle = false, push = false;
        pedal = steerInput = 0;
        handbrake = false;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            pedal = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
            steerInput = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
            handbrake = k.spaceKey.isPressed;
            toggle = k.fKey.wasPressedThisFrame;
            push = k.rKey.wasPressedThisFrame;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        pedal = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
        steerInput = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
        handbrake = Input.GetKey(KeyCode.Space);
        toggle = Input.GetKeyDown(KeyCode.F);
        push = Input.GetKeyDown(KeyCode.R);
#endif
        if (toggle) ToggleHeadlights();
        if (push) BeginPush();
    }

    protected virtual void FixedUpdate()
    {
        // A chat or menu can suspend the driver while the world keeps simulating.
        if (externalInput && Time.frameCount - inputFrame > 1)
        {
            pedal = steerInput = 0;
            handbrake = true;
        }
        float dt = Time.fixedDeltaTime;
        if (pushing)
        {
            MoveUpright(dt);
            return;
        }

        float forward = Vector3.Dot(body.linearVelocity, transform.forward);
        float speed = Mathf.Abs(forward) * 3.6f;
        float maxSpeed=profile ? profile.maxSpeedKmh : topSpeed;
        float limit = Mathf.Lerp(profile ? profile.lockAngle : 34, profile ? 9 : 14, speed / maxSpeed);
        steering = Mathf.MoveTowards(steering, steerInput * limit, 106 * dt);
        wheels[0].steerAngle = wheels[1].steerAngle = steering;

        // Brake to rest before engaging the opposite direction, including on slopes.
        bool changing = pedal != 0 && ((pedal < 0) != reverse || pedal * forward < -.12f);
        stoppedTime = changing && body.linearVelocity.sqrMagnitude < .0144f ? stoppedTime + dt : 0;
        if (stoppedTime >= .16f && !handbrake)
        {
            reverse = pedal < 0;
            gear = 0;
            stoppedTime = 0;
            changing = false;
        }
        bool stop = handbrake || changing;
        bool stopLamp=stop || (profile && pedal<0);
        if (braking != stopLamp) SetLights(lights, stopLamp);

        float wheelRpm = 0;
        int powered=profile ? profile.PoweredCount(wheels.Length) : wheels.Length;
        for (int i=0;i<wheels.Length;i++)
            if (!profile || profile.Powered(i)) wheelRpm += Mathf.Abs(wheels[i].rpm) / powered;
        float ratio = reverse ? 42.5f : Gears[gear];
        Rpm = Mathf.Clamp(wheelRpm * ratio, 900, 6300);
        shiftDelay -= dt;
        if (!reverse && shiftDelay <= 0)
        {
            int old = gear;
            if (Rpm > 5100 && gear < Gears.Length - 1) gear++;
            else if (Rpm < 2450 && gear > 0) gear--;
            if (old != gear) shiftDelay = .38f;
            ratio = Gears[gear];
        }

        float taper = Mathf.Clamp01(((reverse ? 21 : maxSpeed) - speed) / 4);
        float drive = stop ? 0 : pedal * torque.Evaluate(Rpm) * ratio * .86f * (profile ? profile.maxMotorTorque / (211f * powered) : .32f) * taper;
        if (profile)
        {
            // Limit wheelspin at launch without tying engine power to the number of axles.
            float traction=profile.mass*profile.launchAcceleration*wheels[0].radius/powered;
            drive=Mathf.Clamp(drive,-traction,traction);
        }
        if (shiftDelay > .26f) drive *= .35f;
        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            w.motorTorque = !profile || profile.Powered(i) ? drive : 0;
            w.brakeTorque = handbrake && i >= 2 ? 8200 : changing ? 3900 : 0;
            if (i < 2) continue;
            var grip = w.sidewaysFriction;
            float target = handbrake ? .62f : profile ? profile.rearGrip : 1.35f;
            if (grip.stiffness != target)
            {
                grip.stiffness = Mathf.MoveTowards(grip.stiffness, target, 4.5f * dt);
                w.sidewaysFriction = grip;
            }
        }
        for (int i=0;i+1<wheels.Length;i+=2) Stabilize(wheels[i],wheels[i+1]);
    }

    static float Compression(WheelCollider w)
    {
        if (!w.GetGroundHit(out var hit)) return 0;
        float extension = -w.transform.InverseTransformPoint(hit.point).y - w.radius;
        return 1 - Mathf.Clamp01(extension / w.suspensionDistance);
    }

    void Stabilize(WheelCollider left, WheelCollider right)
    {
        Vector3 force = transform.up * ((Compression(left) - Compression(right)) * (profile ? profile.rollStiffness : antiRoll));
        if (left.isGrounded) body.AddForceAtPosition(force, left.transform.position);
        if (right.isGrounded) body.AddForceAtPosition(-force, right.transform.position);
    }

    void LateUpdate()
    {
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i].GetWorldPose(out var position, out var rotation);
            wheelMeshes[i].SetPositionAndRotation(position, rotation);
        }
        var target = wheelRest * Quaternion.AngleAxis(steering * 7.5f, profile ? new Vector3(0,.352f,-.936f) : Column);
        steeringWheel.localRotation = Quaternion.Slerp(steeringWheel.localRotation, target,
            1 - Mathf.Exp(-14 * Time.deltaTime));
    }

    void SetLights(bool front, bool back)
    {
        lights = front;
        braking = back;
        foreach (var l in headlights) l.enabled = front;
        if (profile && profile.auxiliary!=null) foreach(var l in profile.auxiliary) l.enabled=front;
        foreach (var l in brakeLights) l.enabled = back;
        foreach (var lens in lenses) Swap(lens, lensOn, lensOff, front);
        Swap(chassis, stopOn, stopOff, back);
    }

    static void Swap(Renderer mesh, Material on, Material off, bool lit)
    {
        var slots = mesh.sharedMaterials;
        int index = System.Array.IndexOf(slots, lit ? off : on);
        if (index < 0) return;
        slots[index] = lit ? on : off;
        mesh.sharedMaterials = slots;
    }

    void BeginPush()
    {
        if (pushing || (SpeedKmh > 5 && transform.up.y > .35f)) return;
        Vector3 heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (heading.sqrMagnitude < .01f) heading = Vector3.Cross(transform.right, Vector3.up);
        flipFrom = body.rotation;
        flipTo = Quaternion.LookRotation(heading, Vector3.up);
        flipOrigin = body.position;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        pushing = true;
        flipTime = 0;
        foreach (var w in wheels) w.motorTorque = w.brakeTorque = 0;
    }

    void MoveUpright(float dt)
    {
        flipTime += dt;
        float t = Mathf.SmoothStep(0, 1, flipTime / .88f);
        body.MoveRotation(Quaternion.Slerp(flipFrom, flipTo, t));
        body.MovePosition(flipOrigin + Vector3.up * (.425f * t + 1.0875f * Mathf.Sin(Mathf.PI * t)));
        if (flipTime < .88f) return;
        body.isKinematic = pushing = reverse = false;
        body.rotation = flipTo;
        body.position = flipOrigin + Vector3.up * .425f;
        body.AddForce(flipTo * Vector3.forward * 1.65f, ForceMode.VelocityChange);
        gear = 0;
    }

    void OnDisable()
    {
        if (!body) return;
        if (pushing) body.isKinematic = pushing = false;
        foreach (var w in wheels) w.motorTorque = w.brakeTorque = 0;
    }
}
