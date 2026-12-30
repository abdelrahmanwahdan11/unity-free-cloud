using UnityEngine;

namespace BridgeStunt
{
    [RequireComponent(typeof(Rigidbody))]
    public class HazardBarrel : MonoBehaviour
    {
        private Vector3 _startPos;
        private bool _initialized;
        private bool _knocked;
        private float _lastThudTime;
        private float _settleTimer = 1.0f;

        private void Start()
        {
            _startPos = transform.position;
        }

        private void Update()
        {
            if (!_initialized)
            {
                _settleTimer -= Time.deltaTime;
                if (_settleTimer <= 0f)
                {
                    _startPos = transform.position;
                    _initialized = true;
                }
                return;
            }
            if (_knocked) return;
            float distSq = (transform.position - _startPos).sqrMagnitude;
            float upDot = Vector3.Dot(transform.up, Vector3.up);
            if (distSq > 1.25f || upDot < 0.65f)
            {
                _knocked = true;
                var gm = FindFirstObjectByType<GameManager>();
                if (gm != null) gm.RegisterBarrelKnocked();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time - _lastThudTime < 0.14f) return;
            float impact = collision.relativeVelocity.magnitude;
            if (impact < 2.2f) return;
            _lastThudTime = Time.time;

            if (collision.collider.GetComponentInParent<OffRoadTruckController>() != null)
            {
                var audio = FindFirstObjectByType<ProceduralAudio>();
                if (audio != null) audio.PlayBarrelHit(Mathf.Clamp01(impact / 14f));

                var cam = FindFirstObjectByType<FollowCameraController>();
                if (cam != null) cam.AddShake(Mathf.Clamp(impact * 0.015f, 0.04f, 0.22f));
            }
        }
    }
}
