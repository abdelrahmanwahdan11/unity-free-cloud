using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Spins giant sculpted Blender wind turbine rotor blades smoothly with world wind speed.
    /// </summary>
    public class WindTurbineRotor : MonoBehaviour
    {
        public float degreesPerSecond = 68f;
        private WeatherSystem _weather;

        private void Start()
        {
            _weather = FindFirstObjectByType<WeatherSystem>();
        }

        private void Update()
        {
            float windBoost = 1.0f;
            if (_weather != null)
                windBoost = 1.0f + Mathf.Clamp01(Mathf.Abs(_weather.CurrentWindForceX) / 3600f) * 1.4f;
            transform.Rotate(0f, 0f, degreesPerSecond * windBoost * Time.deltaTime, Space.Self);
        }
    }
}
