using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Explosive industrial barrel that blasts the truck and nearby props on impact.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ExplosiveBarrel : MonoBehaviour
    {
        public float explosionForce = 16500f;
        public float explosionRadius = 8.5f;
        public float upwardsModifier = 1.6f;
        public Material blastMaterial;
        public int barrelIndex = -1;

        private bool _detonated;
        private float _spawnTime;

        private void Start()
        {
            _spawnTime = Time.time;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_detonated || Time.time - _spawnTime < 0.8f) return;
            float impact = collision.relativeVelocity.magnitude;
            if (impact < 4.5f) return;
            if (collision.collider.GetComponentInParent<OffRoadTruckController>() == null) return;

            Detonate();
        }

        public void Detonate() => DetonateInternal(true);
        public void DetonateFromNetwork() => DetonateInternal(false);

        private void DetonateInternal(bool notifyNet)
        {
            if (_detonated) return;
            _detonated = true;

            if (notifyNet && barrelIndex >= 0)
            {
                var sync = FindFirstObjectByType<MultiplayerSyncController>();
                if (sync != null) sync.NotifyLocalBarrelExploded(barrelIndex);
            }

            Vector3 pos = transform.position;
            Collider[] hits = Physics.OverlapSphere(pos, explosionRadius);
            for (int i = 0; i < hits.Length; i++)
            {
                var rb = hits[i].attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                var truck = rb.GetComponent<OffRoadTruckController>();
                if (truck != null)
                {
                    truck.ApplyExplosion(explosionForce * 0.65f, pos, explosionRadius, upwardsModifier);
                }
                else
                {
                    rb.AddExplosionForce(180f, pos, explosionRadius, 1.2f, ForceMode.Impulse);
                }
            }

            if (ParticlePool.Instance != null) ParticlePool.Instance.PlayExplosion(pos);
            else SpawnBlastFx(pos);

            var audio = FindFirstObjectByType<ProceduralAudio>();
            if (audio != null) audio.PlayExplosion();

            var cam = FindFirstObjectByType<FollowCameraController>();
            if (cam != null) cam.AddShake(0.42f);

            var gm = FindFirstObjectByType<GameManager>();
            if (gm != null) gm.RegisterBarrelKnocked();

            Destroy(gameObject);
        }

        private void SpawnBlastFx(Vector3 pos)
        {
            var go = new GameObject("ExplosionFX");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = 0.65f;
            main.startSpeed = 12f;
            main.startSize = 1.6f;
            main.startColor = new Color(1.0f, 0.45f, 0.08f, 0.95f);
            main.gravityModifier = 0.25f;
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.6f;
            if (blastMaterial != null) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = blastMaterial;
            ps.Play();
            Destroy(go, 1.6f);
        }
    }
}
