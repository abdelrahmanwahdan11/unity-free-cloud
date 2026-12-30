using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Massive swinging pendulum hammer oscillating across the sky bridge track.
    /// </summary>
    public class PendulumHammer : MonoBehaviour
    {
        public float maxAngleDeg = 48f;
        public float swingSpeed = 1.65f;
        public float phaseOffset;
        private Quaternion _baseRot;

        private void Awake()
        {
            _baseRot = transform.rotation;
        }

        private void FixedUpdate()
        {
            float angle = Mathf.Sin(Time.time * swingSpeed + phaseOffset) * maxAngleDeg;
            transform.rotation = _baseRot * Quaternion.Euler(0f, 0f, angle);
        }
    }
}
