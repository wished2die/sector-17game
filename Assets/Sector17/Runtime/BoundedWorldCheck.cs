using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string BoundsProof = "Bounded world V5: ";
        const int BoundsReferenceSeed = 1588888346;

        static Vector2 BoundCellCenter(Vector2Int cell) =>
            ((Vector2)cell + Vector2.one * .5f) * WorldLayout.ChunkSize;

        void BoundsRegionProof(int seed)
        {
            var v4 = new SketchRegion(seed, 4, 1, 4, true);
            var v5 = new SketchRegion(seed, 4, 1, 5, true);
            var repeat = new SketchRegion(seed, 4, 1, 5, true);
            var old = SketchSitePlan.For(v4);
            var plan = SketchSitePlan.For(v5);
            var again = SketchSitePlan.For(repeat);
            string label = BoundsProof + seed + ": ";
            Check(!WorldBounds.Enabled(v4.WorldLayoutVersion) && WorldBounds.Enabled(v5.WorldLayoutVersion) &&
                v4.Island.Mainland && v5.Island.Mainland && v5.Coast.Length == 0,
                label + "only V5 applies the exact mainland crop");
            Check(SamePrototypeSites(plan.Points, old.Points, false) &&
                plan.Points.Length == old.Points.Length && plan.Points.Select(p => p.Cell).Distinct().Count() == plan.Points.Length &&
                plan.Points.All(p => WorldBounds.ContainsCell(p.Cell)) &&
                plan.RtParcels.All(p => WorldBounds.ContainsCell(p.Key)),
                label + "all original named sites and planned parcels inside, with no duplicate centres");
            Check(SamePrototypeSites(plan.Points, again.Points, true) &&
                v5.Roads.Length == repeat.Roads.Length &&
                v5.Roads.Select((path, i) => SamePath(path, repeat.Roads[i])).All(v => v) &&
                SamePath(v5.Island.Rail, repeat.Island.Rail),
                label + "same seed regenerates identical sites and transport paths");
            bool roads = v5.Roads.Length > 0 && v5.Roads.All(l => l.Length >= 2 && l.All(p => WorldBounds.Contains(p)));
            bool rail = v5.Island.Rail.Length > 2 && v5.Island.Rail.All(p => WorldBounds.Contains(p)) &&
                Vector2.Distance(v5.Island.Rail[0], v5.Island.Rail[v5.Island.Rail.Length - 1]) < .2f;
            Check(roads && rail, label + "every road vertex and the closed railway stay in the rectangle");
            var stops = plan.Stops;
            Check(stops.Length == old.Stops.Length && stops.All(s =>
                WorldBounds.Contains(s.Track) && WorldBounds.Contains(s.Platform) && (s.Platform-s.Track).sqrMagnitude > 1),
                label + "all historical railway stops retain inside boarding points");
            bool anchors = true, links = true;
            foreach (int i in Enumerable.Range(0, 5))
            {
                var point = v5.PrototypeAnchor(i);
                anchors &= WorldBounds.Contains(point) && point == repeat.PrototypeAnchor(i);
                if (Array.IndexOf(PrototypePlaces, i) >= 0)
                {
                    var gate = PrototypeMapPlace.Approach(point);
                    anchors &= WorldBounds.Contains(gate) && v5.Water(gate) < 0;
                    links &= PrototypeRoadReaches(v5, gate);
                }
            }
            Check(anchors, label + "all five original survey anchors and three named RT approaches survive");
            Check(links, label + "three survey RT entrances remain connected to the public road network");
            if (seed == BoundsReferenceSeed)
            {
                bool exact = BoundCellCenter(old.Points[1].Cell) == new Vector2(-3048, 9528) &&
                    BoundCellCenter(old.Points[2].Cell) == new Vector2(792, 5976) &&
                    BoundCellCenter(old.Points[3].Cell) == new Vector2(2328, 3624) &&
                    BoundCellCenter(old.Points[8].Cell) == new Vector2(-2088, -360);
                bool keep = plan.Points.Where((p, i) => i != 1 && i != 9).Select((p) => p).All(p =>
                    old.Points.Any(q => q.Name == p.Name && q.Cell == p.Cell));
                Check(exact && keep && !WorldBounds.Contains(BoundCellCenter(old.Points[1].Cell)) &&
                    WorldBounds.Contains(BoundCellCenter(plan.Points[1].Cell), 450) &&
                    plan.Points[1].Cell != old.Points[1].Cell,
                    label + "screenshot coordinates preserved, City 1 relocated inside with room for its district");
            }
        }

        bool BoundsGround(Vector2Int cell)
        {
            // The real streamed collider needs to be present, not merely a height-map sample.
            foreach (var ground in generated.GetComponentsInChildren<BenchGround>(false))
            {
                var col = ground.GetComponent<MeshCollider>();
                if (!col || !col.enabled || !col.sharedMesh || world.Coordinate(col.bounds.center) != cell) continue;
                var p = col.bounds.center;
                return col.Raycast(new Ray(new Vector3(p.x, col.bounds.max.y + 3, p.z), Vector3.down), out _, col.bounds.size.y + 8);
            }
            return false;
        }

        bool BoundsNoOutsideChunks(Vector2Int center)
        {
            int rings = ViewSectorPolicy.CacheRings + 2;
            for (int z = -rings; z <= rings; z++)
            for (int x = -rings; x <= rings; x++)
            {
                var cell = center + new Vector2Int(x, z);
                if (!WorldBounds.ContainsCell(cell) && world.StreamHasChunk(cell)) return false;
            }
            foreach (var b in generated.GetComponentsInChildren<BenchGround>(false))
            {
                var c = b.GetComponent<MeshCollider>();
                if (c && c.enabled && !WorldBounds.ContainsCell(world.Coordinate(c.bounds.center))) return false;
            }
            return true;
        }

        Vector3 BoundsFeet(Vector2 xy, float height = .15f) => new Vector3(xy.x, world.Height(xy.x, xy.y) + height, xy.y);

        void BoundsAtlasProof()
        {
            Open(Panel.Map); SketchChart();
            var center = (WorldBounds.Min + WorldBounds.Max) * .5f;
            var edge = WorldBounds.Max + Vector2.one * 1000;
            const float mpp = 3.64f;
            var expected = WorldBounds.Max - new Vector2(170, 113) * mpp;
            var framed = FrameAtlasCenter(edge, mpp);
            Check(BoundedAtlas && (AtlasOverview - center).sqrMagnitude < .01f &&
                (atlasImageCenter - center).sqrMagnitude < .01f &&
                AtlasInitialScale(0) * 338 >= WorldBounds.Size.x - .01f &&
                AtlasInitialScale(0) * 224 >= WorldBounds.Size.y - .01f &&
                (framed - expected).sqrMagnitude < .01f,
                BoundsProof + "atlas fits the exact rectangle, and zoomed pan stops at the frame");
            Check(atlasSpots != null && atlasSpots.Length >= world.Sites.Points.Length &&
                atlasSpots.All(s => WorldBounds.Contains(s.P) && WorldBounds.Contains(s.Goal)) &&
                atlasMetroSpots.All(s => WorldBounds.Contains(s.Entry)),
                BoundsProof + "rendered atlas retains playable markers and metro entrances inside");
            SetAtlasPin(center, "inside probe", SiteKind.None);
            var pin = atlasPinPosition;
            SetAtlasPin(edge, "outside probe", SiteKind.None);
            Check(pinned && atlasPinLabel == "inside probe" && atlasPinPosition == pin,
                BoundsProof + "pin outside the world is ignored, existing navigation stays valid");
            Open(null);
        }

        IEnumerator BoundsLanProof()
        {
            // Loopback only; nothing is sent to the project's real service or network rooms.
            using (var host = new LanSession())
            using (var guest = new LanSession())
            {
                var start = new Vector3(WorldBounds.MaxX - 3, 10, 0);
                var edge = new Vector3(WorldBounds.MaxX - 1, 10, 0);
                var beyond = new Vector3(WorldBounds.MaxX + 1, 10, 0);
                var info = new LanWorldData { Seed = BoundsReferenceSeed, Map = 1, Terrain = 4,
                    Shop = 1, Bridge = 1, Urban = 4, Layout = 5, Start = start };
                int port = TestFreeLanPort();
                bool opened = host.Host(info, 5, port, true) && guest.Join("127.0.0.1", port);
                Check(opened, BoundsProof + "real loopback LAN host opens the V5 world");
                if (!opened) yield break;
                IEnumerator Pump(Func<bool> done, float seconds)
                {
                    float until = Time.realtimeSinceStartup + seconds;
                    do { host.Tick(); guest.Tick(); yield return null; }
                    while (!done() && Time.realtimeSinceStartup < until);
                }
                LanPeer Peer() => host.Roster.FirstOrDefault(p => p.Id == guest.Self);
                yield return Pump(() => guest.Active && host.Roster.Count == 2, 8);
                Check(guest.Active && guest.World?.Layout == 5 && Peer() != null,
                    BoundsProof + "V5 layout is announced to a joined player");
                if (!guest.Active || Peer() == null) yield break;
                float until = Time.realtimeSinceStartup + 4;
                while (Time.realtimeSinceStartup < until && Peer().Position != edge)
                {
                    guest.SetPose(edge, 0, 0, "0"); host.Tick(); guest.Tick(); yield return null;
                }
                Check(Peer().Position == edge, BoundsProof + "host accepts valid ordinary movement near the boundary");
                guest.SetPose(beyond, 0, 0, "0");
                Check(guest.Roster.First(p => p.Id == guest.Self).Position == edge,
                    BoundsProof + "normal V5 client refuses an exterior pose outside the rectangle");
                // Emulate a stale client-side bounds rule in an isolated test session. Its actual
                // pose goes through the ordinary wire writer and the host's ordinary receiver.
                guest.World.Layout = 4;
                until = Time.realtimeSinceStartup + .6f;
                while (guest.Active && Time.realtimeSinceStartup < until)
                {
                    guest.SetPose(beyond, 0, 0, "0"); guest.Tick(); host.Tick(); yield return null;
                }
                Check(Peer() != null && Peer().Position == edge,
                    BoundsProof + "authoritative host rejects an out-of-map pose even when client's own bounds are absent");
                host.SetPose(edge, 0, 0, "0"); host.SetPose(beyond, 0, 0, "0");
                Check(host.Roster.First(p => p.Id == host.Self).Position == edge,
                    BoundsProof + "host cannot publish its own out-of-map exterior pose");
            }
        }

        IEnumerator VerifyBoundedWorld()
        {
            if (!SaveDisk.TestMode || started) { Check(false, BoundsProof + "requires an isolated disposable slot"); yield break; }
            string originalDir = SaveDisk.SlotTestDirectory;
            bool oldRun = landscapeRun;
            SaveDisk.SlotTestDirectory = Path.Combine(Application.temporaryCachePath, "PlayerCheck", "Bounds-" + Guid.NewGuid().ToString("N"));
            try
            {
                Check(WorldBounds.Min == new Vector2(-6384, -2640) && WorldBounds.Max == new Vector2(5136, 7488) &&
                    WorldBounds.Size == new Vector2(11520, 10128) &&
                    WorldBounds.ContainsCell(new Vector2Int(-133, -55)) && WorldBounds.ContainsCell(new Vector2Int(106, 155)) &&
                    !WorldBounds.ContainsCell(new Vector2Int(107, 155)) && !WorldBounds.ContainsCell(new Vector2Int(-134, -55)),
                    BoundsProof + "exact screenshot bounds, 240 x 211 complete 48 m chunks");
                foreach (int seed in new[] { BoundsReferenceSeed, 781433, -135709 })
                {
                    try { BoundsRegionProof(seed); }
                    catch (Exception e) { Check(false, BoundsProof + "region seed " + seed + ": " + e); }
                    yield return null;
                }

                bool before = verifying; ExpeditionSave fresh;
                try { verifying = false; fresh = FreshWorldState(BoundsReferenceSeed, AntiMemory); }
                finally { verifying = before; }
                Check(fresh.worldLayoutVersion == SketchRegion.CurrentLayout && WorldBounds.Enabled(fresh.worldLayoutVersion),
                    BoundsProof + "fresh worlds use the current bounded layout V" + fresh.worldLayoutVersion);
                verifySketchWorld = true; verifyTerrainVersion = fresh.terrainVersion;
                verifyShopVersion = fresh.shopVersion; verifyBridgeStyleVersion = fresh.bridgeStyleVersion;
                verifyUrbanStyleVersion = fresh.urbanStyleVersion; verifyWorldLayoutVersion = 4;
                var savedV4 = FreshWorldState(BoundsReferenceSeed, AntiMemory); savedV4.worldLayoutVersion = 4;
                bool legacy = SaveDisk.CreateSlot(2, savedV4) && SelectFixtureWorld(2) && world?.Sketch != null;
                Check(legacy && world.WorldLayoutVersion == 4 &&
                    BoundCellCenter(world.Sites.Points[1].Cell) == new Vector2(-3048, 9528),
                    BoundsProof + "opening an actual V4 save retains original out-of-crop City 1");
                if (legacy)
                {
                    landscapeRun = true;
                    var historicCity = BoundsFeet(BoundCellCenter(world.Sites.Points[1].Cell), 3f);
                    Teleport(historicCity, 0); world.LoadAround(historicCity, true); Physics.SyncTransforms();
                    Check(FlatPoint(PlayerPosition) == FlatPoint(historicCity) && world.StreamHasChunk(world.Coordinate(historicCity)) &&
                        WriteCurrentCheckpoint() && SaveDisk.ReadSlot(2).State.worldLayoutVersion == 4,
                        BoundsProof + "legacy save still loads, streams and checkpoints land outside the V5 rectangle");
                    landscapeRun = false;
                }
                // Keep the V5 compatibility fixture independent from the current new-game default.
                verifyWorldLayoutVersion = WorldBounds.Layout;
                if (!OpenWildFixture(1, BoundsReferenceSeed)) { Check(false, BoundsProof + "cannot open real V5 world"); yield break; }
                landscapeRun = true;
                Check(world.WorldLayoutVersion == 5 && world.ResearchSites.All(WorldBounds.ContainsCell),
                    BoundsProof + "new expedition and additional research sites stay inside");
                var war = state.factionWar;
                Check(war != null && war.bases.Length == 4 &&
                    war.bases.All(b => b != null && WorldBounds.Contains(b.position, 82)) &&
                    war.anomalies.All(a => a == null || WorldBounds.Contains(a.position)),
                    BoundsProof + "all four faction headquarters and initial anomalies remain playable");
                var network = world.Metro;
                Check(network != null && network.HasSpine &&
                    SketchMetro.Route(4).All(network.HasStop) &&
                    network.Line.All(p => WorldBounds.Contains(p)) &&
                    network.Nodes.All(p => WorldBounds.Contains(p)) &&
                    network.Stops.All(id => world.TryMetroEntry(id, out var at) && WorldBounds.Contains(at)),
                    BoundsProof + "both metro routes serve every previous stop and never leave the playable rectangle");
                var city = world.Sites.Points[1];
                var cityCenter = BoundCellCenter(city.Cell);
                var cityRt = GetRtDestinations().Find(t => t.Id == "rt_city_1");
                string reason = "";
                bool arrived = cityRt != null && TryTeleportRt(cityRt, out reason);
                Physics.SyncTransforms();
                Check(arrived && (FlatPoint(PlayerPosition) - cityCenter).magnitude < 100 &&
                    WorldBounds.Contains(PlayerPosition) && BoundsGround(world.Coordinate(PlayerPosition)),
                    BoundsProof + "City 1 is reached with the real RT landing and solid terrain: " + reason);
                var atlasCity = cityCenter;
                Check(world.UrbanPlan.Buildings.Any(b => b.City == 1) &&
                    world.UrbanPlan.Streets.Any(s => s.City == 1) &&
                    world.UrbanPlan.Buildings.All(b => WorldBounds.Contains(b.Center, b.Size.magnitude * .5f)) &&
                    world.UrbanPlan.Streets.All(s => WorldBounds.Contains(s.A) && WorldBounds.Contains(s.B)),
                    BoundsProof + "City 1 retains physical district buildings and streets; all urban lots within bounds");
                BoundsAtlasProof();
                var edges = new[] { new Vector2(WorldBounds.MaxX, 0), new Vector2(WorldBounds.MinX, 0),
                    new Vector2(0, WorldBounds.MaxZ), new Vector2(0, WorldBounds.MinZ) };
                var outward = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
                for (int i = 0; i < edges.Length; i++)
                {
                    Vector2 inset = edges[i] - FlatPoint(outward[i]) * 2;
                    var feet = BoundsFeet(inset, 2.7f);
                    Teleport(feet, 0); world.LoadAround(feet, true); Physics.SyncTransforms();
                    var cell = world.Coordinate(feet);
                    bool collider = world.StreamHasChunk(cell) && BoundsGround(cell);
                    for (int n = 0; n < 8; n++) { world.LoadAround(feet, false); yield return null; }
                    var beyond = feet + outward[i] * 8;
                    int count = world.StreamChunkCount;
                    world.LoadAround(beyond, true);
                    Check(collider && count == world.StreamChunkCount && BoundsNoOutsideChunks(cell),
                        BoundsProof + "edge " + i + " retains live ground and refuses any outside physical stream request");
                    var beforeMove = PlayerPosition;
                    Teleport(beyond, 0);
                    Check(PlayerPosition == beforeMove,
                        BoundsProof + "edge " + i + " rejects an invalid warp without changing current position");
                    vertical = 0; recoil = Vector3.zero; rollClock = dashClock = 0;
                    ApplyFootTranslation(outward[i], 20, .5f);
                    Check(WorldBounds.Contains(PlayerPosition, controller.radius) &&
                        (FlatPoint(PlayerPosition)-FlatPoint(beforeMove)).magnitude > .2f,
                        BoundsProof + "edge " + i + " real foot movement stops at the boundary, not the starting point");
                    SetNoclip(true); yaw = Quaternion.LookRotation(outward[i]).eulerAngles.y;
                    pawn.rotation = Quaternion.Euler(0, yaw, 0);
                    for (int n = 0; n < 12; n++) StepNoclip(new Vector3(0, .35f, 1), .08f, true);
                    Check(noclipActive && WorldBounds.Contains(PlayerPosition) && PlayerPosition.y > beforeMove.y,
                        BoundsProof + "edge " + i + " real noclip cannot cross, but still rises");
                    Teleport(world.Base, 0);
                    yield return null;
                }
                // Place an actual test car just inside the east boundary, with outward
                // throttle. Its proposed motion crosses the car-body margin before suspension.
                var carAt = BoundsFeet(new Vector2(WorldBounds.MaxX - 3.2f, 0), .035f);
                world.LoadAround(carAt, true); Teleport(carAt - Vector3.right * 2, 90);
                var vehicle = world.SpawnSummonedCar(carAt, Quaternion.Euler(0, 90, 0), 90, 0);
                Physics.SyncTransforms();
                var door = vehicle == null ? null : vehicle.GetComponentsInChildren<Interaction>().FirstOrDefault(a => a.Kind == ActionKind.Vehicle);
                if (door != null) EnterVehicle(door);
                if (driving && vehicle == drivenCar)
                {
                    vehicle.Speed = 12; var begin = vehicle.transform.position;
                    float wheel = vehicle.WheelTravel, damage = vehicle.Damage;
                    StepCar(new Vector2(0, 1), .1f, false);
                    Check(vehicle.transform.position == begin && Mathf.Abs(vehicle.Speed) < .001f &&
                        vehicle.WheelTravel == wheel && vehicle.Damage == damage,
                        BoundsProof + "real outward car throttle is stopped before suspension, without collision damage or bounce");
                    ResetDriving(); Teleport(world.Base, 0); world.ClearSummonedCars();
                }
                else Check(false, BoundsProof + "real boundary vehicle could not be entered");
                Check(WriteCurrentCheckpoint() && SelectFixtureWorld(1) && world.WorldLayoutVersion == 5 &&
                    world.Sites.Points[1].Cell == city.Cell,
                    BoundsProof + "V5 checkpoint and reload preserve the relocated City 1");
                yield return BoundsLanProof();
            }
            finally
            {
                if (started) BackToTitle();
                landscapeRun = oldRun;
                SaveDisk.SlotTestDirectory = originalDir;
            }
        }
    }
}
