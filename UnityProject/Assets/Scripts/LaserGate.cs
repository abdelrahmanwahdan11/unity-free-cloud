using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Timed industrial laser barrier gate. Beams cycle on/off cleanly;
    /// hitting active laser beams jolts the truck backward with spark bursts.
    /// </summary>
    public class LaserGate : MonoBehaviour
    {
        public GameObject beamsObject;
        public float cycleDuration = 4.4f;
        public float phaseOffset = 0f;

        private bool _active = true;
        private float _lastHitTime;

        private void Update()
        {
            float t = (Time.time + phaseOffset) % Mathf.Max(1.2f, cycleDuration);
            bool on = t < (cycleDuration * 0.56f);
            if (on != _active)
            {
                _active = on;
                if (beamsObject != null) beamsObject.SetActive(_active);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (!_active || Time.time - _lastHitTime < 0.7f) return;
            var truck = other.GetComponentInParent<OffRoadTruckController>();
            if (truck == null) return;
            _lastHitTime = Time.time;

            var rb = truck.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.AddForce(-truck.transform.forward * 14500f + Vector3.up * 3200f, ForceMode.Impulse);
            }
            if (ParticlePool.Instance != null)
                ParticlePool.Instance.PlaySparks(truck.transform.position + Vector3.up * 0.9f, new Color(1f, 0.16f, 0.22f), 16);
            var cam = FindFirstObjectByType<FollowCameraController>();
            if (cam != null) cam.AddShake(0.32f);
            var audio = FindFirstObjectByType<ProceduralAudio>();
            if (audio != null) audio.PlayMetalHit(0.95f);
        }
    }
}
