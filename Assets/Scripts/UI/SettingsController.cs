using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// The settings panel, opened from the gear on the main menu or SETTINGS in the pause menu, with two tabs:
    /// GENERAL (sound, music, vibration, glow, FPS readout) and CONTROLS (joystick in Classic, fixed stick + MOVE,
    /// stick size, speed, response). Writes to SettingsStore, which the player, AudioManager and Haptics read;
    /// applies Glow itself by switching the camera's post-processing. Any run state change closes the panel.
    /// </summary>
    public class SettingsController : MonoBehaviour
    {
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button generalTabButton;
        [SerializeField] private Button controlsTabButton;
        [SerializeField] private GameObject generalTab;
        [SerializeField] private GameObject controlsTab;

        [Header("General")]
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private NeonToggle vibrationToggle;
        [SerializeField] private NeonToggle glowToggle;
        [SerializeField] private NeonToggle fpsToggle;

        [Header("Controls")]
        [SerializeField] private NeonToggle joystickToggle;
        [SerializeField] private NeonToggle fixedStickToggle;
        [SerializeField] private Button moveStickButton;
        [SerializeField] private StickEditor stickEditor;
        [Tooltip("STICK SIZE (0.5–2) and its percentage readout.")]
        [SerializeField] private Slider joystickSizeSlider;
        [SerializeField] private Text joystickSizeText;
        [SerializeField] private Slider joystickSpeedSlider;
        [SerializeField] private Text joystickSpeedText;
        [SerializeField] private Slider joystickResponseSlider;
        [SerializeField] private Text joystickResponseText;

        [SerializeField] private Button doneButton;
        [SerializeField] private Button menuGearButton;
        [SerializeField] private Button pauseSettingsButton;
        [SerializeField] private GameObject menuPanel;
        [SerializeField] private GameObject pausePanel;

        private GameManager game;
        private Camera gameCamera;
        private GameObject hiddenPanel;

        public bool IsOpen => settingsPanel.activeSelf;

        public void Initialize(GameManager gameManager, Camera cam)
        {
            game = gameManager;
            gameCamera = cam;
            sfxSlider.SetValueWithoutNotify(SettingsStore.SfxVolume);
            musicSlider.SetValueWithoutNotify(SettingsStore.MusicVolume);
            vibrationToggle.SetWithoutNotify(SettingsStore.Vibration);
            glowToggle.SetWithoutNotify(SettingsStore.Glow);
            fpsToggle.SetWithoutNotify(SettingsStore.ShowFps);
            joystickToggle.SetWithoutNotify(SettingsStore.Joystick);
            fixedStickToggle.SetWithoutNotify(SettingsStore.FixedStick);
            joystickSizeSlider.SetValueWithoutNotify(SettingsStore.JoystickSize);
            joystickSpeedSlider.SetValueWithoutNotify(SettingsStore.JoystickSpeed);
            joystickResponseSlider.SetValueWithoutNotify(SettingsStore.JoystickResponse);
            ShowControlValues();
            ApplyGlow();
            stickEditor.Initialize(game);

            generalTabButton.onClick.AddListener(ShowGeneral);
            controlsTabButton.onClick.AddListener(ShowControls);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            musicSlider.onValueChanged.AddListener(OnMusicChanged);
            vibrationToggle.Changed += OnVibrationChanged;
            glowToggle.Changed += OnGlowChanged;
            fpsToggle.Changed += OnFpsChanged;
            joystickToggle.Changed += OnJoystickChanged;
            fixedStickToggle.Changed += OnFixedStickChanged;
            moveStickButton.onClick.AddListener(OpenStickEditor);
            joystickSizeSlider.onValueChanged.AddListener(OnJoystickSizeChanged);
            joystickSpeedSlider.onValueChanged.AddListener(OnJoystickSpeedChanged);
            joystickResponseSlider.onValueChanged.AddListener(OnJoystickResponseChanged);
            doneButton.onClick.AddListener(Close);
            menuGearButton.onClick.AddListener(Open);
            pauseSettingsButton.onClick.AddListener(Open);
            game.StateChanged += OnStateChanged;
            ShowGeneral();
            settingsPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (game == null)
            {
                return;
            }

            game.StateChanged -= OnStateChanged;
            vibrationToggle.Changed -= OnVibrationChanged;
            glowToggle.Changed -= OnGlowChanged;
            fpsToggle.Changed -= OnFpsChanged;
            joystickToggle.Changed -= OnJoystickChanged;
            fixedStickToggle.Changed -= OnFixedStickChanged;
            foreach (Slider slider in new[] { sfxSlider, musicSlider, joystickSizeSlider, joystickSpeedSlider, joystickResponseSlider })
            {
                slider.onValueChanged.RemoveAllListeners();
            }

            foreach (Button button in new[] { generalTabButton, controlsTabButton, moveStickButton, doneButton, menuGearButton, pauseSettingsButton })
            {
                button.onClick.RemoveAllListeners();
            }
        }

        /// <summary>Opens over whichever panel (menu or pause) is showing, hiding it until Close.</summary>
        public void Open()
        {
            hiddenPanel = menuPanel.activeSelf ? menuPanel : pausePanel.activeSelf ? pausePanel : null;
            if (hiddenPanel != null)
            {
                hiddenPanel.SetActive(false);
            }

            // The JOYSTICK switch only applies to Classic; Swarm always steers with the stick.
            joystickToggle.transform.parent.gameObject.SetActive(game.Mode == GameMode.Classic);
            settingsPanel.SetActive(true);
        }

        /// <summary>Android back: closes the stick editor (back to Settings), else Settings. False if neither is open.</summary>
        public bool Back()
        {
            if (stickEditor.IsOpen)
            {
                stickEditor.Close();
                return true;
            }

            if (!IsOpen)
            {
                return false;
            }

            Close();
            return true;
        }

        public void Close()
        {
            settingsPanel.SetActive(false);
            if (hiddenPanel != null)
            {
                hiddenPanel.SetActive(true);
                hiddenPanel = null;
            }

            SettingsStore.Save();
        }

        public void ShowGeneral()
        {
            SelectTab(true);
        }

        public void ShowControls()
        {
            SelectTab(false);
        }

        private void SelectTab(bool general)
        {
            generalTab.SetActive(general);
            controlsTab.SetActive(!general);
            generalTabButton.GetComponent<NeonButtonFx>().SetSelected(general);
            controlsTabButton.GetComponent<NeonButtonFx>().SetSelected(!general);
        }

        private void OpenStickEditor()
        {
            settingsPanel.SetActive(false);
            stickEditor.Open(() => settingsPanel.SetActive(true));
        }

        private void OnStateChanged(RunState state)
        {
            // HUDController shows the right panel for the new state; just get out of the way.
            if (stickEditor.IsOpen)
            {
                stickEditor.Close();
            }

            if (settingsPanel.activeSelf)
            {
                settingsPanel.SetActive(false);
                hiddenPanel = null;
                SettingsStore.Save();
            }
        }

        private void OnSfxChanged(float value)
        {
            SettingsStore.SfxVolume = value;
        }

        private void OnMusicChanged(float value)
        {
            SettingsStore.MusicVolume = value;
        }

        private void OnVibrationChanged(bool on)
        {
            SettingsStore.Vibration = on;
            Haptics.Play(HapticKind.Medium);
        }

        private void OnGlowChanged(bool on)
        {
            SettingsStore.Glow = on;
            ApplyGlow();
        }

        private void OnFpsChanged(bool on)
        {
            SettingsStore.ShowFps = on;
        }

        private void OnJoystickChanged(bool on)
        {
            // Only shown in Classic; takes effect at once in a paused run.
            if (game.Mode != GameMode.Classic)
            {
                return;
            }

            SettingsStore.Joystick = on;
            game.Player.UseJoystick = on;
        }

        private void OnFixedStickChanged(bool on)
        {
            SettingsStore.FixedStick = on;
        }

        // Size, speed and response apply at once (the stick reads them every frame), also in a paused run.
        private void OnJoystickSizeChanged(float value)
        {
            SettingsStore.JoystickSize = value;
            ShowControlValues();
        }

        private void OnJoystickSpeedChanged(float value)
        {
            SettingsStore.JoystickSpeed = value;
            ShowControlValues();
        }

        private void OnJoystickResponseChanged(float value)
        {
            SettingsStore.JoystickResponse = value;
            ShowControlValues();
        }

        private void ShowControlValues()
        {
            joystickSizeText.text = TextCache.Number(Mathf.RoundToInt(SettingsStore.JoystickSize * 100f)) + "%";
            joystickSpeedText.text = TextCache.Number(Mathf.RoundToInt(SettingsStore.JoystickSpeed * 100f)) + "%";
            float response = SettingsStore.JoystickResponse;
            joystickResponseText.text = response < 0.35f ? "GENTLE" : response > 0.65f ? "SNAPPY" : "NORMAL";
        }

        private void ApplyGlow()
        {
            gameCamera.GetUniversalAdditionalCameraData().renderPostProcessing = SettingsStore.Glow;
        }
    }
}
