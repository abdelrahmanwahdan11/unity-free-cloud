using UnityEngine;

namespace BridgeStunt
{
    public class BoostPad : MonoBehaviour
    {
        public float boostDuration = 1.6f;
        public float impulseForward = 11500f;
        private float _cooldown;

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_cooldown > 0f) return;
            var truck = other.GetComponentInParent<OffRoadTruckController>();
            if (truck == null) return;

            _cooldown = 1.0f;
            truck.TriggerSpeedBoost(boostDuration, impulseForward);

            var audio = FindFirstObjectByType<ProceduralAudio>();
            if (audio != null) audio.PlayBoost();

            var cam = FindFirstObjectByType<FollowCameraController>();
            if (cam != null) cam.AddShake(0.18f);
        }
    }
}
