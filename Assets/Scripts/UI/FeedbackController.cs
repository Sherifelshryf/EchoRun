using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// Cosmetic feedback only: expanding rings and particle sparkles in the world, floating score popups on the
    /// canvas, screen shake, phone haptics, a screen flash on death and the reactive background (ArenaAmbience).
    /// Reacts to game events and is ticked by GameManager with unscaled time, so effects finish even after the
    /// run has ended. Uses fixed pools; nothing is created at runtime.
    /// </summary>
    public class FeedbackController : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] bursts;
        [SerializeField] private Text[] popups;
        [SerializeField] private RectTransform popupLayer;
        [SerializeField] private Image flash;
        [Tooltip("Name labels that follow power-up orbs (one per orb in the pool).")]
        [SerializeField] private Text[] orbLabels;
        [Tooltip("World-space particle system used for sparkle bursts (emitted on demand, no continuous emission).")]
        [SerializeField] private ParticleSystem sparkles;
        [SerializeField] private ArenaAmbience ambience;

        [SerializeField] private float popupDuration = 0.9f;
        [SerializeField] private float popupRise = 1.1f;
        [SerializeField] private float flashDuration = 0.3f;
        [SerializeField] private float flashPeakAlpha = 0.12f;
        [Tooltip("Screen shake on death: world units and real seconds.")]
        [SerializeField] private float deathShake = 0.28f;
        [SerializeField] private float deathShakeSeconds = 0.35f;
        [SerializeField] private float shieldShake = 0.14f;
        [SerializeField] private float shieldShakeSeconds = 0.22f;

        private GameManager game;
        private Camera gameCamera;
        private Canvas canvas;
        private float[] burstAge;
        private float[] burstDuration;
        private float[] burstFrom;
        private float[] burstTo;
        private Color[] burstColor;
        private float[] popupAge;
        private float[] popupHalfWidth;
        private Vector2[] popupWorld;
        private Color[] popupColor;
        private float flashAge = float.MaxValue;
        private EchoPhase lastEchoPhase;
        private EchoVisualMode lastEchoMode;
        private RunState lastState;
        private readonly Dictionary<int, string> scorePopupTexts = new Dictionary<int, string>();
        private Camera uiCamera;
        private string[] comboPopupTexts;

        /// <summary>The reactive background (GameManager sets its palette from the arena theme).</summary>
        public ArenaAmbience Ambience => ambience;
        private float shakeAge = float.MaxValue;
        private float shakeSeconds;
        private float shakeAmplitude;
        private bool cameraOffset;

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
            popupHalfWidth = new float[popups.Length];
            popupWorld = new Vector2[popups.Length];
            popupColor = new Color[popups.Length];

            game.PickupCollected += OnPickupCollected;
            game.NewBestReached += OnNewBestReached;
            game.Collectibles.Spawned += OnSpawned;
            game.StateChanged += OnStateChanged;
            game.PowerUps.ShieldGained += OnShieldGained;
            game.PowerUps.ShieldUsed += OnShieldUsed;
            game.Swarm.EchoSpawned += OnSwarmEchoSpawned;
            game.Swarm.EchoActivated += OnSwarmEchoActivated;
            game.Swarm.NearMiss += OnNearMiss;
            game.Swarm.ComboChanged += OnComboChanged;
            game.Swarm.EchoCleared += OnEchoCleared;
            ambience.Initialize(game);
            comboPopupTexts = new string[game.Config.swarmMaxCombo + 1];
            for (int i = 2; i < comboPopupTexts.Length; i++)
            {
                comboPopupTexts[i] = "x" + i + " COMBO";
            }
            Clear();
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.PickupCollected -= OnPickupCollected;
                game.NewBestReached -= OnNewBestReached;
                game.Collectibles.Spawned -= OnSpawned;
                game.StateChanged -= OnStateChanged;
                game.PowerUps.ShieldGained -= OnShieldGained;
                game.PowerUps.ShieldUsed -= OnShieldUsed;
                game.Swarm.EchoSpawned -= OnSwarmEchoSpawned;
                game.Swarm.EchoActivated -= OnSwarmEchoActivated;
                game.Swarm.NearMiss -= OnNearMiss;
                game.Swarm.ComboChanged -= OnComboChanged;
                game.Swarm.EchoCleared -= OnEchoCleared;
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
            sparkles.Clear();
            shakeAge = float.MaxValue;
            lastEchoPhase = EchoPhase.Hidden;
            lastEchoMode = EchoVisualMode.Normal;
            foreach (Text label in orbLabels)
            {
                label.gameObject.SetActive(false);
            }
        }

        public void Tick(float unscaledDeltaTime)
        {
            EchoPhase phase = game.Echo.Phase;
            if (phase == EchoPhase.Active && lastEchoPhase != EchoPhase.Active)
            {
                Burst(game.Echo.Position, game.Config.echoColor, 0.3f, 1.6f, 0.5f);
                Sparkle(game.Echo.Position, game.Config.echoColor, 14, 1f);
            }

            lastEchoPhase = phase;

            // The echo's power-up look changed: a ring burst in its new colour draws the eye to it.
            EchoVisualMode mode = game.Echo.VisualMode;
            if (mode != lastEchoMode && phase != EchoPhase.Hidden && game.State == RunState.Playing)
            {
                Burst(game.Echo.Position, game.Echo.AccentColor, 0.3f, 1.6f, 0.45f);
            }

            lastEchoMode = mode;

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

            uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            UpdateOrbLabels();
            for (int i = 0; i < popups.Length; i++)
            {
                if (popupAge[i] >= popupDuration)
                {
                    continue;
                }

                popupAge[i] += unscaledDeltaTime;
                float t = Mathf.Clamp01(popupAge[i] / popupDuration);
                Vector2 world = popupWorld[i] + Vector2.up * (popupRise * (1f - (1f - t) * (1f - t)));
                popups[i].rectTransform.anchoredPosition = KeepOnScreen(ToLayer(world), popupHalfWidth[i],
                    popups[i].rectTransform.rect.height * 0.5f);
                Color c = popupColor[i];
                c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                popups[i].color = c;
                popups[i].gameObject.SetActive(t < 1f);
            }

            ambience.Tick(Time.deltaTime, unscaledDeltaTime);
            UpdateShake(unscaledDeltaTime);

            if (flashAge < flashDuration)
            {
                flashAge += unscaledDeltaTime;
                Color c = flash.color;
                c.a = flashPeakAlpha * (1f - Mathf.Clamp01(flashAge / flashDuration));
                flash.color = c;
                flash.enabled = flashAge < flashDuration;
            }
        }

        private void OnPickupCollected(Collectible pickup, bool byEcho, int points)
        {
            GameConfig c = game.Config;
            if (pickup.Type == CollectibleType.PowerUp)
            {
                PowerUpDefinition definition = c.GetPowerUp(pickup.PowerUp);
                Burst(pickup.Position, definition.color, 0.3f, 1.8f, 0.5f);
                Sparkle(pickup.Position, definition.color, 22, 1.2f);
                Popup(game.Player.Position, definition.displayName, definition.color);
                Haptics.Play(HapticKind.Medium);
                return;
            }

            Color color = pickup.Type == CollectibleType.EnergyCell ? c.energyCellColor : c.resonanceSparkColor;
            Burst(pickup.Position, color, 0.2f, byEcho ? 1.4f : 1.1f, 0.4f);
            Sparkle(pickup.Position, color, byEcho ? 16 : 12, 1f);
            Haptics.Play(HapticKind.Light);
            if (byEcho)
            {
                Burst(game.Echo.Position, c.echoColor, 0.3f, 1.1f, 0.35f);
            }

            Popup(pickup.Position, ScoreText(points, byEcho), color);
        }

        // Cached so a given popup text is only built once.
        private string ScoreText(int points, bool byEcho)
        {
            int key = points * 2 + (byEcho ? 1 : 0);
            if (!scorePopupTexts.TryGetValue(key, out string text))
            {
                text = (byEcho ? "ECHO +" : "+") + points;
                scorePopupTexts[key] = text;
            }

            return text;
        }

        // Passing your best mid-run: a gold flourish on the orb, so the moment doesn't wait for game over.
        private void OnNewBestReached()
        {
            Color gold = game.Config.energyCellColor;
            Burst(game.Player.Position, gold, 0.3f, 2.2f, 0.6f);
            Sparkle(game.Player.Position, gold, 26, 1.3f);
            Popup(game.Player.Position + Vector2.up * 0.9f, "NEW BEST!", gold);
            Haptics.Play(HapticKind.Medium);
        }

        private void OnSpawned(Collectible pickup)
        {
            if (pickup.Type == CollectibleType.ResonanceSpark)
            {
                // A small ripple where the spark lands on the route, so it never just "appears".
                Burst(pickup.Position, game.Config.resonanceSparkColor, 1.2f, 0.2f, 0.4f);
            }
            else if (pickup.Type == CollectibleType.PowerUp)
            {
                Burst(pickup.Position, game.Config.GetPowerUp(pickup.PowerUp).color, 1.6f, 0.3f, 0.5f);
            }
        }

        private void OnShieldGained()
        {
            Color c = game.Config.GetPowerUp(PowerUpType.Shield).color;
            Burst(game.Player.Position, c, 0.3f, 1.6f, 0.5f);
            Sparkle(game.Player.Position, c, 16, 1f);
            Popup(game.Player.Position, game.Config.GetPowerUp(PowerUpType.Shield).displayName, c);
            Haptics.Play(HapticKind.Medium);
        }

        private void OnShieldUsed()
        {
            Burst(game.Player.Position, Color.white, 0.3f, 2.4f, 0.5f);
            Sparkle(game.Player.Position, Color.white, 24, 1.4f);
            Popup(game.Player.Position, "SHIELD BROKE", Color.white);
            Shake(shieldShake, shieldShakeSeconds);
            Haptics.Play(HapticKind.Medium);
        }

        // Swarm: a closing ring and "+1 ECHO" at the start point as a new echo starts its warning.
        private void OnSwarmEchoSpawned(EchoPlayback echo)
        {
            Vector2 start = game.EchoHistory.Count > 0 ? game.EchoHistory.PositionAt(0) : echo.Position;
            Burst(start, game.Config.echoColor, 2.2f, 0.4f, game.Config.swarmEchoWarnSeconds);
            Popup(start, "+1 ECHO", WithAlpha(game.Config.echoColor, 1f));
        }

        private void OnSwarmEchoActivated(EchoPlayback echo)
        {
            Burst(echo.Position, game.Config.echoColor, 0.3f, 1.6f, 0.5f);
            Sparkle(echo.Position, game.Config.echoColor, 14, 1f);
            ambience.Ripple(echo.Position, game.Config.echoColor);
            Haptics.Play(HapticKind.Light);
        }

        // Swarm extras: a close shave, a growing combo and the clear orb removing an echo.
        private void OnNearMiss()
        {
            Burst(game.Player.Position, Color.white, 0.4f, 1.3f, 0.3f);
            Popup(game.Player.Position + Vector2.up * 0.3f, "CLOSE!", Color.white);
            Haptics.Play(HapticKind.Light);
        }

        private void OnComboChanged(int combo)
        {
            Popup(game.Player.Position + Vector2.up * 0.6f, comboPopupTexts[Mathf.Clamp(combo, 2, comboPopupTexts.Length - 1)],
                game.Config.energyCellColor);
        }

        private void OnEchoCleared(Vector2 position)
        {
            Burst(position, Color.white, 0.2f, 2.4f, 0.5f);
            Sparkle(position, Color.white, 24, 1.3f);
            Popup(position, "ECHO CLEARED", Color.white);
            Haptics.Play(HapticKind.Medium);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        /// <summary>Emits a burst of glowing particles from a point (allocation-free).</summary>
        private void Sparkle(Vector2 position, Color color, int count, float speedScale)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = new Vector3(position.x, position.y, 0f),
                startColor = color,
            };
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value * 0.8f) / count * Mathf.PI * 2f;
                float speed = Random.Range(1.6f, 4.2f) * speedScale;
                emit.velocity = new Vector3(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed, 0f);
                emit.startSize = Random.Range(0.07f, 0.17f);
                emit.startLifetime = Random.Range(0.3f, 0.6f);
                sparkles.Emit(emit, 1);
            }
        }

        private void Shake(float amplitude, float seconds)
        {
            // A stronger shake replaces a weaker one in progress, never the other way round.
            float remaining = shakeAge < shakeSeconds ? shakeAmplitude * (1f - shakeAge / shakeSeconds) : 0f;
            if (amplitude < remaining)
            {
                return;
            }

            shakeAmplitude = amplitude;
            shakeSeconds = seconds;
            shakeAge = 0f;
        }

        private void UpdateShake(float unscaledDeltaTime)
        {
            Transform cam = gameCamera.transform;
            Vector2 basePosition = game.Arena.CameraBasePosition;
            if (shakeAge < shakeSeconds)
            {
                shakeAge += unscaledDeltaTime;
                float fade = 1f - Mathf.Clamp01(shakeAge / shakeSeconds);
                float t = shakeAge * 38f;
                Vector2 offset = new Vector2(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f)
                    * (2f * shakeAmplitude * fade * fade);
                cam.position = new Vector3(basePosition.x + offset.x, basePosition.y + offset.y, cam.position.z);
                cameraOffset = true;
            }
            else if (cameraOffset)
            {
                cam.position = new Vector3(basePosition.x, basePosition.y, cam.position.z);
                cameraOffset = false;
            }
        }

        // Keeps a name label under each active power-up orb so players can read what it does.
        private void UpdateOrbLabels()
        {
            IReadOnlyList<Collectible> orbs = game.Collectibles.PowerUpOrbs;
            bool playing = game.IsRunActive;
            for (int i = 0; i < orbLabels.Length; i++)
            {
                Collectible orb = i < orbs.Count ? orbs[i] : null;
                bool show = playing && orb != null && orb.IsActive;
                if (orbLabels[i].gameObject.activeSelf != show)
                {
                    orbLabels[i].gameObject.SetActive(show);
                }

                if (!show)
                {
                    continue;
                }

                PowerUpDefinition definition = game.Config.GetPowerUp(orb.PowerUp);
                if (!ReferenceEquals(orbLabels[i].text, definition.displayName))
                {
                    orbLabels[i].text = definition.displayName;
                    orbLabels[i].color = definition.color;
                }

                orbLabels[i].rectTransform.anchoredPosition = ToLayer(orb.Position + Vector2.down * 0.6f);
            }
        }

        // A popup near a screen edge (by the stick, say) slides in just far enough to be read in full.
        private Vector2 KeepOnScreen(Vector2 local, float halfWidth, float halfHeight)
        {
            Rect r = popupLayer.rect;
            local.x = Mathf.Clamp(local.x, r.xMin + halfWidth, Mathf.Max(r.xMin + halfWidth, r.xMax - halfWidth));
            local.y = Mathf.Clamp(local.y, r.yMin + halfHeight, Mathf.Max(r.yMin + halfHeight, r.yMax - halfHeight));
            return local;
        }

        private Vector2 ToLayer(Vector2 world)
        {
            Vector3 screen = gameCamera.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(popupLayer, screen, uiCamera, out Vector2 local);
            return local;
        }

        private void OnStateChanged(RunState state)
        {
            // Pausing and resuming keep the run's effects; only a new run, the menu or game over reset them.
            bool pauseTransition = state == RunState.Paused || state == RunState.Resuming
                || (state == RunState.Playing && lastState == RunState.Resuming);
            lastState = state;
            if (pauseTransition)
            {
                return;
            }

            if (state == RunState.GameOver)
            {
                // In Swarm the Classic echo is hidden: the burst goes to the echo that caught the player.
                Vector2 catcher = game.Mode == GameMode.Swarm ? game.Swarm.CatcherPosition : game.Echo.Position;
                Burst(game.Player.Position, Color.white, 0.2f, 2.6f, 0.6f);
                Burst(catcher, game.Config.echoColor, 0.2f, 2.0f, 0.6f);
                Sparkle(game.Player.Position, game.Config.playerColor, 36, 1.6f);
                Sparkle(catcher, game.Config.echoColor, 28, 1.3f);
                ambience.Ripple(game.Player.Position, game.Config.resonanceSparkColor);
                Shake(deathShake, deathShakeSeconds);
                Haptics.Play(HapticKind.Heavy);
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
            popupHalfWidth[slot] = Mathf.Min(popups[slot].preferredWidth, popups[slot].rectTransform.rect.width) * 0.5f + 12f;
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
