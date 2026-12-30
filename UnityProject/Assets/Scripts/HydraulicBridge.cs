using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Smooth timed hydraulic bascule bridge leaf that opens and closes cleanly using kinematic Rigidbody rotation.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class HydraulicBridge : MonoBehaviour
    {
        public float maxOpenAngleDeg = 42f;
        public float cycleDuration = 7.5f;
        public float phaseOffset = 0f;

        private Rigidbody _rb;
        private Quaternion _baseRot;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _baseRot = transform.rotation;
        }

        private void FixedUpdate()
        {
            // Stay flat for ~55% of cycle, smoothly lift and lower for the remaining 45%
            float u = Mathf.Repeat((Time.time + phaseOffset) / Mathf.Max(2.5f, cycleDuration), 1f);
            float openFrac = 0f;
            if (u > 0.55f)
            {
                float wave = (u - 0.55f) / 0.45f; // 0..1
                openFrac = Mathf.Sin(wave * Mathf.PI);
            }
            float angle = -openFrac * maxOpenAngleDeg;
            _rb.MoveRotation(_baseRot * Quaternion.Euler(angle, 0f, 0f));
        }
    }
}
