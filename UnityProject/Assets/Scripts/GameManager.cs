using UnityEngine;
using UnityEngine.SceneManagement;

namespace BridgeStunt
{
    /// <summary>
    /// Central game coordinator handling timer, stars, barrels, checkpoints,
    /// fall-off respawn, victory flow, and keyboard shortcuts.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public OffRoadTruckController truck;
        public FollowCameraController cameraController;
        public HudController hud;
        public ProceduralAudio audioSystem;

        public Vector3 initialSpawnPos = new Vector3(0f, 1.45f, 0f);
        public float finishZ = 222f;
        public float killY = -14f;
        public int TotalStars = 10;

        public int StarsCollected { get; private set; }
        public int BarrelsKnocked { get; private set; }
        public float ElapsedTime { get; private set; }
        public bool IsFinished { get; private set; }
        public float CourseProgress => truck == null ? 0f : Mathf.Clamp01(truck.transform.position.z / Mathf.Max(1f, finishZ));

        private Vector3 _checkpointPos;
        private Quaternion _checkpointRot = Quaternion.identity;
        private int _activeCheckpoint = -1;

        private void Start()
        {
            _checkpointPos = initialSpawnPos;
            _checkpointRot = Quaternion.identity;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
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

            if (Input.GetKeyDown(KeyCode.R))
            {
                RestartGame();
            }
            else if (Input.GetKeyDown(KeyCode.C) && !IsFinished)
            {
                RespawnAtCheckpoint();
            }
            else if (Input.GetKeyDown(KeyCode.V) && cameraController != null)
            {
                cameraController.ToggleCameraMode();
            }
            else if (Input.GetKeyDown(KeyCode.M) && audioSystem != null)
            {
                audioSystem.ToggleMute();
            }
        }

        public void RegisterStarCollected()
        {
            StarsCollected++;
            if (audioSystem != null) audioSystem.PlayStar();
            if (hud != null) hud.ShowToast($"STAR {StarsCollected}/{TotalStars}  +NITRO", 1.35f);
        }

        public void RegisterBarrelKnocked()
        {
            BarrelsKnocked++;
        }

        public void ActivateCheckpoint(int index, Vector3 pos, Quaternion rot)
        {
            if (index <= _activeCheckpoint) return;
            _activeCheckpoint = index;
            _checkpointPos = pos;
            _checkpointRot = rot;
            if (audioSystem != null) audioSystem.PlayCheckpoint();
            if (hud != null) hud.ShowToast($"CHECKPOINT {index + 1}", 1.8f);
        }

        public void RespawnAtCheckpoint()
        {
            if (truck == null || IsFinished) return;
            truck.TeleportTo(_checkpointPos, _checkpointRot);
            if (cameraController != null) cameraController.ResetCamera();
            if (audioSystem != null) audioSystem.PlayRespawn();
            if (hud != null) hud.ShowToast("RESPAWNED", 1.2f);
        }

        public void TriggerVictory()
        {
            if (IsFinished) return;
            IsFinished = true;
            if (truck != null) truck.ControlsLocked = true;
            if (cameraController != null) cameraController.EnterVictoryOrbit();
            if (audioSystem != null) audioSystem.PlayVictory();
            if (hud != null) hud.ShowVictory(ElapsedTime, StarsCollected, TotalStars, BarrelsKnocked);
        }

        public void RestartGame()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
