using UnityEngine;
using UnityEngine.UI;

namespace BridgeStunt
{
    /// <summary>
    /// Responsive v2.0 mobile/desktop HUD with:
    /// - Speed, RPM bar, Gear, Nitro bar, Level/Weather/Tire/Wind readouts
    /// - Multi-touch steering/gas/brake/nitro controls (Portrait & Landscape)
    /// - Level Select modal (5 Worlds x 10 Levels = 50 levels with saved stars)
    /// - Tire Picker modal (4 physical tire types)
    /// - Victory overlay with Next Level / Levels / Replay
    /// </summary>
    public class HudController : MonoBehaviour
    {
        [Header("References")]
        public OffRoadTruckController truck;
        public GameManager gameManager;
        public FollowCameraController cameraController;
        public ProceduralAudio audioSystem;
        public WeatherSystem weatherSystem;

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
        public Text windText;

        [Header("Top Meta Badges")]
        public Button levelSelectBtn;
        public Text levelBtnLabel;
        public Button tireSelectBtn;
        public Text tireBtnLabel;
        public Button weatherBtn;
        public Text weatherBtnLabel;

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
        public TouchButton handbrakeBtn;
        public Button flipBtn;
        public Text assistText;

        [Header("Action Buttons")]
        public Button retryBtn;
        public Button checkpointBtn;
        public Button camBtn;
        public Text camLabel;
        public Button muteBtn;
        public Text muteLabel;

        [Header("Level Select Modal")]
        public GameObject levelModal;
        public Button closeLevelModalBtn;
        public Text campaignStarsText;
        public Button[] worldTabButtons;
        public Button[] levelCardButtons;
        public Text[] levelCardLabels;
        public Text[] levelCardSubLabels;
        public Image[] levelCardBgs;

        [Header("Tire Picker Modal")]
        public GameObject tireModal;
        public Button closeTireModalBtn;
        public Button[] tireButtons;
        public Image[] tireButtonBgs;

        [Header("Victory Overlay")]
        public GameObject victoryPanel;
        public Text victoryTitleText;
        public Text victoryStatsText;
        public Button victoryNextBtn;
        public Button victoryLevelsBtn;
        public Button victoryRetryBtn;

        private float _toastTimer;
        private int _lastW = -1;
        private int _lastH = -1;
        private int _selectedWorldIdx;

