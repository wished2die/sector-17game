using UnityEngine;

namespace Sector17
{
    // One non-jittered, six-plane snapshot per service tick. Never consult Camera.main
    // (the title, capture rigs and the playable range can all have different cameras).
    internal sealed class StreamingView
    {
        readonly Plane[] planes = new Plane[6];
        Vector3 eye;
        float far;
        bool valid;

        internal void Capture(Camera camera, Vector3 offset = default)
        {
            valid = camera && camera.cullingMask != 0;
            if (!valid) return;
            eye = camera.transform.position + offset;
            far = camera.farClipPlane;
            var projection = camera.nonJitteredProjectionMatrix * camera.worldToCameraMatrix;
            GeometryUtility.CalculateFrustumPlanes(projection * Matrix4x4.Translate(-offset), planes);
        }

        // Asset residency must not be evaluated with direct-camera frustum planes.
        // Keeping within authored logical range preserves all directions of this neighbourhood.
        internal bool InRange(Bounds bounds,float range)
        {
            return valid && range>0 && bounds.SqrDistance(eye)<=range*range;
        }

        internal bool Includes(Bounds bounds, float range)
        {
            float limit = Mathf.Min(range, far);
            return valid && limit > 0 && bounds.SqrDistance(eye) <= limit * limit &&
                   GeometryUtility.TestPlanesAABB(planes, bounds);
        }
    }
}
