using UnityEngine;

namespace Sector17
{
    public sealed class ViewSectorModel : ScriptableObject
    {
        [System.Serializable]
        public struct Part
        {
            public Mesh mesh;
            public Material[] materials;
            public Vector3 position, scale;
            public Quaternion rotation;
            public float transition;
        }

        public Part[] parts;
        public bool hasLods;
        // Only assets proven exclusive to these groups by the editor bake.
        public Object[] exclusive;

        internal GameObject Create(Transform parent)
        {
            var root = new GameObject(name);
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var levels = hasLods ? new LOD[parts.Length] : null;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var child = new GameObject(part.mesh.name);
                child.transform.SetParent(root.transform, false);
                child.transform.SetLocalPositionAndRotation(part.position, part.rotation);
                child.transform.localScale = part.scale;
                child.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = part.materials;
                if (hasLods) levels[i] = new LOD(part.transition, new Renderer[] {renderer});
            }
            if (hasLods)
            {
                var lod = root.AddComponent<LODGroup>();
                lod.fadeMode = LODFadeMode.CrossFade;
                lod.animateCrossFading = true;
                lod.SetLODs(levels);
                lod.RecalculateBounds();
            }
            root.SetActive(true);
            return root;
        }

        internal void Release()
        {
            foreach (var asset in exclusive)
                if (asset) Resources.UnloadAsset(asset);
            Resources.UnloadAsset(this);
        }
    }
}
