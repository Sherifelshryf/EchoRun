using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>One achievement in the list: trophy (gold when earned), progress bar and count.</summary>
    public class AchievementRow : MonoBehaviour
    {
        [SerializeField] private string achievementId;
        [SerializeField] private Image trophy;
        [SerializeField] private Image barFill;
        [SerializeField] private Text progressText;
        [SerializeField] private Text nameText;

        private static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);
        private static readonly Color Dim = new Color(0.45f, 0.5f, 0.62f, 1f);

        public string AchievementId => achievementId;

        public void Refresh()
        {
            Achievement a = AchievementCatalog.Get(achievementId);
            bool done = ProfileStore.HasAchievement(achievementId);
            int value = Mathf.Min(ProfileStore.Stat(a.Stat), a.Target);
            if (done)
            {
                value = a.Target;
            }

            trophy.color = done ? Gold : Dim;
            nameText.color = done ? Gold : Color.white;
            float fraction = a.Target > 0 ? (float)value / a.Target : 1f;
            barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
            barFill.enabled = fraction > 0.01f;
            progressText.text = done ? "DONE" : TextCache.Number(value) + " / " + TextCache.Number(a.Target);
        }
    }
}
