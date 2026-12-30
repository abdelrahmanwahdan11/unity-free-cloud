using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Runtime procedural WebGL-safe audio engine:
    /// - RPM-driven engine hum with gear-shift pitch dynamics
    /// - Real tire skid screech triggered by WheelCollider slip detection
    /// - Wood/metal surface impact sounds, explosion boom, howling wind loop
    /// - Star, checkpoint, fire-ring, boost, break-crack, and victory SFX
    /// </summary>
    public class ProceduralAudio : MonoBehaviour
    {
        public OffRoadTruckController truck;
        public bool IsMuted { get; private set; }
        public float WindIntensity { get; set; } // 0..1 driven by WeatherSystem

        private AudioSource _engineSrc;
        private AudioSource _nitroSrc;
        private AudioSource _skidSrc;
        private AudioSource _windSrc;
        private AudioSource _sfxSrc;

        private AudioClip _starClip;
        private AudioClip _checkpointClip;
        private AudioClip _barrelClip;
        private AudioClip _woodClip;
        private AudioClip _metalClip;
        private AudioClip _explosionClip;
        private AudioClip _boostClip;
        private AudioClip _fireRingClip;
        private AudioClip _crackClip;
        private AudioClip _victoryClip;
        private AudioClip _respawnClip;

        private int _lastGear;
        private float _shiftDip;

        private void Start()
        {
            const int sr = 22050;

            _engineSrc = MakeLoop(CreateEngineClip(sr), 0.08f);
            _nitroSrc = MakeLoop(CreateNoiseClip(sr, 0.8f, 0.35f, 0.65f), 0f);
            _skidSrc = MakeLoop(CreateSkidClip(sr), 0f);
            _windSrc = MakeLoop(CreateNoiseClip(sr, 1.4f, 0.42f, 0.88f), 0f);

            _sfxSrc = gameObject.AddComponent<AudioSource>();
            _sfxSrc.playOnAwake = false;
            _sfxSrc.volume = 0.55f;

            _starClip = CreateChimeClip(sr, new[] { 659f, 880f, 1318f }, 0.32f);
            _checkpointClip = CreateChimeClip(sr, new[] { 523f, 784f }, 0.38f);
            _barrelClip = CreateThudClip(sr, 155f, 50f, 0.20f, 0.3f);
            _woodClip = CreateThudClip(sr, 210f, 82f, 0.14f, 0.18f);
            _metalClip = CreateMetalClangClip(sr, 0.26f);
            _explosionClip = CreateExplosionClip(sr, 0.65f);
            _boostClip = CreateSweepClip(sr, 260f, 980f, 0.42f);
            _fireRingClip = CreateChimeClip(sr, new[] { 440f, 659f, 988f, 1480f }, 0.45f);
            _crackClip = CreateThudClip(sr, 380f, 120f, 0.16f, 0.45f);
            _victoryClip = CreateChimeClip(sr, new[] { 523f, 659f, 784f, 1046f, 1318f }, 1.0f);
            _respawnClip = CreateSweepClip(sr, 480f, 220f, 0.26f);

            _engineSrc.Play();
            _nitroSrc.Play();
            _skidSrc.Play();
            _windSrc.Play();
        }

        private AudioSource MakeLoop(AudioClip clip, float initVol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.volume = initVol;
            s.clip = clip;
            return s;
        }

        private void Update()
        {
            if (IsMuted || truck == null)
            {
                if (_engineSrc != null) _engineSrc.volume = 0f;
                if (_nitroSrc != null) _nitroSrc.volume = 0f;
                if (_skidSrc != null) _skidSrc.volume = 0f;
                if (_windSrc != null) _windSrc.volume = 0f;
                return;
            }

            // Detect gear shift for subtle RPM blip/dip
            if (truck.CurrentGear != _lastGear)
            {
                if (truck.CurrentGear > _lastGear && truck.CurrentGear > 1) _shiftDip = 0.12f;
                _lastGear = truck.CurrentGear;
            }
            if (_shiftDip > 0f) _shiftDip = Mathf.MoveTowards(_shiftDip, 0f, Time.deltaTime * 0.9f);

            float rpmNorm = Mathf.Clamp01((truck.CurrentRPM - 950f) / 6200f);
            _engineSrc.pitch = Mathf.Lerp(0.62f, 2.05f, rpmNorm) - _shiftDip;
            _engineSrc.volume = truck.ControlsLocked ? 0.02f : Mathf.Lerp(0.055f, 0.16f, rpmNorm);

            float targetNitroVol = (truck.IsNitroActive && !truck.ControlsLocked) ? 0.20f : 0f;
            _nitroSrc.volume = Mathf.Lerp(_nitroSrc.volume, targetNitroVol, Time.deltaTime * 8f);
            _nitroSrc.pitch = Mathf.Lerp(0.92f, 1.42f, rpmNorm);

            // Real WheelCollider slip skid sound
            float targetSkid = truck.ControlsLocked ? 0f : truck.CurrentSlipIntensity * 0.16f;
            _skidSrc.volume = Mathf.Lerp(_skidSrc.volume, targetSkid, Time.deltaTime * 12f);
            _skidSrc.pitch = Mathf.Lerp(0.88f, 1.24f, truck.CurrentSlipIntensity);

            // Wind loop driven by dynamic WeatherSystem
            float targetWind = Mathf.Clamp01(WindIntensity) * 0.16f;
            _windSrc.volume = Mathf.Lerp(_windSrc.volume, targetWind, Time.deltaTime * 2.5f);
            _windSrc.pitch = Mathf.Lerp(0.75f, 1.25f, WindIntensity);
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            AudioListener.volume = IsMuted ? 0f : 1f;
        }

        public void PlayStar() => PlayOneShot(_starClip, 0.58f);
        public void PlayCheckpoint() => PlayOneShot(_checkpointClip, 0.55f);
        public void PlayBarrelHit(float intensity) => PlayOneShot(_barrelClip, Mathf.Lerp(0.25f, 0.85f, intensity));
        public void PlayWoodHit(float intensity) => PlayOneShot(_woodClip, Mathf.Lerp(0.22f, 0.72f, intensity));
        public void PlayMetalHit(float intensity) => PlayOneShot(_metalClip, Mathf.Lerp(0.22f, 0.70f, intensity));
        public void PlayExplosion() => PlayOneShot(_explosionClip, 0.90f);
        public void PlayBoost() => PlayOneShot(_boostClip, 0.58f);
        public void PlayFireRing() => PlayOneShot(_fireRingClip, 0.65f);
        public void PlayCrack() => PlayOneShot(_crackClip, 0.45f);
        public void PlayVictory() => PlayOneShot(_victoryClip, 0.80f);
        public void PlayRespawn() => PlayOneShot(_respawnClip, 0.42f);

        private void PlayOneShot(AudioClip clip, float vol)
        {
            if (IsMuted || clip == null || _sfxSrc == null) return;
            _sfxSrc.PlayOneShot(clip, vol);
        }

        private static AudioClip CreateEngineClip(int sr)
        {
            int len = sr;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float s = Mathf.Sin(t * 2f * Mathf.PI * 58f) * 0.48f
                        + Mathf.Sin(t * 2f * Mathf.PI * 116f) * 0.28f
                        + Mathf.Sin(t * 2f * Mathf.PI * 174f) * 0.14f
                        + Mathf.Sin(t * 2f * Mathf.PI * 29f) * 0.18f;
                data[i] = Mathf.Clamp(s * 0.62f, -1f, 1f);
            }
            var clip = AudioClip.Create("EngineLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseClip(int sr, float dur, float amp, float smooth)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float n = Random.Range(-1f, 1f);
                prev = prev * smooth + n * (1f - smooth);
                data[i] = prev * amp;
            }
            var clip = AudioClip.Create("NoiseLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSkidClip(int sr)
        {
            int len = Mathf.RoundToInt(sr * 0.6f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float screech = Mathf.Sin(t * 2f * Mathf.PI * (1480f + Mathf.Sin(t * 42f) * 140f)) * 0.35f;
                float hiss = Random.Range(-0.45f, 0.45f);
                data[i] = Mathf.Clamp((screech + hiss) * 0.55f, -1f, 1f);
            }
            var clip = AudioClip.Create("SkidLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChimeClip(int sr, float[] freqs, float dur)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            float seg = (float)len / freqs.Length;
            for (int i = 0; i < len; i++)
            {
                int idx = Mathf.Min(freqs.Length - 1, Mathf.FloorToInt(i / seg));
                float t = (float)i / sr;
                float local = (i - idx * seg) / seg;
                float env = Mathf.Sin(Mathf.Clamp01(local) * Mathf.PI) * (1f - (float)i / len * 0.30f);
                data[i] = Mathf.Sin(t * 2f * Mathf.PI * freqs[idx]) * env * 0.52f;
            }
            var clip = AudioClip.Create("Chime", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateThudClip(int sr, float fStart, float fEnd, float dur, float grit)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * (1f / dur) * 4.2f);
                float freq = Mathf.Lerp(fStart, fEnd, t / dur);
                float hit = Mathf.Sin(t * 2f * Mathf.PI * freq) + Random.Range(-grit, grit);
                data[i] = Mathf.Clamp(hit * env * 0.72f, -1f, 1f);
            }
            var clip = AudioClip.Create("Thud", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateMetalClangClip(int sr, float dur)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 14f);
                float ring = Mathf.Sin(t * 2f * Mathf.PI * 520f) * 0.45f
                           + Mathf.Sin(t * 2f * Mathf.PI * 890f) * 0.35f
                           + Mathf.Sin(t * 2f * Mathf.PI * 1310f) * 0.2f;
                data[i] = Mathf.Clamp(ring * env * 0.7f, -1f, 1f);
            }
            var clip = AudioClip.Create("MetalClang", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateExplosionClip(int sr, float dur)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 5.2f);
                float boom = Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(110f, 32f, t / dur)) * 0.65f;
                float n = Random.Range(-1f, 1f);
                prev = prev * 0.78f + n * 0.22f;
                data[i] = Mathf.Clamp((boom + prev * 0.9f) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("Explosion", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSweepClip(int sr, float fStart, float fEnd, float dur)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float freq = Mathf.Lerp(fStart, fEnd, u);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(u * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * 0.45f;
            }
            var clip = AudioClip.Create("Sweep", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
