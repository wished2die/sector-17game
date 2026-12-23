using UnityEngine;

namespace Sector17
{
    // Identifies this tool's persistent objects without relying on translated
    // names or hijacking other profiles. Expedition builds its own sun at runtime.
    // The edit-time rig there is also tagged EditorOnly for player build stripping.
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class GraphicsMorningRig : MonoBehaviour
    {
        void OnEnable()
        {
            if (Application.isPlaying && gameObject.scene.name == "Expedition" && CompareTag("EditorOnly"))
                gameObject.SetActive(false);
        }
    }
}
