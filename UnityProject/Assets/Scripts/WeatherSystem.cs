using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Dynamic weather engine affecting visuals (skybox, sun, fog, ambient, rain/snow particles,
    /// wet surface gloss, neon glow, truck headlights) and physics (crosswind gusts + tire grip).
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        public Light sunLight;
        public Material skyboxMat;
        public OffRoadTruckController truck;
        public ProceduralAudio audioSystem;
        public LevelSharedAssets assets;
        public ParticleSystem rainParticles;
        public ParticleSystem snowParticles;

        public WeatherType CurrentWeather { get; private set; } = WeatherType.ClearDay;
        public float BaseWindStrength { get; set; }
        public float CurrentWindForceX { get; private set; }

        private float _gustTimer;
        private float _gustTarget;

        private void LateUpdate()
        {
            if (truck == null) return;
            Vector3 follow = truck.transform.position + new Vector3(0f, 14f, 10f);
            if (rainParticles != null && rainParticles.isPlaying) rainParticles.transform.position = follow;
            if (snowParticles != null && snowParticles.isPlaying) snowParticles.transform.position = follow;
        }

        private void FixedUpdate()
        {
            if (CurrentWeather == WeatherType.HeavyRain || BaseWindStrength > 50f)
            {
                _gustTimer -= Time.fixedDeltaTime;
                if (_gustTimer <= 0f)
                {
                    _gustTimer = Random.Range(2.0f, 4.2f);
                    float maxW = CurrentWeather == WeatherType.HeavyRain ? Mathf.Max(BaseWindStrength, 3200f) : BaseWindStrength;
                    _gustTarget = Random.Range(-maxW, maxW);
                }
                CurrentWindForceX = Mathf.Lerp(CurrentWindForceX, _gustTarget, Time.fixedDeltaTime * 1.8f);
                if (truck != null) truck.ApplyExternalWind(new Vector3(CurrentWindForceX, 0f, 0f));
                if (audioSystem != null) audioSystem.WindIntensity = Mathf.Clamp01(Mathf.Abs(CurrentWindForceX) / 4200f);
            }
            else
            {
                CurrentWindForceX = Mathf.Lerp(CurrentWindForceX, 0f, Time.fixedDeltaTime * 3f);
                if (audioSystem != null) audioSystem.WindIntensity = 0f;
            }
        }

        public WorldTheme CurrentWorld { get; set; } = WorldTheme.SkyBridges;

        public void ApplyWeather(WeatherType weather)
        {
            CurrentWeather = weather;
            if (truck != null) truck.SetWeather(weather);

            SetParticles(rainParticles, weather == WeatherType.HeavyRain);
            SetParticles(snowParticles, weather == WeatherType.SnowFog);

            // Reset shared material gloss / neon emission defaults cleanly
            if (assets != null)
            {
                if (assets.woodBridge != null) assets.woodBridge.SetFloat("_Glossiness", weather == WeatherType.HeavyRain ? 0.80f : 0.28f);
                if (assets.envBridgePlankMats != null && assets.envBridgePlankMats.Length > 0 && assets.envBridgePlankMats[0] != null)
                    assets.envBridgePlankMats[0].SetFloat("_Glossiness", weather == WeatherType.HeavyRain ? 0.80f : 0.28f);
                if (assets.metalDeck != null) assets.metalDeck.SetFloat("_Glossiness", weather == WeatherType.HeavyRain ? 0.88f : 0.48f);
                if (assets.neonEdge != null)
                {
                    float e = (weather == WeatherType.NeonNight) ? 3.2f : 1.15f;
                    assets.neonEdge.SetColor("_EmissionColor", new Color(0.10f, 0.90f, 1.0f) * e);
                }
                if (assets.hazardTrim != null)
                {
                    if (weather == WeatherType.NeonNight)
                    {
                        assets.hazardTrim.EnableKeyword("_EMISSION");
                        assets.hazardTrim.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.12f) * 0.45f);
                    }
                    else
                    {
                        assets.hazardTrim.SetColor("_EmissionColor", Color.black);
                    }
                }
            }

            switch (weather)
            {
                case WeatherType.ClearDay:
                    if (CurrentWorld == WorldTheme.Industrial)
                    {
                        ConfigureSky(0.76f, new Color(0.54f, 0.56f, 0.62f), new Color(0.88f, 0.72f, 0.52f), 1.08f);
                        ConfigureSun(new Color(1.0f, 0.86f, 0.68f), 1.24f, 0.74f);
                        ConfigureAmbient(new Color(0.68f, 0.64f, 0.58f), new Color(0.82f, 0.72f, 0.58f), new Color(0.42f, 0.36f, 0.30f));
                        ConfigureFog(new Color(0.84f, 0.76f, 0.64f), 0.0032f);
                    }
                    else
                    {
                        ConfigureSky(0.58f, new Color(0.30f, 0.62f, 0.98f), new Color(0.84f, 0.91f, 0.98f), 1.12f);
                        ConfigureSun(new Color(1.0f, 0.96f, 0.88f), 1.28f, 0.72f);
                        ConfigureAmbient(new Color(0.56f, 0.74f, 0.96f), new Color(0.78f, 0.85f, 0.92f), new Color(0.45f, 0.43f, 0.38f));
                        ConfigureFog(new Color(0.76f, 0.87f, 0.97f), 0.0024f);
                    }
                    break;

                case WeatherType.HeavyRain:
                    ConfigureSky(0.90f, new Color(0.28f, 0.36f, 0.46f), new Color(0.36f, 0.42f, 0.50f), 0.78f);
                    ConfigureSun(new Color(0.72f, 0.82f, 0.96f), 0.65f, 0.45f);
                    ConfigureAmbient(new Color(0.32f, 0.40f, 0.50f), new Color(0.38f, 0.44f, 0.52f), new Color(0.20f, 0.24f, 0.30f));
                    ConfigureFog(new Color(0.38f, 0.46f, 0.56f), 0.0085f);
                    break;

                case WeatherType.SnowFog:
                    ConfigureSky(0.72f, new Color(0.68f, 0.84f, 0.96f), new Color(0.88f, 0.94f, 0.98f), 1.08f);
                    ConfigureSun(new Color(0.88f, 0.95f, 1.0f), 0.92f, 0.42f);
                    ConfigureAmbient(new Color(0.66f, 0.80f, 0.92f), new Color(0.80f, 0.88f, 0.96f), new Color(0.56f, 0.64f, 0.76f));
                    ConfigureFog(new Color(0.82f, 0.90f, 0.97f), 0.0165f);
                    break;

                case WeatherType.NeonNight:
                    if (CurrentWorld == WorldTheme.LegendGauntlet)
                    {
                        ConfigureSky(0.34f, new Color(0.10f, 0.06f, 0.26f), new Color(0.18f, 0.06f, 0.24f), 0.46f);
                        ConfigureSun(new Color(0.64f, 0.56f, 1.0f), 0.38f, 0.56f);
                        ConfigureAmbient(new Color(0.20f, 0.14f, 0.42f), new Color(0.28f, 0.12f, 0.38f), new Color(0.08f, 0.06f, 0.16f));
                        ConfigureFog(new Color(0.10f, 0.07f, 0.24f), 0.0052f);
                    }
                    else
                    {
                        ConfigureSky(0.30f, new Color(0.05f, 0.07f, 0.19f), new Color(0.09f, 0.06f, 0.18f), 0.42f);
                        ConfigureSun(new Color(0.52f, 0.62f, 1.0f), 0.34f, 0.55f);
                        ConfigureAmbient(new Color(0.14f, 0.18f, 0.38f), new Color(0.22f, 0.14f, 0.36f), new Color(0.07f, 0.08f, 0.16f));
                        ConfigureFog(new Color(0.07f, 0.08f, 0.20f), 0.0052f);
                    }
                    break;
            }
        }

        private void SetParticles(ParticleSystem ps, bool active)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.enabled = active;
            if (active && !ps.isPlaying) ps.Play();
            else if (!active && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void ConfigureSky(float thickness, Color skyTint, Color ground, float exp)
        {
            if (skyboxMat == null) return;
            skyboxMat.SetFloat("_AtmosphereThickness", thickness);
            skyboxMat.SetColor("_SkyTint", skyTint);
            skyboxMat.SetColor("_GroundColor", ground);
            skyboxMat.SetFloat("_Exposure", exp);
            RenderSettings.skybox = skyboxMat;
        }

        private void ConfigureSun(Color col, float intensity, float shadowStrength)
        {
            if (sunLight == null) return;
            sunLight.color = col;
            sunLight.intensity = intensity;
            sunLight.shadowStrength = shadowStrength;
        }

        private void ConfigureAmbient(Color sky, Color eq, Color gnd)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = gnd;
        }

        private void ConfigureFog(Color col, float density)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = col;
            RenderSettings.fogDensity = density;
        }
    }
}
