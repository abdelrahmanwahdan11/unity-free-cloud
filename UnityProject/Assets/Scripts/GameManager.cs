using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Central coordinator for the 50-level campaign, 4-tire physics selection,
    /// dynamic weather engine, checkpoints, fall recovery, and PlayerPrefs persistence.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public OffRoadTruckController truck;
        public FollowCameraController cameraController;
        public HudController hud;
        public ProceduralAudio audioSystem;
        public LevelBuilder levelBuilder;
        public WeatherSystem weatherSystem;
        public MultiplayerSyncController multiplayerSync;
        public StuntTracker stuntTracker;

        public float killY = -16f;

        public int CurrentLevel { get; private set; } = 1;
        public int StarsCollected { get; private set; }
        public int TotalStars { get; private set; } = 10;
        public int BarrelsKnocked { get; private set; }
        public float ElapsedTime { get; private set; }
        public bool IsFinished { get; private set; }
        public float FinishZ { get; private set; } = 220f;
        public float CourseProgress => truck == null ? 0f : Mathf.Clamp01(truck.transform.position.z / Mathf.Max(1f, FinishZ));

        private Vector3 _checkpointPos = new Vector3(0f, 1.05f, 0f);
        private Quaternion _checkpointRot = Quaternion.identity;
        private int _activeCheckpoint = -1;

        private void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            TireType savedTire = SaveSystem.GetSavedTire();
            if (truck != null) truck.SetTireType(savedTire);

            int startLevel = SaveSystem.GetLastLevel();
            LoadLevel(startLevel);
        }

        private void Update()
        {
            if (!IsFinished)
            {
                ElapsedTime += Time.deltaTime;
                if (truck != null && truck.transform.position.y < killY)
                {
                    RespawnAtCheckpoint();
                }
            }

            if (Input.GetKeyDown(KeyCode.R)) RestartGame();
            else if (Input.GetKeyDown(KeyCode.C) && !IsFinished) RespawnAtCheckpoint();
            else if (Input.GetKeyDown(KeyCode.V) && cameraController != null)
            {
                cameraController.ToggleCameraMode();
                if (hud != null) hud.RefreshCamLabel();
            }
            else if (Input.GetKeyDown(KeyCode.M) && audioSystem != null)
            {
                audioSystem.ToggleMute();
                if (hud != null) hud.RefreshMuteLabel();
            }
            else if (Input.GetKeyDown(KeyCode.T)) CycleWeather();
            else if (Input.GetKeyDown(KeyCode.L) && hud != null) hud.ToggleLevelSelect();
        }

        public void LoadLevel(int level)
        {
            CurrentLevel = Mathf.Clamp(level, 1, SaveSystem.TotalLevels);
            SaveSystem.SetLastLevel(CurrentLevel);

            Time.timeScale = 1f;
            IsFinished = false;
            StarsCollected = 0;
            BarrelsKnocked = 0;
            ElapsedTime = 0f;
            _activeCheckpoint = -1;
            if (stuntTracker != null) stuntTracker.ResetSession();

            if (levelBuilder != null)
            {
                levelBuilder.BuildLevel(CurrentLevel);
                FinishZ = levelBuilder.FinishZ;
                TotalStars = levelBuilder.TotalStars;
                _checkpointPos = levelBuilder.SpawnPosition;
            }
            else
            {
                _checkpointPos = new Vector3(0f, 1.05f, 0f);
            }
            if (multiplayerSync != null) _checkpointPos += multiplayerSync.GetSpawnOffset();
            _checkpointRot = Quaternion.identity;

            WorldTheme world = WorldMeta.GetWorldForLevel(CurrentLevel);
            WeatherType defWeather = WorldMeta.GetDefaultWeather(world, CurrentLevel);
            if (weatherSystem != null)
            {
                weatherSystem.CurrentWorld = world;
                weatherSystem.BaseWindStrength = levelBuilder != null ? levelBuilder.RecommendedWindStrength : 0f;
                weatherSystem.ApplyWeather(defWeather);
            }

            if (truck != null)
            {
                truck.ControlsLocked = false;
                truck.TeleportTo(_checkpointPos, _checkpointRot);
            }
            if (cameraController != null) cameraController.ResetCamera();
            if (multiplayerSync != null) multiplayerSync.OnLevelRebuilt();
            if (hud != null)
            {
                hud.CloseModals();
                hud.HideVictory();
                hud.RefreshMetaBadges();
                hud.ShowToast($"LEVEL {CurrentLevel}  {WorldMeta.GetWorldShortName(world)}", 2.0f);
            }
        }

        public void NextLevel()
        {
            int next = CurrentLevel < SaveSystem.TotalLevels ? CurrentLevel + 1 : 1;
            LoadLevel(next);
        }

        public void RestartGame()
        {
            LoadLevel(CurrentLevel);
        }

        public void SelectTire(TireType tire)
        {
            SaveSystem.SetSavedTire(tire);
            if (truck != null) truck.SetTireType(tire);
            if (hud != null)
            {
                hud.RefreshMetaBadges();
                hud.RefreshTireButtons();
                hud.ShowToast($"TIRES: {TireSpec.Get(tire).shortName}", 1.4f);
            }
        }

        public void CycleWeather()
        {
            if (weatherSystem == null) return;
            int next = ((int)weatherSystem.CurrentWeather + 1) % 4;
            var wt = (WeatherType)next;
            weatherSystem.BaseWindStrength = wt == WeatherType.HeavyRain ? 3400f : 0f;
            weatherSystem.ApplyWeather(wt);
            if (multiplayerSync != null) multiplayerSync.BroadcastWorldStateNow();
            if (hud != null)
            {
                hud.RefreshMetaBadges();
                hud.ShowToast($"WEATHER: {WorldMeta.GetWeatherShortName(wt)}", 1.5f);
            }
        }

        public void RegisterStarCollected()
        {
            StarsCollected++;
            if (audioSystem != null) audioSystem.PlayStar();
            if (stuntTracker != null) stuntTracker.AwardStarBonus();
            else if (hud != null) hud.ShowToast($"STAR {StarsCollected}/{TotalStars}  +NITRO", 1.25f);
        }

        public void RegisterBarrelKnocked()
        {
            BarrelsKnocked++;
            if (stuntTracker != null) stuntTracker.AwardBarrelBonus();
        }

        public void ActivateCheckpoint(int index, Vector3 pos, Quaternion rot)
        {
            if (index <= _activeCheckpoint) return;
            _activeCheckpoint = index;
            _checkpointPos = pos;
            _checkpointRot = rot;
            if (audioSystem != null) audioSystem.PlayCheckpoint();
            if (hud != null) hud.ShowToast($"CHECKPOINT {index + 1}", 1.6f);
        }

        public void RespawnAtCheckpoint()
        {
            if (truck == null || IsFinished) return;
            if (levelBuilder != null) levelBuilder.ResetBreakables();
            truck.TeleportTo(_checkpointPos, _checkpointRot);
            if (cameraController != null) cameraController.ResetCamera();
            if (audioSystem != null) audioSystem.PlayRespawn();
            if (hud != null) hud.ShowToast("RESPAWNED", 1.2f);
        }

        public void TriggerVictory()
        {
            if (IsFinished) return;
            IsFinished = true;
            SaveSystem.RecordLevelComplete(CurrentLevel, StarsCollected, TotalStars, ElapsedTime);

            if (multiplayerSync != null) multiplayerSync.NotifyLocalFinished(ElapsedTime, StarsCollected);
            if (truck != null) truck.ControlsLocked = true;
            if (cameraController != null) cameraController.EnterVictoryOrbit();
            if (audioSystem != null) audioSystem.PlayVictory();
            if (hud != null)
            {
                hud.ShowVictory(CurrentLevel, ElapsedTime, StarsCollected, TotalStars, BarrelsKnocked, SaveSystem.GetLevelStars(CurrentLevel));
            }
        }
    }
}
