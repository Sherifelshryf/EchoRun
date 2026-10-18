using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// Cosmetic feedback only: expanding rings in the world, floating score popups on the canvas and a
    /// screen flash on death. Reacts to game events and is ticked by GameManager with unscaled time,
    /// so effects finish even after the run has ended. Uses fixed pools; nothing is created at runtime.
    /// </summary>
    public class FeedbackController : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] bursts;
        [SerializeField] private Text[] popups;
        [SerializeField] private RectTransform popupLayer;
        [SerializeField] private Image flash;

        [SerializeField] private float popupDuration = 0.9f;
        [SerializeField] private float popupRise = 1.1f;
        [SerializeField] private float flashDuration = 0.3f;
        [SerializeField] private float flashPeakAlpha = 0.2f;

        private GameManager game;
        private Camera gameCamera;
        private Canvas canvas;
        private float[] burstAge;
        private float[] burstDuration;
        private float[] burstFrom;
        private float[] burstTo;
        private Color[] burstColor;
        private float[] popupAge;
        private Vector2[] popupWorld;
        private Color[] popupColor;
        private float flashAge = float.MaxValue;
        private EchoPhase lastEchoPhase;
        private string cellPopupText;
        private string sparkPopupText;

        public void Initialize(GameManager gameManager, Camera cam)
        {
            game = gameManager;
            gameCamera = cam;
            canvas = popupLayer.GetComponentInParent<Canvas>().rootCanvas;
            burstAge = new float[bursts.Length];
            burstDuration = new float[bursts.Length];
            burstFrom = new float[bursts.Length];
            burstTo = new float[bursts.Length];
            burstColor = new Color[bursts.Length];
            popupAge = new float[popups.Length];
            popupWorld = new Vector2[popups.Length];
            popupColor = new Color[popups.Length];
            cellPopupText = "+" + game.Config.energyCellScore;
            sparkPopupText = "ECHO +" + game.Config.resonanceSparkScore;

            game.Collectibles.Collected += OnCollected;
            game.Collectibles.Spawned += OnSpawned;
            game.StateChanged += OnStateChanged;
            Clear();
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.Collectibles.Collected -= OnCollected;
                game.Collectibles.Spawned -= OnSpawned;
                game.StateChanged -= OnStateChanged;
            }
        }

        /// <summary>True if a popup with exactly this text is currently showing (for tests and debugging).</summary>
        public bool IsShowingPopup(string text)
        {
            for (int i = 0; i < popups.Length; i++)
            {
                if (popups[i].gameObject.activeSelf && popups[i].text == text)
                {
                    return true;
                }
            }

            return false;
        }

        public void Clear()
        {
            for (int i = 0; i < bursts.Length; i++)
            {
                bursts[i].enabled = false;
                burstAge[i] = float.MaxValue;
            }

            for (int i = 0; i < popups.Length; i++)
            {
                popups[i].gameObject.SetActive(false);
                popupAge[i] = float.MaxValue;
            }

            flash.enabled = false;
            flashAge = float.MaxValue;
            lastEchoPhase = EchoPhase.Hidden;
        }

        public void Tick(float unscaledDeltaTime)
        {
            EchoPhase phase = game.Echo.Phase;
            if (phase == EchoPhase.Active && lastEchoPhase != EchoPhase.Active)
            {
                Burst(game.Echo.Position, game.Config.echoColor, 0.3f, 1.6f, 0.5f);
            }

            lastEchoPhase = phase;

            for (int i = 0; i < bursts.Length; i++)
            {
                if (burstAge[i] >= burstDuration[i])
                {
                    continue;
                }

                burstAge[i] += unscaledDeltaTime;
                float t = Mathf.Clamp01(burstAge[i] / burstDuration[i]);
                float eased = 1f - (1f - t) * (1f - t);
                bursts[i].transform.localScale = Vector3.one * Mathf.Lerp(burstFrom[i], burstTo[i], eased);
                Color c = burstColor[i];
                c.a *= 1f - t;
                bursts[i].color = c;
                bursts[i].enabled = t < 1f;
            }

            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            for (int i = 0; i < popups.Length; i++)
            {
                if (popupAge[i] >= popupDuration)
                {
                    continue;
                }

                popupAge[i] += unscaledDeltaTime;
                float t = Mathf.Clamp01(popupAge[i] / popupDuration);
                Vector2 world = popupWorld[i] + Vector2.up * (popupRise * (1f - (1f - t) * (1f - t)));
                Vector3 screen = gameCamera.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(popupLayer, screen, uiCamera, out Vector2 local);
                popups[i].rectTransform.anchoredPosition = local;
                Color c = popupColor[i];
                c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                popups[i].color = c;
                popups[i].gameObject.SetActive(t < 1f);
            }

            if (flashAge < flashDuration)
            {
                flashAge += unscaledDeltaTime;
                Color c = flash.color;
                c.a = flashPeakAlpha * (1f - Mathf.Clamp01(flashAge / flashDuration));
                flash.color = c;
                flash.enabled = flashAge < flashDuration;
            }
        }

        private void OnCollected(Collectible pickup, bool byEcho)
        {
            GameConfig c = game.Config;
            if (byEcho)
            {
                Burst(pickup.Position, c.resonanceSparkColor, 0.2f, 1.4f, 0.45f);
                Burst(game.Echo.Position, c.echoColor, 0.3f, 1.1f, 0.35f);
                Popup(pickup.Position, sparkPopupText, c.resonanceSparkColor);
            }
            else
            {
                Burst(pickup.Position, c.energyCellColor, 0.2f, 1.1f, 0.35f);
                Popup(pickup.Position, cellPopupText, c.energyCellColor);
            }
        }

        private void OnSpawned(Collectible pickup)
        {
            if (pickup.Type == CollectibleType.ResonanceSpark)
            {
                // A small ripple where the spark lands on the route, so it never just "appears".
                Burst(pickup.Position, game.Config.resonanceSparkColor, 1.2f, 0.2f, 0.4f);
            }
        }

        private void OnStateChanged(RunState state)
        {
            if (state == RunState.GameOver)
            {
                Burst(game.Player.Position, Color.white, 0.2f, 2.6f, 0.6f);
                Burst(game.Echo.Position, game.Config.echoColor, 0.2f, 2.0f, 0.6f);
                Color tint = game.Config.echoColor;
                tint.a = flashPeakAlpha;
                flash.color = tint;
                flash.enabled = true;
                flashAge = 0f;
            }
            else
            {
                Clear();
            }
        }

        private void Burst(Vector2 position, Color color, float fromScale, float toScale, float duration)
        {
            int slot = OldestSlot(burstAge, burstDuration);
            bursts[slot].transform.position = new Vector3(position.x, position.y, 0f);
            bursts[slot].transform.localScale = Vector3.one * fromScale;
            bursts[slot].color = color;
            bursts[slot].enabled = true;
            burstAge[slot] = 0f;
            burstDuration[slot] = duration;
            burstFrom[slot] = fromScale;
            burstTo[slot] = toScale;
            burstColor[slot] = color;
        }

        private void Popup(Vector2 world, string text, Color color)
        {
            int slot = 0;
            for (int i = 1; i < popups.Length; i++)
            {
                if (popupAge[i] > popupAge[slot])
                {
                    slot = i;
                }
            }

            popups[slot].text = text;
            popups[slot].color = color;
            popups[slot].gameObject.SetActive(true);
            popupAge[slot] = 0f;
            popupWorld[slot] = world;
            popupColor[slot] = color;
        }

        // A finished slot if there is one, otherwise the one closest to finishing.
        private static int OldestSlot(float[] age, float[] duration)
        {
            int best = 0;
            float bestProgress = -1f;
            for (int i = 0; i < age.Length; i++)
            {
                float progress = duration[i] > 0f ? age[i] / duration[i] : float.MaxValue;
                if (progress > bestProgress)
                {
                    bestProgress = progress;
                    best = i;
                }
            }

            return best;
        }
    }
}
