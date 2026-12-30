using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Oscillating hydraulic piston/pusher moving horizontally or vertically.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MovingPiston : MonoBehaviour
    {
        public Vector3 offset = new Vector3(4.5f, 0f, 0f);
        public float cycleDuration = 3.2f;
        public float phaseOffset;

        private Rigidbody _rb;
        private Vector3 _basePos;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _basePos = transform.position;
        }

        private void FixedUpdate()
        {
            float s = Mathf.Sin((Time.time / Mathf.Max(0.8f, cycleDuration)) * Mathf.PI * 2f + phaseOffset);
            Vector3 target = _basePos + offset * s;
            _rb.MovePosition(target);
        }
    }
}
