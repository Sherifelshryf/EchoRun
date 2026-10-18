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

        [Header("Main menu")]
        [SerializeField] private GameObject menuPanel;
        [SerializeField] private Button playButton;

        [Header("Game over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text finalScoreText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        private GameManager game;
        private int shownScore = -1;
        private int shownSeconds = -1;

        public void Initialize(GameManager gameManager)
        {
            game = gameManager;
            game.StateChanged += OnStateChanged;
            playButton.onClick.AddListener(game.StartRun);
            restartButton.onClick.AddListener(game.StartRun);
            menuButton.onClick.AddListener(game.ReturnToMenu);
            OnStateChanged(game.State);
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
            }

            foreach (Button button in new[] { playButton, restartButton, menuButton })
            {
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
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
        }

        private void OnStateChanged(RunState state)
        {
            menuPanel.SetActive(state == RunState.Menu);
            hudRoot.SetActive(state != RunState.Menu);
            gameOverPanel.SetActive(state == RunState.GameOver);
            if (state == RunState.GameOver)
            {
                finalScoreText.text = "Score " + game.Score;
            }
        }
    }
}
