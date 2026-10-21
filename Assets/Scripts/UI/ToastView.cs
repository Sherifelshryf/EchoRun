using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// "ACHIEVEMENT UNLOCKED" banner that slides in under the HUD for a couple of seconds, one at a time from a queue.
    /// Never blocks touches. Unscaled time.
    /// </summary>
    public class ToastView : MonoBehaviour
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Text nameText;
        [SerializeField] private Text rewardText;
        [SerializeField] private float showSeconds = 2.6f;

        private readonly Queue<Achievement> queue = new Queue<Achievement>();
        private float age = float.MaxValue;
        private Vector2 restPosition;

        public bool IsShowing => root.gameObject.activeSelf;
        public string ShownName => nameText.text;

        public void Initialize(GameManager game)
        {
            restPosition = root.anchoredPosition;
            game.Progression.AchievementUnlocked += Enqueue;
            root.gameObject.SetActive(false);
        }

        public void Enqueue(Achievement achievement)
        {
            queue.Enqueue(achievement);
            if (!root.gameObject.activeSelf)
            {
                ShowNext();
            }
        }

        private void ShowNext()
        {
            if (queue.Count == 0)
            {
                root.gameObject.SetActive(false);
                return;
            }

            Achievement a = queue.Dequeue();
            nameText.text = a.Name;
            CosmeticItem exclusive = a.Exclusive;
            rewardText.text = "+" + a.Coins + " COINS" + (exclusive != null ? "  +  " + exclusive.Name + " " + CategoryName(exclusive.Category) : "");
            age = 0f;
            root.gameObject.SetActive(true);
        }

        private static string CategoryName(CosmeticCategory category)
        {
            switch (category)
            {
                case CosmeticCategory.OrbColor:
                    return "COLOUR";
                case CosmeticCategory.Trail:
                    return "TRAIL";
                case CosmeticCategory.Shape:
                    return "SHAPE";
                default:
                    return "THEME";
            }
        }

        private void Update()
        {
            if (!root.gameObject.activeSelf)
            {
                return;
            }

            age += Time.unscaledDeltaTime;
            float t = age / showSeconds;
            float slide = t < 0.12f ? 1f - t / 0.12f : t > 0.88f ? (t - 0.88f) / 0.12f : 0f;
            group.alpha = 1f - slide;
            root.anchoredPosition = restPosition + new Vector2(0f, 120f * slide * slide);
            if (age >= showSeconds)
            {
                ShowNext();
            }
        }
    }
}
