using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// The main menu's live demo: an orb loops a figure-eight, its route is drawn behind it, and its echo follows
    /// the same route a moment later, so the core idea reads at a glance. UI-only, on unscaled time.
    /// </summary>
    public class MenuDemo : MonoBehaviour
    {
        [SerializeField] private RectTransform orb;
        [SerializeField] private RectTransform echo;
        [SerializeField] private RectTransform[] trail;
        [SerializeField] private RectTransform[] route;
        [SerializeField] private RectTransform youLabel;
        [SerializeField] private RectTransform echoLabel;
        [SerializeField] private float loopSeconds = 6f;
        [SerializeField] private float echoDelay = 1.6f;

        private RectTransform area;
        private float time;

        private void OnEnable()
        {
            area = (RectTransform)transform;
            time = 0f;
            Place();
        }

        private void Update()
        {
            time += Time.unscaledDeltaTime;
            Place();
        }

        private void Place()
        {
            Vector2 orbPosition = PathAt(time);
            Vector2 echoPosition = PathAt(time - echoDelay);
            orb.anchoredPosition = orbPosition;
            echo.anchoredPosition = echoPosition;
            youLabel.anchoredPosition = orbPosition + new Vector2(0f, 62f);
            echoLabel.anchoredPosition = echoPosition + new Vector2(0f, 62f);

            // Short motion trail right behind the orb.
            for (int i = 0; i < trail.Length; i++)
            {
                trail[i].anchoredPosition = PathAt(time - 0.035f * (i + 1));
            }

            // The route the echo will follow: the stretch between the echo and the orb.
            for (int i = 0; i < route.Length; i++)
            {
                float u = (i + 1f) / (route.Length + 1f);
                route[i].anchoredPosition = PathAt(time - echoDelay * (1f - u));
            }
        }

        // A figure-eight filling the demo area.
        private Vector2 PathAt(float t)
        {
            Rect r = area.rect;
            float a = t / loopSeconds * Mathf.PI * 2f;
            return new Vector2(Mathf.Sin(a) * r.width * 0.4f, Mathf.Sin(2f * a) * r.height * 0.36f);
        }
    }
}
