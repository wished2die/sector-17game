using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        internal const string PickupId = "car/rustcar";
        internal const int PickupStyle = 2;
        // Visual dimensions: about 5.25 m long, 2.15 m wide, 2.06 m tall.
        internal static readonly Vector3 PickupScale = new Vector3(1.08f, 1.25f, 1.25f);
        internal const float PickupRideHeight = 1.15f;
        internal const float PickupMargin = 3f;
        internal const int PickupScaleVersion = 1;

        void ParkPickup(Transform garage, ExpeditionSave state)
        {
            var record = state.vehicles.Find(v => v != null && v.id == PickupId);
            // The starter jeep keeps its own bay and save slot.
            var point = new Vector3(9.3f, Ground(9.3f, 13.1f) + PickupRideHeight, 13.1f);
            var rotation = Quaternion.Euler(0, 180, 0);
            if (record != null && AllowsExteriorPoint(record.position, 2.65f) &&
                Mathf.Abs(record.position.y) < 1000 && Mathf.Abs(record.yaw) <= 360 &&
                Mathf.Abs(record.position.x) < 100000 && Mathf.Abs(record.position.z) < 100000)
            {
                point = record.position;
                rotation = Quaternion.Euler(record.pickupTilt.x, record.yaw, record.pickupTilt.y);
                // v0.44 saved the smaller truck's rigidbody origin. Raise it once,
                // keeping its parking coordinates, tilt and radio; avoid sinking its new wheels.
                if (record.pickupScaleVersion < PickupScaleVersion)
                {
                    point.y += PickupRideHeight - .92f;
                    if (WorldBounds.Enabled(WorldLayoutVersion))
                    {
                        var clamped = WorldBounds.Clamp(point, PickupMargin);
                        clamped.y += Ground(clamped.x, clamped.z) - Ground(point.x, point.z);
                        point = clamped;
                    }
                    record.position = point;
                    record.pickupScaleVersion = PickupScaleVersion;
                }
            }
            if (record == null && OldCarInPickupBay(state, point))
            {
                // Older saves can have another car in the newly introduced bay. Never move it.
                Physics.SyncTransforms();
                bool found = false;
                for (int ring = 0; ring <= 4 && !found; ring++)
                for (int z = -ring; z <= ring && !found; z++)
                for (int x = -ring; x <= ring && !found; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                    float px = 13.1f + x * 4.5f, pz = 13.1f + z * 6.5f;
                    var candidate = new Vector3(px, Ground(px, pz), pz);
                    if (OldCarInPickupBay(state, candidate) || !AllowsExteriorPoint(candidate, PickupMargin) ||
                        !game.TrySummonPose(candidate, 180f, out var surface, out var tilt, true)) continue;
                    point = surface + tilt * Vector3.up * (PickupRideHeight - .035f);
                    rotation = tilt;
                    found = true;
                }
                if (!found)
                {
                    Debug.LogWarning("Starting post: no safe bay for the new pickup; existing vehicles left untouched.");
                    return;
                }
                var euler = rotation.eulerAngles;
                record = new VehicleRecord { id = PickupId, position = point, yaw = euler.y,
                    pickupTilt = new Vector2(euler.x, euler.z), pickupScaleVersion = PickupScaleVersion };
                state.vehicles.Add(record);
            }
            CreatePickup(garage, point, rotation, PickupId, record, false);
        }

        // Test an axis-aligned starter bay against old save records even before their sectors load.
        static bool OldCarInPickupBay(ExpeditionSave state, Vector3 bay)
        {
            foreach (var v in state.vehicles)
            {
                if (v == null || v.id == PickupId || !(Mathf.Abs(v.yaw) <= 360f) ||
                    !(Mathf.Abs(v.position.y - bay.y) < 3f)) continue;
                float a = v.yaw * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
                if (Mathf.Abs(v.position.x - bay.x) < 1.16f + c * 1.02f + s * 2.14f &&
                    Mathf.Abs(v.position.z - bay.z) < 2.76f + s * 1.02f + c * 2.14f) return true;
            }
            return false;
        }

        SketchDriveCar CreatePickup(Transform parent, Vector3 position, Quaternion rotation,
            string id, VehicleRecord record, bool temporary)
        {
            var prefab = Resources.Load<GameObject>("Sector17/RustCar");
            var truck = Object.Instantiate(prefab, position, rotation, parent);
            truck.name = "Пикап «Сектор 17»";
            var car = truck.AddComponent<SketchDriveCar>();
            car.Id = id;
            car.Style = PickupStyle;
            car.TestSpawned = temporary;
            car.Saved = record;
            car.Radio = Mathf.Clamp(record?.radio ?? 0, 0, 3);
            car.Yaw = rotation.eulerAngles.y;
            car.Pickup = truck.GetComponent<RustCarController>();
            car.Pickup.SetDriver(false);
            car.Wheels = car.Pickup.WheelMeshes;
            car.SteeringWheel = car.Pickup.SteeringWheel;
            // Mesh pivots sit at full compression. A parked truck uses its loaded ride height.
            foreach (var mesh in car.Wheels) mesh.localPosition += Vector3.down * .175f;
            foreach (var part in truck.GetComponentsInChildren<BoxCollider>())
                part.gameObject.layer = 8;
            car.Collider = truck.transform.Find("Colliders/Cab").GetComponent<BoxCollider>();
            car.Seat = IndustrialArt.Group(truck.transform, "Сиденье водителя", Vector3.Scale(new Vector3(-.36f,.56f,-.2f), PickupScale));
            for (int side = -1; side <= 1; side += 2)
            {
                var door = game.Attach(truck.transform, Vector3.Scale(new Vector3(side * .79f,.35f,.04f), PickupScale),
                    "Пикап «Сектор 17» · сесть за руль", ActionKind.Vehicle, id);
                // Keep the eye outside the trigger even when the player walks right up to the cab.
                door.GetComponent<SphereCollider>().enabled = false;
                var panel = door.gameObject.AddComponent<BoxCollider>();
                panel.isTrigger = true;
                panel.size = Vector3.Scale(new Vector3(.18f, 1.12f, 1.26f), PickupScale);
            }
            cars.Add(car);
            return car;
        }
    }

    internal sealed partial class SectorGame
    {
        void DrivePickup(Vector2 input, bool brake, bool headlights, bool push)
        {
            var car = drivenCar;
            var pickup = car.Pickup;
            var body = pickup.GetComponent<Rigidbody>();
            var velocity = body.linearVelocity;
            if (!pickup.IsPushing && !ExteriorAllows(body.position + velocity * .12f, ZoneWorld.PickupMargin))
            {
                var limited = LimitExteriorMotion(body.position, velocity * .12f, ZoneWorld.PickupMargin);
                body.linearVelocity = limited / .12f;
                input.y = 0;
            }
            pickup.Drive(input, brake, headlights, push);
            car.Speed = pickup.ForwardSpeed;
            car.Yaw = car.transform.eulerAngles.y;
            car.AudioThrottle = brake ? 0 : Mathf.Abs(input.y);
            CarSpeaker(car).SetMotor(true, car.Speed, car.AudioThrottle);
            if (!pickup.IsPushing) RememberVehicle(car);
            SeatDriver(car);
        }
    }
}
