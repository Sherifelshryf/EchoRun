using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// The settings panel (sound and music sliders, vibration and glow switches), opened from the gear on the
    /// main menu or SETTINGS in the pause menu. Writes to SettingsStore, which AudioManager and Haptics read;
    /// applies Glow itself by switching the camera's post-processing. Any run state change closes the panel.
    /// </summary>
    public class SettingsController : MonoBehaviour
    {
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private NeonToggle vibrationToggle;
        [SerializeField] private NeonToggle glowToggle;
        [SerializeField] private NeonToggle joystickToggle;
        [Tooltip("STICK SIZE (0.5–2) and its percentage readout.")]
        [SerializeField] private Slider joystickSizeSlider;
        [SerializeField] private Text joystickSizeText;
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
            joystickToggle.SetWithoutNotify(SettingsStore.Joystick);
            joystickSizeSlider.SetValueWithoutNotify(SettingsStore.JoystickSize);
            ShowJoystickSize();
            ApplyGlow();

            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            musicSlider.onValueChanged.AddListener(OnMusicChanged);
            vibrationToggle.Changed += OnVibrationChanged;
            glowToggle.Changed += OnGlowChanged;
            joystickToggle.Changed += OnJoystickChanged;
            joystickSizeSlider.onValueChanged.AddListener(OnJoystickSizeChanged);
            doneButton.onClick.AddListener(Close);
            menuGearButton.onClick.AddListener(Open);
            pauseSettingsButton.onClick.AddListener(Open);
            game.StateChanged += OnStateChanged;
            settingsPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (game == null)
            {
                return;
            }

            game.StateChanged -= OnStateChanged;
            sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
            musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            vibrationToggle.Changed -= OnVibrationChanged;
            glowToggle.Changed -= OnGlowChanged;
            joystickToggle.Changed -= OnJoystickChanged;
            joystickSizeSlider.onValueChanged.RemoveListener(OnJoystickSizeChanged);
            doneButton.onClick.RemoveListener(Close);
            menuGearButton.onClick.RemoveListener(Open);
            pauseSettingsButton.onClick.RemoveListener(Open);
        }

        /// <summary>Opens over whichever panel (menu or pause) is showing, hiding it until Close.</summary>
        public void Open()
        {
            hiddenPanel = menuPanel.activeSelf ? menuPanel : pausePanel.activeSelf ? pausePanel : null;
            if (hiddenPanel != null)
            {
                hiddenPanel.SetActive(false);
            }

            settingsPanel.SetActive(true);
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

        private void OnStateChanged(RunState state)
        {
            // HUDController shows the right panel for the new state; just get out of the way.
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

        private void OnJoystickChanged(bool on)
        {
            SettingsStore.Joystick = on;
            // Takes effect at once in a paused Classic run (Swarm always uses the joystick).
            if (game.Mode == GameMode.Classic)
            {
                game.Player.UseJoystick = on;
            }
        }

        // Applies at once (the stick reads the setting every frame), also in a paused run.
        private void OnJoystickSizeChanged(float value)
        {
            SettingsStore.JoystickSize = value;
            ShowJoystickSize();
        }

        private void ShowJoystickSize()
        {
            joystickSizeText.text = TextCache.Number(Mathf.RoundToInt(SettingsStore.JoystickSize * 100f)) + "%";
        }

        private void ApplyGlow()
        {
            gameCamera.GetUniversalAdditionalCameraData().renderPostProcessing = SettingsStore.Glow;
        }
    }
}
