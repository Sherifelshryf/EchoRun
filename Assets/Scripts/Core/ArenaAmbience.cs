using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Cosmetic, reactive background: two slow glows drifting behind the grid, a grid and border glow that get
    /// brighter and pulse faster the longer the run lasts, a violet ripple across the arena when the echo
    /// arrives (with a violet tint while it is dangerous) and a ripple on death. Ticked by FeedbackController;
    /// scaled time drives the drift, so pause and the death slow motion freeze or slow it too.
    /// </summary>
    public class ArenaAmbience : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer glowA;
        [SerializeField] private SpriteRenderer glowB;
        [SerializeField] private SpriteRenderer ripple;

        [Tooltip("Seconds of survival for the background to reach full intensity.")]
        [Min(1f)] [SerializeField] private float rampSeconds = 90f;
        [SerializeField] private float rippleSeconds = 0.9f;
        [SerializeField] private Color calmColor = new Color(0.2f, 0.45f, 1f, 1f);
        [SerializeField] private Color intenseColor = new Color(0.15f, 0.95f, 1f, 1f);

        private GameManager game;
        private Arena arena;
        private float intensity;
        private float danger;
        private float clock;
        private float rippleAge = float.MaxValue;
        private Color rippleColor;
        private EchoPhase lastEchoPhase;

        /// <summary>Arena theme: the glows drift between a calm and an intense colour.</summary>
        public void SetPalette(Color calm, Color intense)
        {
            calmColor = calm;
            intenseColor = intense;
        }

        public void Initialize(GameManager gameManager)
        {
            game = gameManager;
            arena = game.Arena;
            ripple.enabled = false;
        }

        /// <summary>Starts a ripple across the arena from a world point.</summary>
        public void Ripple(Vector2 origin, Color color)
        {
            ripple.transform.position = new Vector3(origin.x, origin.y, 0f);
            rippleColor = color;
            rippleAge = 0f;
            ripple.enabled = true;
        }

        public void Tick(float scaledDeltaTime, float unscaledDeltaTime)
        {
            EchoPlayback echo = game.Echo;
            if (echo.Phase == EchoPhase.Active && lastEchoPhase != EchoPhase.Active && game.IsRunActive)
            {
                Ripple(echo.Position, game.Config.echoColor);
            }

            lastEchoPhase = echo.Phase;

            float targetIntensity = game.IsRunActive || game.State == RunState.GameOver
                ? Mathf.Clamp01(game.ElapsedTime / rampSeconds)
                : 0.12f;
            // Swarm echoes are almost always active, so its tint is softer to keep the arena readable.
            bool swarm = game.Mode == GameMode.Swarm;
            bool dangerous = swarm ? game.Swarm.ActiveCount > 0 : echo.IsDangerous && !game.PowerUps.IsActive(PowerUpType.GhostEcho);
            float targetDanger = game.State == RunState.Playing && dangerous ? (swarm ? 0.45f : 1f) : 0f;
            intensity = Mathf.MoveTowards(intensity, targetIntensity, unscaledDeltaTime * 0.5f);
            danger = Mathf.MoveTowards(danger, targetDanger, unscaledDeltaTime * 1.5f);
            clock += scaledDeltaTime * (0.35f + 1.3f * intensity);

            Rect b = arena.Bounds;
            Color echoColor = game.Config.echoColor;
            echoColor.a = 1f;

            // Drifting glows behind the grid.
            Color baseTint = Color.Lerp(calmColor, intenseColor, intensity);
            PlaceGlow(glowA, b, new Vector2(Mathf.Sin(clock * 0.21f) * 0.28f, Mathf.Cos(clock * 0.17f) * 0.3f),
                Color.Lerp(baseTint, echoColor, danger * 0.7f), 0.07f + 0.11f * intensity + 0.06f * danger);
            PlaceGlow(glowB, b, new Vector2(Mathf.Cos(clock * 0.13f + 1.7f) * 0.3f, Mathf.Sin(clock * 0.19f + 0.6f) * 0.32f),
                Color.Lerp(intenseColor, echoColor, 0.35f + 0.4f * danger), 0.05f + 0.09f * intensity + 0.05f * danger);

            // Grid and border glow: brighter and faster breathing as the run goes on.
            float breathe = 0.5f + 0.5f * Mathf.Sin(clock * Mathf.PI * 2f * (0.18f + 0.5f * intensity));
            float rippleFlash = 0f;
            if (rippleAge < rippleSeconds)
            {
                rippleAge += unscaledDeltaTime;
                float t = Mathf.Clamp01(rippleAge / rippleSeconds);
                float reach = new Vector2(b.width, b.height).magnitude * 2.2f;
                ripple.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, reach, 1f - (1f - t) * (1f - t));
                Color c = rippleColor;
                c.a = 0.55f * Mathf.Pow(1f - t, 1.5f);
                ripple.color = c;
                ripple.enabled = t < 1f;
                rippleFlash = 1f - t;
            }

            Color grid = Color.Lerp(arena.GridColor, intenseColor, intensity * 0.6f);
            grid = Color.Lerp(grid, echoColor, Mathf.Max(danger * 0.35f, rippleFlash * 0.6f));
            grid.a = arena.GridColor.a + 0.05f * intensity + 0.025f * breathe * (0.3f + intensity) + 0.08f * rippleFlash;
            arena.SetMood(grid, 0.5f + 0.3f * intensity + 0.15f * breathe * intensity + 0.3f * rippleFlash);
        }

        private static void PlaceGlow(SpriteRenderer glow, Rect bounds, Vector2 offset, Color color, float alpha)
        {
            glow.transform.position = new Vector3(bounds.center.x + offset.x * bounds.width, bounds.center.y + offset.y * bounds.height, 0f);
            glow.transform.localScale = Vector3.one * bounds.width * 1.5f;
            color.a = alpha;
            glow.color = color;
        }
    }
}