        private void Start()
        {
            if (leftBtn != null) leftBtn.OnStateChanged = v => { if (truck != null) truck.TouchLeft = v; };
            if (rightBtn != null) rightBtn.OnStateChanged = v => { if (truck != null) truck.TouchRight = v; };
            if (brakeBtn != null) brakeBtn.OnStateChanged = v => { if (truck != null) truck.TouchBrake = v; };
            if (gasBtn != null) gasBtn.OnStateChanged = v => { if (truck != null) truck.TouchGas = v; };
            if (nitroBtn != null) nitroBtn.OnStateChanged = v => { if (truck != null) truck.TouchNitro = v; };
            if (handbrakeBtn != null) handbrakeBtn.OnStateChanged = v => { if (truck != null) truck.TouchHandbrake = v; };
            if (flipBtn != null) flipBtn.onClick.AddListener(() => { if (truck != null) truck.TriggerFlipRecovery(); });

            if (retryBtn != null) retryBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.RestartGame(); });
            if (checkpointBtn != null) checkpointBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.RespawnAtCheckpoint(); });
            if (camBtn != null) camBtn.onClick.AddListener(() =>
            {
                if (cameraController == null) return;
                cameraController.ToggleCameraMode();
                RefreshCamLabel();
            });
            if (muteBtn != null) muteBtn.onClick.AddListener(() =>
            {
                if (audioSystem == null) return;
                audioSystem.ToggleMute();
                RefreshMuteLabel();
            });

            if (levelSelectBtn != null) levelSelectBtn.onClick.AddListener(ToggleLevelSelect);
            if (closeLevelModalBtn != null) closeLevelModalBtn.onClick.AddListener(CloseModals);
            if (tireSelectBtn != null) tireSelectBtn.onClick.AddListener(ToggleTireSelect);
            if (closeTireModalBtn != null) closeTireModalBtn.onClick.AddListener(CloseModals);
            if (weatherBtn != null) weatherBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.CycleWeather(); });

            if (worldTabButtons != null)
            {
                for (int i = 0; i < worldTabButtons.Length; i++)
                {
                    int wIdx = i;
                    if (worldTabButtons[i] != null) worldTabButtons[i].onClick.AddListener(() => ShowWorldTab(wIdx));
                }
            }

            if (levelCardButtons != null)
            {
                for (int i = 0; i < levelCardButtons.Length; i++)
                {
                    int cardIdx = i;
                    if (levelCardButtons[i] != null)
                    {
                        levelCardButtons[i].onClick.AddListener(() =>
                        {
                            int lvl = _selectedWorldIdx * 10 + cardIdx + 1;
                            if (gameManager != null) gameManager.LoadLevel(lvl);
                        });
                    }
                }
            }

            if (tireButtons != null)
            {
                for (int i = 0; i < tireButtons.Length; i++)
                {
                    TireType tt = (TireType)i;
                    if (tireButtons[i] != null)
                    {
                        tireButtons[i].onClick.AddListener(() =>
                        {
                            if (gameManager != null) gameManager.SelectTire(tt);
                            if (tireModal != null) tireModal.SetActive(false);
                        });
                    }
                }
            }

            if (victoryNextBtn != null) victoryNextBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.NextLevel(); });
            if (victoryLevelsBtn != null) victoryLevelsBtn.onClick.AddListener(() => { HideVictory(); OpenLevelSelect(); });
            if (victoryRetryBtn != null) victoryRetryBtn.onClick.AddListener(() => { if (gameManager != null) gameManager.RestartGame(); });

            CloseModals();
            HideVictory();
            if (toastText != null) toastText.text = "";
            RefreshMetaBadges();
            RefreshCamLabel();
            RefreshMuteLabel();
            ApplyResponsiveLayout();
        }

        private void Update()
        {
            if (Screen.width != _lastW || Screen.height != _lastH) ApplyResponsiveLayout();

            if (truck != null)
            {
                int spd = Mathf.RoundToInt(truck.CurrentSpeedKmh);
                if (speedValueText != null) speedValueText.text = spd.ToString();
                if (speedFillBar != null) speedFillBar.fillAmount = Mathf.Clamp01(truck.CurrentSpeedKmh / 138f);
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
                if (assistText != null)
                {
                    var st = gameManager != null ? gameManager.stuntTracker : null;
                    if (truck.IsHandbrakeActive) assistText.text = "DRIFT";
                    else if (truck.IsAbsActive) assistText.text = "ABS";
                    else if (truck.IsTcsActive) assistText.text = "TCS";
                    else if (!truck.IsGrounded && st != null && st.CurrentAirTime >= 0.25f) assistText.text = $"AIR {st.CurrentAirTime:F1}s";
                    else if (!truck.IsGrounded) assistText.text = "AIR";
                    else assistText.text = "";
                }
                if (flipBtn != null && flipBtn.gameObject.activeSelf != truck.IsFlipped)
                {
                    flipBtn.gameObject.SetActive(truck.IsFlipped);
                }
            }

            if (gameManager != null)
            {
                if (starsText != null) starsText.text = $"{gameManager.StarsCollected}/{gameManager.TotalStars}";
                if (barrelsText != null) barrelsText.text = $"BR {gameManager.BarrelsKnocked}";
                if (progressFillBar != null) progressFillBar.fillAmount = gameManager.CourseProgress;
                if (timerText != null)
                {
                    int totalSec = Mathf.FloorToInt(gameManager.ElapsedTime);
                    timerText.text = $"{totalSec / 60:00}:{totalSec % 60:00}";
                }
            }

            if (windText != null)
            {
                float wx = weatherSystem != null ? weatherSystem.CurrentWindForceX : 0f;
                if (Mathf.Abs(wx) > 550f)
                {
                    windText.text = wx > 0f ? $"WIND >> {Mathf.RoundToInt(Mathf.Abs(wx) / 100f)}" : $"WIND << {Mathf.RoundToInt(Mathf.Abs(wx) / 100f)}";
                }
                else
                {
                    var st = gameManager != null ? gameManager.stuntTracker : null;
                    if (st != null && (st.SessionScore > 0 || st.TopSpeedKmh >= 15f))
                    {
                        string mult = st.ComboMultiplier > 1 ? $" x{st.ComboMultiplier}" : "";
                        windText.text = $"PTS {st.SessionScore}{mult}  TOP {Mathf.RoundToInt(st.TopSpeedKmh)}";
                    }
                    else
                    {
                        windText.text = "";
                    }
                }
            }

            if (_toastTimer > 0f && toastText != null)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f) toastText.text = "";
            }
        }

        public void RefreshMetaBadges()
        {
            if (gameManager != null && levelBtnLabel != null)
                levelBtnLabel.text = $"LV {gameManager.CurrentLevel}/50";
            if (truck != null && tireBtnLabel != null)
                tireBtnLabel.text = TireSpec.Get(truck.CurrentTire).shortName;
            if (weatherSystem != null && weatherBtnLabel != null)
                weatherBtnLabel.text = WorldMeta.GetWeatherShortName(weatherSystem.CurrentWeather);
        }

        public void RefreshCamLabel()
        {
            if (camLabel != null && cameraController != null)
                camLabel.text = cameraController.GetModeLabel();
        }

        public void RefreshMuteLabel()
        {
            if (muteLabel != null && audioSystem != null)
                muteLabel.text = audioSystem.IsMuted ? "MUTE" : "SFX";
        }

        public void ToggleLevelSelect()
        {
            if (levelModal == null) return;
            if (levelModal.activeSelf) CloseModals();
            else OpenLevelSelect();
        }

        public void OpenLevelSelect()
        {
            if (tireModal != null) tireModal.SetActive(false);
            if (levelModal != null) levelModal.SetActive(true);
            int curLvl = gameManager != null ? gameManager.CurrentLevel : 1;
            ShowWorldTab((curLvl - 1) / 10);
        }

        public void ToggleTireSelect()
        {
            if (tireModal == null) return;
            bool open = !tireModal.activeSelf;
            CloseModals();
            if (open)
            {
                tireModal.SetActive(true);
                RefreshTireButtons();
            }
        }

        public void CloseModals()
        {
            if (levelModal != null) levelModal.SetActive(false);
            if (tireModal != null) tireModal.SetActive(false);
        }

        public void ShowWorldTab(int worldIdx)
        {
            _selectedWorldIdx = Mathf.Clamp(worldIdx, 0, 4);
            if (campaignStarsText != null)
                campaignStarsText.text = $"CAMPAIGN STARS: {SaveSystem.GetTotalCampaignStars()}/150";

            if (worldTabButtons != null)
            {
                for (int i = 0; i < worldTabButtons.Length; i++)
                {
                    if (worldTabButtons[i] == null) continue;
                    var img = worldTabButtons[i].GetComponent<Image>();
                    if (img != null)
                        img.color = (i == _selectedWorldIdx)
                            ? new Color(0.98f, 0.68f, 0.14f, 0.95f)
                            : new Color(0.14f, 0.24f, 0.38f, 0.90f);
                }
            }

            int curLvl = gameManager != null ? gameManager.CurrentLevel : 1;
            if (levelCardButtons != null)
            {
                for (int i = 0; i < levelCardButtons.Length; i++)
                {
                    int lvl = _selectedWorldIdx * 10 + i + 1;
                    int stars = SaveSystem.GetLevelStars(lvl);
                    float best = SaveSystem.GetLevelBestTime(lvl);
                    if (levelCardLabels != null && i < levelCardLabels.Length && levelCardLabels[i] != null)
                        levelCardLabels[i].text = lvl.ToString();
                    if (levelCardSubLabels != null && i < levelCardSubLabels.Length && levelCardSubLabels[i] != null)
                    {
                        string starStr = stars == 0 ? "---" : (stars == 1 ? "*" : (stars == 2 ? "**" : "***"));
                        string timeStr = best > 0.01f ? $"\n{Mathf.FloorToInt(best)}s" : "";
                        levelCardSubLabels[i].text = starStr + timeStr;
                    }
                    if (levelCardBgs != null && i < levelCardBgs.Length && levelCardBgs[i] != null)
                    {
                        if (lvl == curLvl)
                            levelCardBgs[i].color = new Color(0.18f, 0.68f, 0.96f, 0.95f);
                        else if (stars > 0)
                            levelCardBgs[i].color = new Color(0.16f, 0.56f, 0.34f, 0.92f);
                        else
                            levelCardBgs[i].color = new Color(0.12f, 0.20f, 0.32f, 0.92f);
                    }
                }
            }
        }

        public void RefreshTireButtons()
        {
            TireType active = truck != null ? truck.CurrentTire : TireType.AllTerrain;
            if (tireButtonBgs == null) return;
            for (int i = 0; i < tireButtonBgs.Length; i++)
            {
                if (tireButtonBgs[i] == null) continue;
                tireButtonBgs[i].color = ((TireType)i == active)
                    ? new Color(0.16f, 0.68f, 0.42f, 0.96f)
                    : new Color(0.12f, 0.20f, 0.32f, 0.92f);
            }
        }

        public void ShowToast(string message, float duration = 1.8f)
        {
            if (toastText == null) return;
            toastText.text = message;
            _toastTimer = duration;
        }

        public void HideVictory()
        {
            if (victoryPanel != null) victoryPanel.SetActive(false);
        }

        public void ShowVictory(int level, float elapsedTime, int stars, int totalStars, int barrels, int medals)
        {
            CloseModals();
            if (victoryPanel != null) victoryPanel.SetActive(true);
            if (victoryTitleText != null) victoryTitleText.text = $"LEVEL {level} CLEAR!";
            if (victoryStatsText != null)
            {
                int totalSec = Mathf.FloorToInt(elapsedTime);
                int tenths = Mathf.FloorToInt((elapsedTime - totalSec) * 10f);
                var st = gameManager != null ? gameManager.stuntTracker : null;
                string scoreLine = st != null
                    ? $"\nSCORE  {st.SessionScore}   BEST {st.BestScore}\nTOP {Mathf.RoundToInt(st.TopSpeedKmh)} KM/H   AIR {st.MaxAirTime:F1}s"
                    : "";
                victoryStatsText.text =
                    $"TIME   {totalSec / 60:00}:{totalSec % 60:00}.{tenths}\n" +
                    $"STARS  {stars} / {totalStars}   MEDALS {medals}/3\n" +
                    $"BARRELS  {barrels}{scoreLine}";
            }
        }

        private void ApplyResponsiveLayout()
        {
            _lastW = Screen.width;
            _lastH = Screen.height;
            bool portrait = _lastH > _lastW;

            if (canvasScaler != null)
                canvasScaler.matchWidthOrHeight = portrait ? 0.12f : 0.72f;

            float ctrlScale = portrait ? 0.90f : 1.0f;
            if (leftControlsGroup != null)
            {
                leftControlsGroup.localScale = Vector3.one * ctrlScale;
                leftControlsGroup.anchoredPosition = portrait ? new Vector2(22f, 42f) : new Vector2(36f, 26f);
            }
            if (rightControlsGroup != null)
            {
                rightControlsGroup.localScale = Vector3.one * ctrlScale;
                rightControlsGroup.anchoredPosition = portrait ? new Vector2(-22f, 42f) : new Vector2(-36f, 26f);
            }
            if (topStatsGroup != null)
                topStatsGroup.localScale = Vector3.one * (portrait ? 0.78f : 1.0f);
        }
    }
}
