using UnityEngine;
using UnityEngine.UI;

namespace BridgeStunt
{
    /// <summary>
    /// Live HUD updater and responsive Portrait/Landscape layout manager
    /// for speed, nitro gauge, stars, barrels, progress bar, timer, and victory overlay.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        [Header("References")]
        public OffRoadTruckController truck;
        public GameManager gameManager;
        public FollowCameraController cameraController;
        public ProceduralAudio audioSystem;

        [Header("HUD Readouts")]
        public Text speedValueText;
        public Text gearText;
        public Image speedFillBar;
        public Image nitroFillBar;
        public Image progressFillBar;
        public Text starsText;
        public Text timerText;
        public Text barrelsText;
        public Text toastText;

        [Header("Responsive Containers")]
        public CanvasScaler canvasScaler;
        public RectTransform leftControlsGroup;
        public RectTransform rightControlsGroup;
        public RectTransform topStatsGroup;

        [Header("Touch Controls")]
        public TouchButton leftBtn;
        public TouchButton rightBtn;
        public TouchButton brakeBtn;
        public TouchButton gasBtn;
        public TouchButton nitroBtn;

        [Header("Action Buttons")]
        public Button retryBtn;
        public Button checkpointBtn;
        public Button camBtn;
        public Button muteBtn;
        public Text muteLabel;

        [Header("Victory Overlay")]
        public GameObject victoryPanel;
        public Text victoryStatsText;
        public Button victoryRetryBtn;

        private float _toastTimer;
        private int _lastW = -1;
        private int _lastH = -1;

        private void Start()
        {
            if (leftBtn != null) leftBtn.OnStateChanged = v => { if (truck != null) truck.TouchLeft = v; };
            if (rightBtn != null) rightBtn.OnStateChanged = v => { if (truck != null) truck.TouchRight = v; };
            if (brakeBtn != null) brakeBtn.OnStateChanged = v => { if (truck != null) truck.TouchBrake = v; };
            if (gasBtn != null) gasBtn.OnStateChanged = v => { if (truck != null) truck.TouchGas = v; };
            if (nitroBtn != null) nitroBtn.OnStateChanged = v => { if (truck != null) truck.TouchNitro = v; };

            if (retryBtn != null) retryBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.RestartGame(); });
            if (checkpointBtn != null) checkpointBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.RespawnAtCheckpoint(); });
            if (camBtn != null) camBtn.onClick.AddListener(() => { if (cameraController != null) cameraController.ToggleCameraMode(); });
            if (muteBtn != null) muteBtn.onClick.AddListener(() =>
            {
                if (audioSystem == null) return;
                audioSystem.ToggleMute();
                if (muteLabel != null) muteLabel.text = audioSystem.IsMuted ? "MUTE" : "SFX";
            });
            if (victoryRetryBtn != null) victoryRetryBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.RestartGame(); });

            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (toastText != null) toastText.text = "";

            ApplyResponsiveLayout();
        }

        private void Update()
        {
            if (Screen.width != _lastW || Screen.height != _lastH)
            {
                ApplyResponsiveLayout();
            }

            if (truck != null)
            {
                int spd = Mathf.RoundToInt(truck.CurrentSpeedKmh);
                if (speedValueText != null) speedValueText.text = spd.ToString();
                if (speedFillBar != null) speedFillBar.fillAmount = Mathf.Clamp01(truck.CurrentSpeedKmh / 130f);
                if (nitroFillBar != null)
                {
                    nitroFillBar.fillAmount = Mathf.Clamp01(truck.NitroAmount / 100f);
                    nitroFillBar.color = truck.IsNitroActive
                        ? new Color(0.18f, 0.95f, 1.0f, 1f)
                        : new Color(0.95f, 0.65f, 0.12f, 1f);
                }
                if (gearText != null)
                {
                    gearText.text = truck.CurrentGear == -1 ? "R" : (truck.CurrentGear == 0 ? "N" : "D" + truck.CurrentGear);
                }
            }

            if (gameManager != null)
            {
                if (starsText != null) starsText.text = $"{gameManager.StarsCollected}/{gameManager.TotalStars}";
                if (barrelsText != null) barrelsText.text = $"BARRELS {gameManager.BarrelsKnocked}";
                if (progressFillBar != null) progressFillBar.fillAmount = gameManager.CourseProgress;
                if (timerText != null)
                {
                    int totalSec = Mathf.FloorToInt(gameManager.ElapsedTime);
                    int min = totalSec / 60;
                    int sec = totalSec % 60;
                    timerText.text = $"{min:00}:{sec:00}";
                }
            }

            if (_toastTimer > 0f && toastText != null)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f) toastText.text = "";
            }
        }

        public void ShowToast(string message, float duration = 2.0f)
        {
            if (toastText == null) return;
            toastText.text = message;
            _toastTimer = duration;
        }

        public void ShowVictory(float elapsedTime, int stars, int totalStars, int barrels)
        {
            if (victoryPanel != null) victoryPanel.SetActive(true);
            if (victoryStatsText != null)
            {
                int totalSec = Mathf.FloorToInt(elapsedTime);
                int tenths = Mathf.FloorToInt((elapsedTime - totalSec) * 10f);
                int min = totalSec / 60;
                int sec = totalSec % 60;
                victoryStatsText.text =
                    $"TIME  {min:00}:{sec:00}.{tenths}\n" +
                    $"STARS  {stars} / {totalStars}\n" +
                    $"BARRELS  {barrels}";
            }
        }

        private void ApplyResponsiveLayout()
        {
            _lastW = Screen.width;
            _lastH = Screen.height;
            bool portrait = _lastH > _lastW;

            if (canvasScaler != null)
            {
                canvasScaler.matchWidthOrHeight = portrait ? 0.12f : 0.72f;
            }

            float ctrlScale = portrait ? 0.92f : 1.0f;
            if (leftControlsGroup != null)
            {
                leftControlsGroup.localScale = Vector3.one * ctrlScale;
                leftControlsGroup.anchoredPosition = portrait ? new Vector2(26f, 44f) : new Vector2(36f, 28f);
            }
            if (rightControlsGroup != null)
            {
                rightControlsGroup.localScale = Vector3.one * ctrlScale;
                rightControlsGroup.anchoredPosition = portrait ? new Vector2(-26f, 44f) : new Vector2(-36f, 28f);
            }
            if (topStatsGroup != null)
            {
                topStatsGroup.localScale = Vector3.one * (portrait ? 0.85f : 1.0f);
            }
        }
    }
}
