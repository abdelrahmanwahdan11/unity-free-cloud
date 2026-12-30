using System.Runtime.InteropServices;
using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Tracks real-time stunts: Air Time, Frontflips, Backflips, Barrel Rolls, and Drift Chains.
    /// Awards score, combo multiplier, nitro refills, mobile haptic bursts, and saves best score.
    /// </summary>
    public class StuntTracker : MonoBehaviour
    {
        public OffRoadTruckController truck;
        public GameManager gameManager;
        public HudController hud;

        public int SessionScore { get; private set; }
        public int BestScore { get; private set; }
        public int ComboMultiplier { get; private set; } = 1;
        public float CurrentAirTime { get; private set; }
        public float TopSpeedKmh { get; private set; }
        public float MaxAirTime { get; private set; }
        public float BestTopSpeedKmh { get; private set; }

        private bool _wasGrounded = true;
        private bool _launchAwarded;
        private float _airPitchAccum;
        private float _airRollAccum;
        private float _prevPitch;
        private float _prevRoll;
        private float _driftTimer;
        private float _comboDecayTimer;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void MP_Vibrate(int ms);
#endif

        private void Awake()
        {
            BestScore = PlayerPrefs.GetInt("sb_best_score", 0);
            BestTopSpeedKmh = PlayerPrefs.GetFloat("sb_best_speed", 0f);
        }

        public void ResetSession()
        {
            SessionScore = 0;
            ComboMultiplier = 1;
            CurrentAirTime = 0f;
            TopSpeedKmh = 0f;
            MaxAirTime = 0f;
            _launchAwarded = false;
            _airPitchAccum = 0f;
            _airRollAccum = 0f;
            _driftTimer = 0f;
            _comboDecayTimer = 0f;
            _wasGrounded = true;
        }

        private void Update()
        {
            if (truck == null || (gameManager != null && gameManager.IsFinished)) return;

            if (truck.CurrentSpeedKmh > TopSpeedKmh)
            {
                TopSpeedKmh = truck.CurrentSpeedKmh;
                if (TopSpeedKmh > BestTopSpeedKmh)
                {
                    BestTopSpeedKmh = TopSpeedKmh;
                    PlayerPrefs.SetFloat("sb_best_speed", BestTopSpeedKmh);
                }
            }

            if (!_launchAwarded && gameManager != null && gameManager.ElapsedTime < 1.8f && truck.CurrentSpeedKmh > 28f)
            {
                _launchAwarded = true;
                truck.TriggerSpeedBoost(0.65f, 3800f);
                AwardStunt(150, "LAUNCH BOOST!", 15f, 30);
            }

            if (_comboDecayTimer > 0f)
            {
                _comboDecayTimer -= Time.deltaTime;
                if (_comboDecayTimer <= 0f) ComboMultiplier = 1;
            }

            bool grounded = truck.IsGrounded;
            Vector3 e = truck.transform.eulerAngles;

            if (!grounded)
            {
                if (_wasGrounded)
                {
                    CurrentAirTime = 0f;
                    _airPitchAccum = 0f;
                    _airRollAccum = 0f;
                    _prevPitch = e.x;
                    _prevRoll = e.z;
                }
                else
                {
                    CurrentAirTime += Time.deltaTime;
                    if (CurrentAirTime > MaxAirTime) MaxAirTime = CurrentAirTime;
                    _airPitchAccum += Mathf.DeltaAngle(_prevPitch, e.x);
                    _airRollAccum += Mathf.DeltaAngle(_prevRoll, e.z);
                    _prevPitch = e.x;
                    _prevRoll = e.z;
                }
            }
            else
            {
                if (!_wasGrounded && CurrentAirTime >= 0.55f)
                {
                    bool cleanLanding = Vector3.Dot(truck.transform.up, Vector3.up) > 0.62f;
                    if (cleanLanding)
                    {
                        int pts = Mathf.RoundToInt(CurrentAirTime * 180f);
                        string label = $"AIR {CurrentAirTime:F1}s";

                        int flips = Mathf.FloorToInt(Mathf.Abs(_airPitchAccum) / 290f);
                        if (flips > 0)
                        {
                            pts += flips * 500;
                            label = _airPitchAccum < 0f ? (flips > 1 ? $"{flips}x BACKFLIP!" : "BACKFLIP!") : (flips > 1 ? $"{flips}x FRONTFLIP!" : "FRONTFLIP!");
                        }

                        int rolls = Mathf.FloorToInt(Mathf.Abs(_airRollAccum) / 290f);
                        if (rolls > 0)
                        {
                            pts += rolls * 450;
                            label = rolls > 1 ? $"{rolls}x BARREL ROLL!" : "BARREL ROLL!";
                        }

                        AwardStunt(pts, label, 28f, 45);
                    }
                    CurrentAirTime = 0f;
                }

                // Drift chain scoring while handbraking at speed
                if (truck.IsHandbrakeActive && truck.CurrentSpeedKmh > 20f)
                {
                    _driftTimer += Time.deltaTime;
                    if (_driftTimer >= 0.75f)
                    {
                        _driftTimer = 0f;
                        AwardStunt(160, "DRIFT!", 12f, 20);
                    }
                }
                else
                {
                    _driftTimer = Mathf.Max(0f, _driftTimer - Time.deltaTime * 2f);
                }
            }

            _wasGrounded = grounded;
        }

        public void AwardStunt(int basePoints, string label, float nitroBonus = 10f, int vibrateMs = 25)
        {
            ComboMultiplier = Mathf.Clamp(ComboMultiplier + (basePoints >= 400 ? 1 : 0), 1, 5);
            int gained = basePoints * ComboMultiplier;
            SessionScore += gained;
            _comboDecayTimer = 5.5f;

            if (SessionScore > BestScore)
            {
                BestScore = SessionScore;
                PlayerPrefs.SetInt("sb_best_score", BestScore);
            }

            if (truck != null && nitroBonus > 0f) truck.AddNitro(nitroBonus);
            if (hud != null)
            {
                string multStr = ComboMultiplier > 1 ? $" x{ComboMultiplier}" : "";
                hud.ShowToast($"{label}  +{gained}{multStr}", 1.55f);
            }
            TriggerHaptic(vibrateMs);
        }

        public void AwardStarBonus() => AwardStunt(120, "STAR", 18f, 22);
        public void AwardBarrelBonus() => AwardStunt(90, "SMASH!", 8f, 35);

        public static void TriggerHaptic(int ms)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { MP_Vibrate(ms); } catch { }
#endif
        }
    }
}
