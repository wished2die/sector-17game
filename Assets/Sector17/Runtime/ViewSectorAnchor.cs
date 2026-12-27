using UnityEngine;

namespace Sector17
{
    // The scene references only the physics prefab and a string, never its rendering assets.
    public sealed class ViewSectorAnchor : MonoBehaviour
    {
        public string resource;
        public Bounds localBounds;

        internal Bounds WorldBounds()
        {
            var matrix = transform.localToWorldMatrix;
            var e = localBounds.extents;
            Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            var extents = Abs(matrix.MultiplyVector(Vector3.right * e.x)) +
                          Abs(matrix.MultiplyVector(Vector3.up * e.y)) +
                          Abs(matrix.MultiplyVector(Vector3.forward * e.z));
            return new Bounds(matrix.MultiplyPoint3x4(localBounds.center), extents * 2);
        }
    }
}
