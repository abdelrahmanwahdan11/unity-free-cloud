using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Marks a collider with its physical surface type for dynamic tire grip and impact SFX.
    /// </summary>
    public class TrackSurface : MonoBehaviour
    {
        public SurfaceType surfaceType = SurfaceType.Metal;
        public float frictionScale = 1.0f;
    }
}
