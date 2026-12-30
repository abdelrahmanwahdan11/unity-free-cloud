using System.Collections.Generic;
using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Zero-GC Object Pool for burst VFX (explosions, metallic sparks, dirt/snow splashes,
    /// fire-ring bursts). Eliminates runtime Instantiate/Destroy spikes on mobile WebGL.
    /// </summary>
    public class ParticlePool : MonoBehaviour
    {
        public static ParticlePool Instance { get; private set; }

        public Material additiveMat;
        public Material alphaMat;
        public int explosionPoolSize = 6;
        public int sparkPoolSize = 10;

        private readonly Queue<ParticleSystem> _explosions = new Queue<ParticleSystem>();
        private readonly Queue<ParticleSystem> _sparks = new Queue<ParticleSystem>();
        private readonly List<(ParticleSystem ps, float returnAt, bool isExplosion)> _active = new List<(ParticleSystem, float, bool)>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            for (int i = 0; i < explosionPoolSize; i++)
                _explosions.Enqueue(CreateBurstSystem($"Pool_Explosion_{i}", 26, 0.65f, 12f, 1.35f, new Color(1.0f, 0.52f, 0.10f), additiveMat, true));
            for (int i = 0; i < sparkPoolSize; i++)
                _sparks.Enqueue(CreateBurstSystem($"Pool_Spark_{i}", 12, 0.35f, 9f, 0.24f, new Color(1.0f, 0.85f, 0.32f), additiveMat != null ? additiveMat : alphaMat, false));
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (now >= _active[i].returnAt)
                {
                    var item = _active[i];
                    _active.RemoveAt(i);
                    item.ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    item.ps.gameObject.SetActive(false);
                    if (item.isExplosion) _explosions.Enqueue(item.ps);
                    else _sparks.Enqueue(item.ps);
                }
            }
        }

        public void PlayExplosion(Vector3 position)
        {
            ParticleSystem ps = _explosions.Count > 0
                ? _explosions.Dequeue()
                : CreateBurstSystem("Pool_Explosion_Dyn", 26, 0.65f, 12f, 1.35f, new Color(1.0f, 0.52f, 0.10f), additiveMat, true);
            ps.transform.position = position;
            ps.gameObject.SetActive(true);
            ps.Clear();
            ps.Play();
            _active.Add((ps, Time.time + 1.0f, true));
        }

        public void PlaySparks(Vector3 position, Color color, int count = 10)
        {
            ParticleSystem ps = _sparks.Count > 0
                ? _sparks.Dequeue()
                : CreateBurstSystem("Pool_Spark_Dyn", count, 0.35f, 9f, 0.24f, color, additiveMat != null ? additiveMat : alphaMat, false);
            var main = ps.main;
            main.startColor = color;
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 4, 20)) });
            ps.transform.position = position;
            ps.gameObject.SetActive(true);
            ps.Clear();
            ps.Play();
            _active.Add((ps, Time.time + 0.65f, false));
        }

        private ParticleSystem CreateBurstSystem(string goName, int burstCount, float life, float speed, float size, Color color, Material mat, bool gravityOff)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = life;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
            main.startColor = color;
            main.gravityModifier = gravityOff ? -0.15f : 1.15f;
            main.maxParticles = 32;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = gravityOff ? 0.65f : 0.25f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (mat != null) rend.sharedMaterial = mat;
            go.SetActive(false);
            return ps;
        }
    }
}
