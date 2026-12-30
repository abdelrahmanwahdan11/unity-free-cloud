using UnityEngine;

namespace BridgeStunt
{
    public class CollectibleStar : MonoBehaviour
    {
        public float spinSpeed = 95f;
        public float bobAmplitude = 0.25f;
        public float bobFrequency = 2.4f;
        public float nitroBonus = 32f;
        public ParticleSystem pickupBurst;

        private Vector3 _basePos;
        private float _offset;
        private bool _collected;

        private void Start()
        {
            _basePos = transform.position;
            _offset = transform.position.z * 0.35f;
        }

        private void Update()
        {
            if (_collected) return;
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            float bob = Mathf.Sin(Time.time * bobFrequency + _offset) * bobAmplitude;
            transform.position = new Vector3(_basePos.x, _basePos.y + bob, _basePos.z);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected) return;
            var truck = other.GetComponentInParent<OffRoadTruckController>();
            if (truck == null) return;

            _collected = true;
            truck.AddNitro(nitroBonus);

            if (pickupBurst != null)
            {
                pickupBurst.transform.SetParent(null, true);
                pickupBurst.transform.position = transform.position;
                pickupBurst.Play();
                Destroy(pickupBurst.gameObject, 2.0f);
            }

            var gm = FindFirstObjectByType<GameManager>();
            if (gm != null) gm.RegisterStarCollected();

            gameObject.SetActive(false);
        }
    }
}
