using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>The ACHIEVEMENTS screen (menu): a scrolling list with progress bars and rewards.</summary>
    public class AchievementsController : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private AchievementRow[] rows;
        [SerializeField] private Text summaryText;
        [SerializeField] private GameObject menuPanel;

        public bool IsOpen => panel.activeSelf;

        public void Initialize(GameManager game)
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            game.StateChanged += state =>
            {
                if (state != RunState.Menu && panel.activeSelf)
                {
                    panel.SetActive(false);
                }
            };
            panel.SetActive(false);
        }

        public void Open()
        {
            menuPanel.SetActive(false);
            panel.SetActive(true);
            foreach (AchievementRow row in rows)
            {
                row.Refresh();
            }

            summaryText.text = TextCache.Number(ProfileStore.AchievementCount) + " / " + TextCache.Number(AchievementCatalog.All.Count);
        }

        public void Close()
        {
            panel.SetActive(false);
            menuPanel.SetActive(true);
        }
    }
}
