using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // Independent, indexed collision surface. No TerrainData, materials, vegetation,
        // renderers or props. Share precisely the same diagonal and height samples as Terrain().
        readonly Dictionary<Vector2Int, MeshCollider> guards = new(12);
        readonly List<Vector2Int> staleGuards = new(12);
        static readonly int[] guardIndices = GroundIndices();
        // Mesh setters copy their inputs. Reuse staging arrays, never a live collider mesh.
        readonly Vector3[] guardVertices = new Vector3[(Grid + 1) * (Grid + 1)];
        Color32[] guardTint;
        bool groundRingComplete;
        Vector2Int completedGroundCenter;
        static int[] GroundIndices()
        {
            var indices = new int[Grid * Grid * 6];
            int i = 0;
            for (int z = 0; z < Grid; z++)
            for (int x = 0; x < Grid; x++)
            {
                int a = z * (Grid + 1) + x, c = a + Grid + 1;
                indices[i++] = a; indices[i++] = c; indices[i++] = a + 1;
                indices[i++] = a + 1; indices[i++] = c; indices[i++] = c + 1;
            }
            return indices;
        }

        // Called only for a prospective spawn that already passed terrain and threat probes.
        internal void PrepareLanding(Vector3 point) => BuildStreamSector(Coordinate(point));

        internal int GroundOnlyCount => guards.Count;
        internal bool HasGround(Vector2Int key) => guards.ContainsKey(key) || chunks.ContainsKey(key);

        void MakeGuard(Vector2Int key)
        {
            if (HasGround(key) || !AllowsExteriorCell(key)) return;
            LastStreamActivity|=32;
            var origin = new Vector3(key.x * Size, 0, key.y * Size);
            var vertices = guardVertices;
            if (!fieldPlots.ContainsKey(key)) PrepareFieldPlot(key);
            const float stride = (float)Size / Grid;
            for (int z = 0; z <= Grid; z++)
            for (int x = 0; x <= Grid; x++)
                vertices[z * (Grid + 1) + x] = Vertex(x * stride, z * stride, origin);
            var mesh = new Mesh {name = "Collision only", vertices = vertices, triangles = guardIndices};
            if (MetroWalkable)
            {
                // Metro clipping interpolates vertex tints on cut edges.
                mesh.colors32 = guardTint ??= new Color32[vertices.Length];
                CutMetroMouths(mesh, origin);
            }
            AttachGuard(key, origin, mesh);
        }

        void AttachGuard(Vector2Int key, Vector3 origin, Mesh mesh)
        {
            var go = IndustrialArt.Group(root, "Опора " + key, origin).gameObject;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            go.AddComponent<BenchGround>();
            guards.Add(key, collider);
        }

        void DropGuard(Vector2Int key)
        {
            if (!guards.TryGetValue(key, out var collider)) return;
            guards.Remove(key);
            groundRingComplete=false;
            fieldPlots.Remove(key);
            collider.enabled = false;
            Object.Destroy(collider.sharedMesh);
            Object.Destroy(collider.gameObject);
        }

        void ServiceGround(bool warp)
        {
            // Guard/chunk removals invalidate this flag, including faction remaps and rejected landings.
            // Movement within a fully covered cell cannot change membership of its safety ring.
            if (groundRingComplete && completedGroundCenter == current) return;
            staleGuards.Clear();
            foreach (var key in guards.Keys)
                if (ViewSectorPolicy.Ring(current, key) > 1) staleGuards.Add(key);
            foreach (var key in staleGuards) DropGuard(key);

            // Spawn probes run synchronously. In motion, fill the closest missing guard first.
            float best = float.PositiveInfinity;
            Vector2Int next = default;
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
            {
                var key = current + new Vector2Int(x, z);
                if (HasGround(key) || !AllowsExteriorCell(key)) continue;
                if (warp) { MakeGuard(key); continue; }
                float d = GroundDistanceSquared(key);
                if (d < best) { best = d; next = key; }
            }
            if (best < float.PositiveInfinity) { MakeGuard(next); groundRingComplete=false; }
            else { completedGroundCenter=current; groundRingComplete=true; }
        }

        float GroundDistanceSquared(Vector2Int key)
        {
            float x = Mathf.Max(0, Mathf.Abs((key.x + .5f) * Size - streamFeet.x) - Size * .5f);
            float z = Mathf.Max(0, Mathf.Abs((key.y + .5f) * Size - streamFeet.z) - Size * .5f);
            return x * x + z * z;
        }
    }
}
