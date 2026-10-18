using UnityEngine;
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

        [Header("Main menu")]
        [SerializeField] private GameObject menuPanel;
        [SerializeField] private Button playButton;
        [SerializeField] private Button[] difficultyButtons;
        [SerializeField] private Text difficultyHint;

        [Header("Game over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text finalScoreText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;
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
        private float gameOverAt;

        public void Initialize(GameManager gameManager, Camera cam)
        {
            game = gameManager;
            gameCamera = cam;
            canvas = GetComponent<Canvas>();
            labelParent = (RectTransform)echoLabel.transform.parent;

            int maxCount = Mathf.CeilToInt(countdownSeconds);
            countdownTexts = new string[maxCount + 1];
            for (int i = 1; i <= maxCount; i++)
            {
                countdownTexts[i] = "YOUR ECHO ARRIVES IN " + i;
            }

            warningText = "AVOID YOUR ECHO";
            echoLabel.text = "ECHO = YOU, " + game.Config.echoDelay.ToString("0.#") + " s AGO";

            game.StateChanged += OnStateChanged;
            game.DifficultyChanged += OnDifficultyChanged;
            playButton.onClick.AddListener(game.StartRun);
            restartButton.onClick.AddListener(game.StartRun);
            menuButton.onClick.AddListener(game.ReturnToMenu);
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                int index = i;
                difficultyButtons[i].onClick.AddListener(() => game.SetDifficulty(index));
            }

            OnDifficultyChanged(game.DifficultyIndex);
            OnStateChanged(game.State);
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
                game.DifficultyChanged -= OnDifficultyChanged;
            }

            foreach (Button button in new[] { playButton, restartButton, menuButton })
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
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

            // Only rebuild strings when the displayed value changes, to avoid per-frame allocations.
            if (game.Score != shownScore)
            {
                shownScore = game.Score;
                scoreText.text = shownScore.ToString();
            }

            int seconds = Mathf.FloorToInt(game.ElapsedTime);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                timeText.text = string.Format("{0}:{1:00}", seconds / 60, seconds % 60);
            }

            UpdateEchoCues();

            if (game.State == RunState.GameOver && !gameOverPanel.activeSelf
                && Time.unscaledTime - gameOverAt >= gameOverPanelDelay)
            {
                finalScoreText.text = "Score " + game.Score;
                gameOverPanel.SetActive(true);
            }
        }

        private void UpdateEchoCues()
        {
            float t = game.ElapsedTime;
            float delay = game.Config.echoDelay;
            bool playing = game.State == RunState.Playing;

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

            bool showLabel = playing && game.Echo.Phase == EchoPhase.Active && t < delay + labelSeconds;
            if (echoLabel.gameObject.activeSelf != showLabel)
            {
                echoLabel.gameObject.SetActive(showLabel);
            }

            if (showLabel)
            {
                Vector2 above = game.Echo.Position + Vector2.up * 0.75f;
                Vector3 screen = gameCamera.WorldToScreenPoint(new Vector3(above.x, above.y, 0f));
                Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(labelParent, screen, uiCamera, out Vector2 local);
                echoLabel.rectTransform.anchoredPosition = local;
            }
        }

        private void OnStateChanged(RunState state)
        {
            menuPanel.SetActive(state == RunState.Menu);
            hudRoot.SetActive(state != RunState.Menu);
            gameOverPanel.SetActive(false);
            gameOverAt = Time.unscaledTime;
            shownBanner = -1;
        }

        private void OnDifficultyChanged(int index)
        {
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                bool selected = i == index;
                var image = (Image)difficultyButtons[i].targetGraphic;
                Color c = image.color;
                c.a = selected ? 1f : 0.18f;
                image.color = c;
                Text label = difficultyButtons[i].GetComponentInChildren<Text>();
                label.color = selected ? game.Config.backgroundColor : Color.white;
            }

            difficultyHint.text = game.Config.GetDifficulty(index).description;
        }
    }
}
