using UnityEngine;

namespace Sector17
{
    // Baked from the exact authored master. All joint positions and meshes share rig-local
    // coordinates: 2.38 units standing, +Y up, +Z face. Pigment is source sRGB8, not linear.
    public sealed class Briar096Data : ScriptableObject
    {
        public Mesh[] lods;
        public string[] boneNames, materialNames;
        public Vector3[] restJointPositions;
        public int[] parentIndices;
        public float[] roughness, emissionStrength, specular;
        public Vector3 eyePoint, facePoint;
        public string sourceSha256;
    }
}
