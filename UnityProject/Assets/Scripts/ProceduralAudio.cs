using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Synthesizes lightweight WebGL-safe audio clips at runtime using AudioClip.Create.
    /// Zero external audio files required.
    /// </summary>
    public class ProceduralAudio : MonoBehaviour
    {
        public OffRoadTruckController truck;
        public bool IsMuted { get; private set; }

        private AudioSource _engineSrc;
        private AudioSource _nitroSrc;
        private AudioSource _sfxSrc;

        private AudioClip _starClip;
        private AudioClip _checkpointClip;
        private AudioClip _barrelClip;
        private AudioClip _boostClip;
        private AudioClip _victoryClip;
        private AudioClip _respawnClip;

        private void Start()
        {
            const int sr = 22050;

            _engineSrc = gameObject.AddComponent<AudioSource>();
            _engineSrc.loop = true;
            _engineSrc.playOnAwake = false;
            _engineSrc.volume = 0.08f;
            _engineSrc.clip = CreateEngineClip(sr);

            _nitroSrc = gameObject.AddComponent<AudioSource>();
            _nitroSrc.loop = true;
            _nitroSrc.playOnAwake = false;
            _nitroSrc.volume = 0f;
            _nitroSrc.clip = CreateNoiseClip(sr, 0.8f, 0.35f);

            _sfxSrc = gameObject.AddComponent<AudioSource>();
            _sfxSrc.playOnAwake = false;
            _sfxSrc.volume = 0.45f;

            _starClip = CreateChimeClip(sr, new[] { 659f, 880f, 1318f }, 0.32f);
            _checkpointClip = CreateChimeClip(sr, new[] { 523f, 784f }, 0.38f);
            _barrelClip = CreateThudClip(sr, 0.18f);
            _boostClip = CreateSweepClip(sr, 260f, 920f, 0.45f);
            _victoryClip = CreateChimeClip(sr, new[] { 523f, 659f, 784f, 1046f }, 0.9f);
            _respawnClip = CreateSweepClip(sr, 480f, 220f, 0.28f);

            _engineSrc.Play();
            _nitroSrc.Play();
        }

        private void Update()
        {
            if (IsMuted || truck == null)
            {
                if (_engineSrc != null) _engineSrc.volume = 0f;
                if (_nitroSrc != null) _nitroSrc.volume = 0f;
                return;
            }

            float speedRatio = Mathf.Clamp01(truck.CurrentSpeedKmh / 100f);
            _engineSrc.pitch = Mathf.Lerp(0.68f, 1.85f, speedRatio);
            _engineSrc.volume = truck.ControlsLocked ? 0.02f : Mathf.Lerp(0.055f, 0.14f, speedRatio);

            float targetNitroVol = (truck.IsNitroActive && !truck.ControlsLocked) ? 0.18f : 0f;
            _nitroSrc.volume = Mathf.Lerp(_nitroSrc.volume, targetNitroVol, Time.deltaTime * 8f);
            _nitroSrc.pitch = Mathf.Lerp(0.9f, 1.35f, speedRatio);
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            AudioListener.volume = IsMuted ? 0f : 1f;
        }

        public void PlayStar() => PlayOneShot(_starClip, 0.6f);
        public void PlayCheckpoint() => PlayOneShot(_checkpointClip, 0.55f);
        public void PlayBarrelHit(float intensity) => PlayOneShot(_barrelClip, Mathf.Lerp(0.25f, 0.85f, intensity));
        public void PlayBoost() => PlayOneShot(_boostClip, 0.55f);
        public void PlayVictory() => PlayOneShot(_victoryClip, 0.75f);
        public void PlayRespawn() => PlayOneShot(_respawnClip, 0.4f);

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
                float s = Mathf.Sin(t * 2f * Mathf.PI * 62f) * 0.55f
                        + Mathf.Sin(t * 2f * Mathf.PI * 124f) * 0.25f
                        + Mathf.Sin(t * 2f * Mathf.PI * 31f) * 0.2f;
                data[i] = Mathf.Clamp(s * 0.6f, -1f, 1f);
            }
            var clip = AudioClip.Create("EngineLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseClip(int sr, float dur, float amp)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float n = Random.Range(-1f, 1f);
                prev = prev * 0.65f + n * 0.35f;
                data[i] = prev * amp;
            }
            var clip = AudioClip.Create("NitroNoise", len, 1, sr, false);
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
                float env = Mathf.Sin(Mathf.Clamp01(local) * Mathf.PI) * (1f - (float)i / len * 0.35f);
                data[i] = Mathf.Sin(t * 2f * Mathf.PI * freqs[idx]) * env * 0.55f;
            }
            var clip = AudioClip.Create("Chime", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateThudClip(int sr, float dur)
        {
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 22f);
                float freq = Mathf.Lerp(160f, 55f, t / dur);
                float hit = Mathf.Sin(t * 2f * Mathf.PI * freq) + Random.Range(-0.25f, 0.25f);
                data[i] = Mathf.Clamp(hit * env * 0.7f, -1f, 1f);
            }
            var clip = AudioClip.Create("BarrelThud", len, 1, sr, false);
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
