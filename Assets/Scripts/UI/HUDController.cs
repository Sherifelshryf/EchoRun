using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>Shows run state on screen and forwards UI button presses to the GameManager.</summary>
    public class HUDController : MonoBehaviour
    {
        [Header("In-run HUD")]
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text timeText;

        [Header("Echo cues")]
        [Tooltip("Banner under the HUD: countdown before the echo appears, then a short warning.")]
        [SerializeField] private Text echoBanner;
        [Tooltip("Label that follows the echo for a few seconds after it appears.")]
        [SerializeField] private Text echoLabel;
        [SerializeField] private float countdownSeconds = 3f;
        [SerializeField] private float warningSeconds = 1.5f;
        [SerializeField] private float labelSeconds = 3.5f;

        [Header("Power-ups")]
        [Tooltip("Shield charge meter (hidden until the Shield is unlocked).")]
        [SerializeField] private GameObject meterRoot;
        [SerializeField] private Image meterFill;
        [SerializeField] private Text meterLabel;
        [Tooltip("Name and remaining time of the active timed power-up.")]
        [SerializeField] private GameObject activeRoot;
        [SerializeField] private Text activeName;
        [SerializeField] private Image activeFill;

        [Header("Main menu")]
        [SerializeField] private GameObject menuPanel;
        [SerializeField] private Button playButton;
        [SerializeField] private Button[] difficultyButtons;
        [SerializeField] private Text difficultyHint;
        [Tooltip("CLASSIC and SWARM, in GameMode order.")]
        [SerializeField] private Button[] modeButtons;
        [Tooltip("Holds the difficulty buttons; hidden for Swarm (it has no difficulty levels).")]
        [SerializeField] private GameObject difficultyRow;
        [SerializeField] [TextArea] private string swarmDescription = "Every orb adds an echo of you. Don't get caught.";

        [Header("Swarm")]
        [Tooltip("Echo count in the HUD bar during Swarm runs.")]
        [SerializeField] private Text echoCountText;

        [Header("Joystick")]
        [SerializeField] private RectTransform joystickRoot;
        [SerializeField] private RectTransform joystickKnob;
        [Tooltip("Ring of the stick; brightens and turns cyan at full speed (edge cue).")]
        [SerializeField] private Image joystickRing;
        [Tooltip("Fades the stick to a faint resting state between touches.")]
        [SerializeField] private CanvasGroup joystickGroup;
        [SerializeField] private Button howToPlayButton;
        [SerializeField] private GameObject howToPlayPanel;
        [SerializeField] private Button howToPlayCloseButton;
        [Tooltip("How to Play has a page per mode; the selected mode's page is shown.")]
        [SerializeField] private Text howToPlayTitle;
        [SerializeField] private GameObject howToClassic;
        [SerializeField] private GameObject howToSwarm;
        [Tooltip("Line under the menu demo; describes the selected mode.")]
        [SerializeField] private Text demoHint;
        [SerializeField] [TextArea] private string swarmDemoHint = "Each echo replays your whole run from the start.";

        [Header("Pause")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseMenuButton;
        [Tooltip("Big 3-2-1 shown over the arena after Resume.")]
        [SerializeField] private Text resumeCountdownText;

        [Header("Settings")]
        [SerializeField] private SettingsController settings;

        [Header("Progression")]
        [SerializeField] private ShopController shop;
        [SerializeField] private AchievementsController achievements;
        [SerializeField] private ToastView toast;
        [Tooltip("Coin total on the main menu.")]
        [SerializeField] private Text coinText;
        [Tooltip("Coins the run just earned, on the game over screen.")]
        [SerializeField] private Text coinsEarnedText;
        [Tooltip("Swarm combo readout in the HUD bar.")]
        [SerializeField] private GameObject comboRoot;
        [SerializeField] private Text comboText;
        [SerializeField] private Image comboFill;
        [Tooltip("Frames-per-second readout, shown when Settings ▸ SHOW FPS is on.")]
        [SerializeField] private Text fpsText;

        [Header("Game over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text finalScoreText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;
        [Tooltip("Announces a power-up unlocked by the run that just ended.")]
        [SerializeField] private Text unlockText;
        [SerializeField] private Text gameOverTitle;
        [SerializeField] private Text gameOverCause;
        [SerializeField] private Text bestText;
        [Tooltip("Shown, pulsing, when the run set a new best score.")]
        [SerializeField] private GameObject newBestBadge;
        [SerializeField] private float finalScoreCountSeconds = 0.7f;
        [Tooltip("Pause before the game over panel appears, so the impact is visible and a lifted finger can't hit Restart.")]
        [SerializeField] private float gameOverPanelDelay = 0.8f;

        private GameManager game;
        private Camera gameCamera;
        private Canvas canvas;
        private RectTransform labelParent;
        private int shownScore = -1;
        private int shownSeconds = -1;
        private int shownBanner = -1;
        private string[] countdownTexts;
        private string warningText;
        private string introLabelText;
        private int shownLabel = -1;
        private float gameOverAt;
        private int shownMeterState = -1;
        private bool shownActive;
        private PowerUpType shownActiveType;
        private string meterText;
        private string meterReadyText;
        private float displayedScore;
        private float scoreBump;
        private float finalCountAge = float.MaxValue;
        private int finalShown = -1;
        private int shownEchoCount = -1;
        private int shownCombo = -1;
        private string[] comboTexts;
        private float fpsTime;
        private int fpsFrames;
        private string classicCause;
        private RectTransform joystickParent;
        private int shownResumeCount = -1;
        private string[] resumeCountTexts;
        private LandscapeScale resumeCountScale;
        private string classicDemoHint;
        private string classicHowToTitle;

        public void Initialize(GameManager gameManager, Camera cam)
        {
            game = gameManager;
            gameCamera = cam;
            canvas = GetComponent<Canvas>();
            labelParent = (RectTransform)echoLabel.transform.parent;
            resumeCountScale = resumeCountdownText.GetComponent<LandscapeScale>();

            int maxCount = Mathf.CeilToInt(countdownSeconds);
            countdownTexts = new string[maxCount + 1];
            for (int i = 1; i <= maxCount; i++)
            {
                countdownTexts[i] = "YOUR ECHO ARRIVES IN " + i;
            }

            int maxResume = Mathf.Max(1, Mathf.CeilToInt(game.Config.resumeCountdownSeconds));
            resumeCountTexts = new string[maxResume + 1];
            for (int i = 1; i <= maxResume; i++)
            {
                resumeCountTexts[i] = i.ToString();
            }

            warningText = "AVOID YOUR ECHO";
            string shieldName = game.Config.GetPowerUp(PowerUpType.Shield).displayName;
            meterText = shieldName;
            meterReadyText = shieldName + " READY";
            introLabelText = "ECHO = YOU, " + game.Config.echoDelay.ToString("0.#") + " s AGO";

            game.StateChanged += OnStateChanged;
            game.DifficultyChanged += OnDifficultyChanged;
            playButton.onClick.AddListener(game.StartRun);
            restartButton.onClick.AddListener(game.StartRun);
            menuButton.onClick.AddListener(game.ReturnToMenu);
            howToPlayButton.onClick.AddListener(OpenHowToPlay);
            howToPlayCloseButton.onClick.AddListener(CloseHowToPlay);
            pauseButton.onClick.AddListener(game.Pause);
            resumeButton.onClick.AddListener(game.Resume);
            pauseRestartButton.onClick.AddListener(game.StartRun);
            pauseMenuButton.onClick.AddListener(game.ReturnToMenu);
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                int index = i;
                difficultyButtons[i].onClick.AddListener(() => game.SetDifficulty(index));
            }

            settings.Initialize(game, cam);
            shop.Initialize(game);
            achievements.Initialize(game);
            toast.Initialize(game);
            comboTexts = new string[game.Config.swarmMaxCombo + 1];
            for (int i = 2; i < comboTexts.Length; i++)
            {
                comboTexts[i] = "COMBO x" + i;
            }

            ProfileStore.Changed += ShowCoins;
            ShowCoins();
            classicCause = gameOverCause.text;
            classicDemoHint = demoHint.text;
            classicHowToTitle = howToPlayTitle.text;
            joystickParent = (RectTransform)joystickRoot.parent;
            for (int i = 0; i < modeButtons.Length; i++)
            {
                var mode = (GameMode)i;
                modeButtons[i].onClick.AddListener(() => game.SetGameMode(mode));
            }

            game.ModeChanged += OnModeChanged;
            OnModeChanged(game.Mode);
            OnDifficultyChanged(game.DifficultyIndex);
            OnStateChanged(game.State);
        }

        private void OnDestroy()
        {
            // Static event: always unsubscribe (the GameManager may already be destroyed during scene unload).
            ProfileStore.Changed -= ShowCoins;
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
                game.DifficultyChanged -= OnDifficultyChanged;
                game.ModeChanged -= OnModeChanged;
            }

            foreach (Button button in new[] { playButton, restartButton, menuButton, pauseButton, resumeButton, pauseRestartButton, pauseMenuButton,
                         howToPlayButton, howToPlayCloseButton })
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                }
            }

            if (modeButtons != null)
            {
                foreach (Button button in modeButtons)
                {
                    if (button != null)
                    {
                        button.onClick.RemoveAllListeners();
                    }
                }
            }

            if (difficultyButtons != null)
            {
                foreach (Button button in difficultyButtons)
                {
                    if (button != null)
                    {
                        button.onClick.RemoveAllListeners();
                    }
                }
            }
        }

        private void Update()
        {
            if (game == null)
            {
                return;
            }

            // Escape on a keyboard; the Android back button arrives as Escape too.
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                HandleBack();
            }

            UpdateScore(Time.unscaledDeltaTime);

            int seconds = Mathf.FloorToInt(game.ElapsedTime);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                timeText.text = TextCache.Clock(seconds);
            }

            UpdateEchoCues();
            UpdateSwarm();
            UpdateCombo();
            UpdateJoystick();
            UpdateFps();
            UpdatePowerUps();
            UpdateResumeCountdown();

            if (game.State == RunState.GameOver && !gameOverPanel.activeSelf
                && Time.unscaledTime - gameOverAt >= gameOverPanelDelay)
            {
                finalCountAge = 0f;
                bool swarm = game.Mode == GameMode.Swarm;
                gameOverTitle.text = swarm ? "CAUGHT" : "RUN OVER";
                gameOverCause.text = swarm
                    ? "One of your " + game.Swarm.ActiveCount + (game.Swarm.ActiveCount == 1 ? " echo" : " echoes") + " caught you."
                    : classicCause;
                finalShown = -1;
                bestText.text = "BEST  " + game.BestScore;
                coinsEarnedText.text = "+" + game.Progression.CoinsThisRun + " COINS";
                newBestBadge.SetActive(game.IsNewBest);
                bool unlocked = game.NewlyUnlocked.HasValue;
                unlockText.gameObject.SetActive(unlocked);
                if (unlocked)
                {
                    PowerUpDefinition definition = game.Config.GetPowerUp(game.NewlyUnlocked.Value);
                    unlockText.text = "NEW POWER-UP: " + definition.displayName + "\n" + definition.description;
                    unlockText.color = definition.color;
                }

                gameOverPanel.SetActive(true);
            }

            UpdateGameOverPanel(Time.unscaledDeltaTime);
        }

        // The HUD score ticks up to the real score and bumps when it grows. Strings are only rebuilt when
        // the shown number changes.
        private void UpdateScore(float dt)
        {
            int target = game.Score;
            if (target < displayedScore || shownScore < 0)
            {
                displayedScore = target;
            }
            else
            {
                displayedScore = Mathf.MoveTowards(displayedScore, target, Mathf.Max(80f, (target - displayedScore) * 12f) * dt);
            }

            int shown = Mathf.RoundToInt(displayedScore);
            if (shown != shownScore)
            {
                if (shown > shownScore && shownScore >= 0)
                {
                    scoreBump = 1f;
                }

                shownScore = shown;
                scoreText.text = TextCache.Number(shown);
            }

            scoreBump = Mathf.MoveTowards(scoreBump, 0f, dt * 5f);
            float s = 1f + 0.22f * scoreBump * scoreBump;
            scoreText.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        // Final score counts up when the panel appears; a new best pulses.
        private void UpdateGameOverPanel(float dt)
        {
            if (!gameOverPanel.activeSelf)
            {
                return;
            }

            if (finalCountAge < finalScoreCountSeconds)
            {
                finalCountAge += dt;
                float t = Mathf.Clamp01(finalCountAge / finalScoreCountSeconds);
                int value = Mathf.RoundToInt(game.Score * (1f - (1f - t) * (1f - t)));
                if (value != finalShown)
                {
                    finalShown = value;
                    finalScoreText.text = TextCache.Number(value);
                }
            }

            if (newBestBadge.activeSelf)
            {
                float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);
                newBestBadge.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        /// <summary>
        /// Android back: closes the panel on top first (stick editor, Settings, Shop, Achievements, How to Play), then
        /// pauses or resumes a run, leaves the game over screen for the menu, and on the main menu sends the app to
        /// the background like any Android app.
        /// </summary>
        public void HandleBack()
        {
            if (settings.Back())
            {
                return;
            }

            if (shop.IsOpen)
            {
                shop.Close();
                return;
            }

            if (achievements.IsOpen)
            {
                achievements.Close();
                return;
            }

            if (howToPlayPanel.activeSelf)
            {
                CloseHowToPlay();
                return;
            }

            switch (game.State)
            {
                case RunState.Playing:
                case RunState.Resuming:
                    game.Pause();
                    break;
                case RunState.Paused:
                    game.Resume();
                    break;
                case RunState.GameOver:
                    // Only once the panel is up, so a back press during the impact can't skip the result.
                    if (gameOverPanel.activeSelf)
                    {
                        game.ReturnToMenu();
                    }

                    break;
                default:
                    MoveAppToBack();
                    break;
            }
        }

        private static void MoveAppToBack()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                activity.Call<bool>("moveTaskToBack", true);
            }
#endif
        }

        // The menu is hidden while How to Play is open, so its bright title and buttons don't show through.
        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private void OpenHowToPlay()
        {
            bool swarm = game.Mode == GameMode.Swarm;
            howToClassic.SetActive(!swarm);
            howToSwarm.SetActive(swarm);
            howToPlayTitle.text = swarm ? "SWARM MODE" : classicHowToTitle;
            menuPanel.SetActive(false);
            howToPlayPanel.SetActive(true);
        }

        private void CloseHowToPlay()
        {
            howToPlayPanel.SetActive(false);
            menuPanel.SetActive(game.State == RunState.Menu);
        }

        /// <summary>Bars are rounded sliced images, so they grow by width instead of using Image fill.</summary>
        private static void SetBar(Image bar, float amount)
        {
            amount = Mathf.Clamp01(amount);
            bar.rectTransform.anchorMax = new Vector2(amount, 1f);
            bool visible = amount > 0.02f;
            if (bar.enabled != visible)
            {
                bar.enabled = visible;
            }
        }

        private void UpdateEchoCues()
        {
            float t = game.ElapsedTime;
            float delay = game.Config.echoDelay;
            // Classic only: Swarm echoes have their own cues (see FeedbackController and AudioManager).
            bool playing = game.IsRunActive && game.Mode == GameMode.Classic;

            // Banner: 0 = hidden, 1..n = countdown, -2 = warning.
            int banner = 0;
            if (playing && t < delay && t >= delay - countdownSeconds)
            {
                banner = Mathf.Clamp(Mathf.CeilToInt(delay - t), 1, countdownTexts.Length - 1);
            }
            else if (playing && t >= delay && t < delay + warningSeconds)
            {
                banner = -2;
            }

            if (banner != shownBanner)
            {
                shownBanner = banner;
                echoBanner.gameObject.SetActive(banner != 0);
                if (banner > 0)
                {
                    echoBanner.text = countdownTexts[banner];
                }
                else if (banner == -2)
                {
                    echoBanner.text = warningText;
                }
            }

            // Label under the echo: what a power-up did to it while that lasts, otherwise a short intro when it appears.
            EchoPlayback echo = game.Echo;
            int label = -1;
            if (playing && echo.Phase == EchoPhase.Active)
            {
                label = echo.VisualMode != EchoVisualMode.Normal ? (int)echo.VisualMode
                    : t < delay + labelSeconds ? (int)EchoVisualMode.Normal
                    : -1;
            }

            bool showLabel = label >= 0;
            if (echoLabel.gameObject.activeSelf != showLabel)
            {
                echoLabel.gameObject.SetActive(showLabel);
            }

            if (showLabel && label != shownLabel)
            {
                echoLabel.text = LabelText((EchoVisualMode)label);
                echoLabel.color = echo.AccentColor;
            }

            shownLabel = label;

            if (showLabel)
            {
                Vector2 above = game.Echo.Position + Vector2.up * 0.75f;
                Vector3 screen = gameCamera.WorldToScreenPoint(new Vector3(above.x, above.y, 0f));
                Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(labelParent, screen, uiCamera, out Vector2 local);
                echoLabel.rectTransform.anchoredPosition = local;
            }
        }

        private void UpdatePowerUps()
        {
            PowerUpState p = game.PowerUps;
            bool showMeter = game.State != RunState.Menu && p.IsUnlocked(PowerUpType.Shield);
            if (meterRoot.activeSelf != showMeter)
            {
                meterRoot.SetActive(showMeter);
            }

            if (showMeter)
            {
                SetBar(meterFill, p.HasShield ? 1f : (float)p.MeterCells / p.MeterTarget);
                int state = p.HasShield ? 1 : 0;
                if (state != shownMeterState)
                {
                    shownMeterState = state;
                    meterLabel.text = p.HasShield ? meterReadyText : meterText;
                }
            }

            bool showActive = game.IsRunActive && p.HasActive;
            if (activeRoot.activeSelf != showActive)
            {
                activeRoot.SetActive(showActive);
            }

            if (showActive)
            {
                if (!shownActive || shownActiveType != p.Active)
                {
                    PowerUpDefinition definition = game.Config.GetPowerUp(p.Active);
                    activeName.text = definition.displayName;
                    activeName.color = definition.color;
                    activeFill.color = definition.color;
                    shownActiveType = p.Active;
                }

                SetBar(activeFill, p.Duration > 0f ? p.Remaining / p.Duration : 0f);
            }

            shownActive = showActive;
        }

        // 3-2-1 after Resume; each number pops in large and settles, so the count is readable at a glance.
        private void UpdateResumeCountdown()
        {
            bool resuming = game.State == RunState.Resuming;
            if (resumeCountdownText.gameObject.activeSelf != resuming)
            {
                resumeCountdownText.gameObject.SetActive(resuming);
            }

            if (!resuming)
            {
                shownResumeCount = -1;
                return;
            }

            float remaining = game.ResumeCountdownRemaining;
            int count = Mathf.Clamp(Mathf.CeilToInt(remaining), 1, resumeCountTexts.Length - 1);
            if (count != shownResumeCount)
            {
                shownResumeCount = count;
                resumeCountdownText.text = resumeCountTexts[count];
            }

            float intoSecond = 1f - (remaining - Mathf.Floor(remaining));
            if (remaining == Mathf.Floor(remaining))
            {
                intoSecond = 0f;
            }

            float scale = Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(intoSecond * 4f)) * (resumeCountScale != null ? resumeCountScale.CurrentScale : 1f);
            resumeCountdownText.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        private string LabelText(EchoVisualMode mode)
        {
            switch (mode)
            {
                case EchoVisualMode.Ghost:
                    return "HARMLESS";
                case EchoVisualMode.Frozen:
                    return "FROZEN";
                case EchoVisualMode.Ally:
                    return "COLLECTING ENERGY";
                default:
                    return introLabelText;
            }
        }

        private void OnStateChanged(RunState state)
        {
            menuPanel.SetActive(state == RunState.Menu);
            hudRoot.SetActive(state != RunState.Menu);
            gameOverPanel.SetActive(false);
            howToPlayPanel.SetActive(false);
            pausePanel.SetActive(state == RunState.Paused);
            pauseButton.gameObject.SetActive(state == RunState.Playing || state == RunState.Resuming);
            gameOverAt = Time.unscaledTime;
            shownBanner = -1;
            shownMeterState = -1;
            shownLabel = -1;

            // Show or hide the 3-2-1 in the same frame as the state change, whatever the script update order.
            UpdateResumeCountdown();
        }

        private void OnDifficultyChanged(int index)
        {
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                difficultyButtons[i].GetComponent<NeonButtonFx>().SetSelected(i == index);
            }

            if (game.Mode == GameMode.Classic)
            {
                difficultyHint.text = game.Config.GetDifficulty(index).description;
            }
        }

        private void OnModeChanged(GameMode mode)
        {
            for (int i = 0; i < modeButtons.Length; i++)
            {
                modeButtons[i].GetComponent<NeonButtonFx>().SetSelected(i == (int)mode);
            }

            difficultyRow.SetActive(mode == GameMode.Classic);
            difficultyHint.text = mode == GameMode.Swarm ? swarmDescription : game.Config.GetDifficulty(game.DifficultyIndex).description;
            demoHint.text = mode == GameMode.Swarm ? swarmDemoHint : classicDemoHint;
        }

        private void ShowCoins()
        {
            coinText.text = TextCache.Number(ProfileStore.Coins);
        }

        // Swarm: "COMBO x3" with a bar draining until the combo resets.
        private void UpdateCombo()
        {
            SwarmMode swarm = game.Swarm;
            int combo = game.Mode == GameMode.Swarm && game.IsRunActive ? swarm.Combo : 1;
            bool show = combo > 1;
            if (comboRoot.activeSelf != show)
            {
                comboRoot.SetActive(show);
            }

            if (!show)
            {
                shownCombo = -1;
                return;
            }

            if (combo != shownCombo)
            {
                shownCombo = combo;
                comboText.text = comboTexts[Mathf.Clamp(combo, 2, comboTexts.Length - 1)];
            }

            comboFill.rectTransform.anchorMax = new Vector2(swarm.ComboTimeLeft(game.ElapsedTime), 1f);
        }

        // Average frame rate over half a second (real time, so it also reads right while paused).
        private void UpdateFps()
        {
            bool show = SettingsStore.ShowFps;
            if (fpsText.gameObject.activeSelf != show)
            {
                fpsText.gameObject.SetActive(show);
                fpsTime = 0f;
                fpsFrames = 0;
            }

            if (!show)
            {
                return;
            }

            fpsTime += Time.unscaledDeltaTime;
            fpsFrames++;
            if (fpsTime >= 0.5f)
            {
                fpsText.text = TextCache.Number(Mathf.RoundToInt(fpsFrames / fpsTime));
                fpsTime = 0f;
                fpsFrames = 0;
            }
        }

        private void UpdateSwarm()
        {
            bool show = game.Mode == GameMode.Swarm && game.State != RunState.Menu;
            if (echoCountText.gameObject.activeSelf != show)
            {
                echoCountText.gameObject.SetActive(show);
            }

            int count = show ? game.Swarm.ActiveCount : -1;
            if (show && count != shownEchoCount)
            {
                echoCountText.text = "ECHOES  " + count;
            }

            shownEchoCount = count;
        }

        // The floating stick: shown where the thumb went down, knob following the tilt.
        private void UpdateJoystick()
        {
            PlayerController player = game.Player;
            bool playing = game.State == RunState.Playing;
            bool active = player.JoystickActive && playing;
            bool resting = !active && playing && player.UseJoystick && player.JoystickHasRest;
            bool show = active || resting;
            if (joystickRoot.gameObject.activeSelf != show)
            {
                joystickRoot.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            float radius = player.JoystickRadiusPixels / scale;
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 centre = active ? player.JoystickOrigin : player.JoystickRestOrigin;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(joystickParent, centre, uiCamera, out Vector2 local);
            joystickRoot.anchoredPosition = local;
            joystickRoot.sizeDelta = new Vector2(radius * 2f, radius * 2f);
            joystickKnob.anchoredPosition = active ? player.JoystickTilt * radius : Vector2.zero;
            joystickGroup.alpha = active ? 1f : 0.3f;
            float full = Mathf.InverseLerp(0.9f, 1f, player.JoystickOutput);
            joystickRing.color = Color.Lerp(new Color(1f, 1f, 1f, 0.3f + 0.25f * player.JoystickOutput), WithAlpha(game.Config.playerColor, 0.9f), full);
        }
    }
}
