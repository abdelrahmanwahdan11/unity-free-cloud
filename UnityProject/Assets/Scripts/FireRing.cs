using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Glowing aerial flaming ring. Passing through awards a speed burst, nitro refill, and chime!
    /// </summary>
    public class FireRing : MonoBehaviour
    {
        public float boostImpulse = 12500f;
        public float spinSpeed = 75f;
        private bool _used;

        private void Update()
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime, Space.Self);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_used) return;
            var truck = other.GetComponentInParent<OffRoadTruckController>();
            if (truck == null) return;
            _used = true;

            truck.TriggerSpeedBoost(2.0f, boostImpulse);

            var audio = FindFirstObjectByType<ProceduralAudio>();
            if (audio != null) audio.PlayFireRing();

            var cam = FindFirstObjectByType<FollowCameraController>();
            if (cam != null) cam.AddShake(0.24f);

            var gm = FindFirstObjectByType<GameManager>();
            if (gm != null && gm.hud != null) gm.hud.ShowToast("FIRE RING BOOST!", 1.5f);
        }
    }
}
