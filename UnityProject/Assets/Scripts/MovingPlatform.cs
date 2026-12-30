using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Smooth kinematic moving sky platform with explicit rider carry delta
    /// so WheelCollider vehicles never slip off during horizontal motion.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MovingPlatform : MonoBehaviour
    {
        public Vector3 pointA;
        public Vector3 pointB;
        public float cycleDuration = 6.5f;
        public Vector3 topBoundsHalfExtents = new Vector3(4.1f, 1.5f, 4.6f);

        private Rigidbody _rb;
        private Vector3 _lastPosition;
        private float _phase;
        private Rigidbody _riderRb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _lastPosition = transform.position;
        }

        private void FixedUpdate()
        {
            _phase += Time.fixedDeltaTime / Mathf.Max(1.0f, cycleDuration);
            float t = Mathf.PingPong(_phase * 2f, 1f);
            // Smoothstep easing gives a comfortable pause at both docks
            float eased = t * t * (3f - 2f * t);
            Vector3 targetPos = Vector3.Lerp(pointA, pointB, eased);
            Vector3 delta = targetPos - _lastPosition;

            _rb.MovePosition(targetPos);

            // Carry any active vehicle resting above the deck
            if (_riderRb == null)
            {
                var truck = FindFirstObjectByType<OffRoadTruckController>();
                if (truck != null) _riderRb = truck.GetComponent<Rigidbody>();
            }

            if (_riderRb != null && !_riderRb.isKinematic)
            {
                Vector3 local = _riderRb.position - targetPos;
                if (Mathf.Abs(local.x) <= topBoundsHalfExtents.x
                    && Mathf.Abs(local.z) <= topBoundsHalfExtents.z
                    && local.y >= -0.2f && local.y <= 3.0f)
                {
                    _riderRb.position += delta;
                }
            }

            _lastPosition = targetPos;
        }
    }
}
