using System;
using UnityEngine;

namespace Sector17
{
    /// <summary>Submits persistent pooled instance transforms on every rendered frame, not
    /// only on a chunk-streaming tick. One component serves the whole exterior.</summary>
    internal sealed class FocusDetailDrawLoop : MonoBehaviour
    {
        internal Action Draw;
        void LateUpdate(){Draw?.Invoke();}
        void OnDestroy(){Draw=null;}
    }
}
