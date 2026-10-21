using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Fades a full-screen panel in and settles it from a slight zoom whenever it is shown (unscaled time, so it
    /// also plays while paused). Hiding stays instant: panels are simply deactivated. The zoom is relative to the
    /// panel's LandscapeScale, if it has one.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class PanelIntro : MonoBehaviour
    {
        [SerializeField] private float duration = 0.25f;
        [SerializeField] private float startScale = 1.06f;

        private CanvasGroup group;
        private LandscapeScale landscape;
        private float age;

        private void OnEnable()
        {
            if (group == null)
            {
                group = GetComponent<CanvasGroup>();
                landscape = GetComponent<LandscapeScale>();
            }

            age = 0f;
            Apply(0f);
        }

        private void Update()
        {
            if (age >= duration)
            {
                return;
            }

            age += Time.unscaledDeltaTime;
            Apply(Mathf.Clamp01(age / duration));
        }

        private void Apply(float t)
        {
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            group.alpha = eased;
            float s = Mathf.Lerp(startScale, 1f, eased) * (landscape != null ? landscape.CurrentScale : 1f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
