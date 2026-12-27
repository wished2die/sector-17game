using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        internal FellableTree CanopyTrunk(Transform parent, Vector3 position, float size, float yaw,
            int variant, string key, out Bounds bounds)
        {
            float height = Fix14LegacyTreeHeight(variant) * size;
            var trunk = Group(parent, trees[variant].name, position);
            trunk.localScale = Vector3.one * size;
            trunk.localRotation = Quaternion.Euler(0, yaw, 0);
            trunk.gameObject.layer = 8;
            var bark = trunk.gameObject.AddComponent<MeshCollider>();
            bark.sharedMesh = barkCollisions[variant];
            var tree = trunk.gameObject.AddComponent<FellableTree>();
            tree.Configure(bark, barkAxes[variant], height);
            tree.Key = key;
            // Allow for the wider authored crown, wind and rotation around the trunk axis.
            float width = Mathf.Max(7, trees[variant].bounds.size.magnitude * .65f) * size;
            bounds = new Bounds(trunk.position + Vector3.up * (.5f * height), new Vector3(width, height + 1, width));
            return tree;
        }

        internal GameObject CreateCrown(FellableTree trunk, int variant)
        {
            if (Fix14VegetationLibrary.AttachTree(trunk.gameObject, variant, trees[variant].bounds.size.y, out var authored))
                return authored;
            var model = Facet(trunk.transform, "Canopy", Vector3.zero, Vector3.one, Boughs, false, trees[variant]);
            model.layer = trunk.gameObject.layer;
            CanopyDistance(model, variant);
            return model;
        }
    }

    internal sealed partial class ZoneWorld
    {
        sealed class Crown
        {
            internal FellableTree Trunk;
            internal Bounds Bounds;
            internal int Variant;
            internal GameObject Model;
            internal float Distance;
        }

        const int CrownBatch = 8;
        readonly Crown[] pendingCrowns = new Crown[CrownBatch];
        int crownFrame = -1, createdCrowns, removedCrowns;

        // Colliders, chopping progress and the harvest key live on the stationary trunk.
        // Only a visible trunk receives a render hierarchy. A falling tree owns its animation.
        void StreamCrowns(long start)
        {
            if (crownFrame != Time.frameCount)
            {
                crownFrame = Time.frameCount;
                createdCrowns = removedCrowns = 0;
            }
            int count = 0;
            int capacity = CrownBatch - createdCrowns;
            foreach (var chunk in chunks.Values)
            {
                if (chunk.Crowns == null) continue;
                foreach (var tree in chunk.Crowns)
                {
                    if (!tree.Trunk || tree.Trunk.Felled) continue;
                    if (!view.Includes(tree.Bounds, StreamOuterRadius))
                    {
                        if (!tree.Model) continue;
                        if (tree.Model.activeSelf) tree.Model.SetActive(false);
                        if (removedCrowns >= CrownBatch) continue;
                        Object.Destroy(tree.Model);
                        tree.Model = null;
                        removedCrowns++;
                        continue;
                    }
                    if (capacity == 0 || (tree.Model && tree.Model.activeSelf)) continue;
                    tree.Distance = tree.Bounds.SqrDistance(StreamPosition);
                    int index = count;
                    while (index > 0 && pendingCrowns[index - 1].Distance > tree.Distance)
                    {
                        if (index < capacity) pendingCrowns[index] = pendingCrowns[index - 1];
                        index--;
                    }
                    if (index < capacity) pendingCrowns[index] = tree;
                    if (count < capacity) count++;
                }
            }
            for (int i = 0; i < count; i++)
            {
                var tree = pendingCrowns[i];
                pendingCrowns[i] = null;
                if (createdCrowns > 0 && Elapsed(start) >= StreamBudgetMs) continue;
                if (tree.Model) tree.Model.SetActive(true);
                else tree.Model = art.CreateCrown(tree.Trunk, tree.Variant);
                createdCrowns++;
            }
        }
    }
}
