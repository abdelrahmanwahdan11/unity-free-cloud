using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Smooth kinematic rotating industrial crane beam / turnstile obstacle.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class RotatingHazard : MonoBehaviour
    {
        public Vector3 axis = Vector3.up;
        public float degreesPerSecond = 38f;
        private Rigidbody _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void FixedUpdate()
        {
            Quaternion delta = Quaternion.AngleAxis(degreesPerSecond * Time.fixedDeltaTime, axis.normalized);
            _rb.MoveRotation(_rb.rotation * delta);
        }
    }
}
