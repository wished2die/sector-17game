using UnityEngine;

/// <summary>Axles run front to back in left/right pairs. Ratios include the final drive.</summary>
public sealed class RustVehiclePhysics : RustCarController
{
    public enum DriveLayout { All, Front, Rear }
    public string vehicleName;
    public DriveLayout drivetrain;
    [Min(100)] public float mass = 1800;
    [Min(1)] public float maxMotorTorque = 330, maxSpeedKmh = 112;
    public float[] gearRatios = { 41, 28, 19, 13, 9 };
    [Min(.05f)] public float suspensionDistance = .28f;
    [Min(1)] public float springForce = 43500, damperForce = 5100, rollStiffness = 11200;
    [Range(.2f,3)] public float frontGrip = 1.4f, rearGrip = 1.4f;
    [Range(1,12)] public float launchAcceleration=6;
    [Range(15,48)] public float lockAngle = 34;
    [Range(.5f,1.5f)] public float pitchScale = 1;
    public Vector3 driverEye, bodySize, centreOfMass;
    public bool reinforcedRam;
    public Light[] auxiliary;
    Vector3 preImpact;
    public bool Powered(int index) => drivetrain == DriveLayout.All || (index < 2) == (drivetrain == DriveLayout.Front);
    public int PoweredCount(int total) => drivetrain == DriveLayout.All ? total : drivetrain == DriveLayout.Front ? 2 : total - 2;
    public void Tune(Rigidbody rb, WheelCollider[] contacts)
    {
        rb.mass = mass;
        rb.centerOfMass = centreOfMass;
        for (int i=0;i<contacts.Length;i++)
        {
            var wheel=contacts[i];
            wheel.suspensionDistance=suspensionDistance;
            wheel.suspensionSpring=new JointSpring {spring=springForce,damper=damperForce,targetPosition=.5f};
            var friction=wheel.sidewaysFriction;
            friction.stiffness=i<2 ? frontGrip : rearGrip;
            wheel.sidewaysFriction=friction;
        }
    }
    protected override void Awake()
    {
        base.Awake();
        Tune(body,wheels);
        SetDriver(false);
    }
    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        preImpact=body.linearVelocity;
    }
    // Preserve momentum only on frontal hits against movable light debris.
    void OnCollisionEnter(Collision hit)
    {
        if (!reinforcedRam || !hit.rigidbody || hit.rigidbody.isKinematic ||
            hit.rigidbody.mass>mass*.35f || hit.contactCount==0 || body.isKinematic) return;
        var forward=transform.forward;
        if (Vector3.Dot(hit.GetContact(0).normal,forward)>-.65f) return;
        float speed=Vector3.Dot(preImpact,forward);
        if (speed>3) body.AddForce(forward*Mathf.Clamp(speed-ForwardSpeed,0,speed),ForceMode.VelocityChange);
    }
}
