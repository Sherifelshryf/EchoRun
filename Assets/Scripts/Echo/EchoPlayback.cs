using UnityEngine;

namespace EchoRun
{
    public enum EchoPhase
    {
        /// <summary>Not enough history yet; nothing shown.</summary>
        Hidden,

        /// <summary>Warning cue at the spot where the echo will emerge. Not dangerous.</summary>
        Incoming,

        /// <summary>Replaying the recorded path at the configured delay. Dangerous.</summary>
        Active,
    }

    /// <summary>How the echo looks; set by GameManager from the active power-up.</summary>
    public enum EchoVisualMode
    {
        Normal,
        Frozen,
        Ghost,
        Ally,
    }

    /// <summary>
    /// The echo: replays the player's recorded path <see cref="GameConfig.echoDelay"/> seconds late,
    /// after a short "incoming" cue. Looks like a ghost of the player: a hollow shell with a flickering core.
    /// It keeps its own playback clock, so Echo Freeze can stop it and it can then catch up smoothly
    /// (it never jumps). Driven explicitly by GameManager via <see cref="Tick"/>.
    /// </summary>
    public class EchoPlayback : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer shell;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private SpriteRenderer cue;

        [Tooltip("Optional short trail behind the echo (Swarm echoes). Only drawn while the echo is active.")]
        [SerializeField] private TrailRenderer trail;

        [Tooltip("Cue ring scale (relative to its rest size) at the start of the cue; it shrinks to 1.")]
        [SerializeField] private float cueStartScale = 3f;

        [Tooltip("Pulses per second of the incoming cue.")]
        [SerializeField] private float cuePulseRate = 3f;

        [Tooltip("Flicker speed of the ghostly core while active.")]
        [SerializeField] private float flickerRate = 9f;

        private GameConfig config;
        private EchoRecorder recorder;
        private Color bodyColor;
        private Color shellColor;
        private Color glowColor;
        private Color cueColor;
        private Vector3 cueBaseScale;

        private EchoVisualMode visualMode;
        private bool modeEndingSoon;
        private float delay;
        private float cueSeconds;

        public EchoPhase Phase { get; private set; } = EchoPhase.Hidden;
        public EchoVisualMode VisualMode => visualMode;

        /// <summary>Current ring colour (violet = dangerous, pale = harmless). Exposed for tests.</summary>
        public Color ShellColor => shell.color;

        /// <summary>The signature colour of the current mode (used for bursts and labels).</summary>
        public Color AccentColor => Accent(visualMode);
        public Vector2 Position => transform.position;

        /// <summary>Path time the echo is replaying (run time minus the delay, minus any freeze lag).</summary>
        public float PlaybackTime { get; private set; }

        /// <summary>How far behind the player the echo is, in seconds of path time.</summary>
        public float LagAt(float runTime)
        {
            return runTime - PlaybackTime;
        }

        /// <summary>Only an active echo can hurt the player.</summary>
        public bool IsDangerous => Phase == EchoPhase.Active;

        public void Initialize(GameConfig gameConfig, EchoRecorder history)
        {
            config = gameConfig;
            recorder = history;
            bodyColor = body.color;
            shellColor = shell.color;
            glowColor = glow.color;
            cueColor = cue.color;
            cueBaseScale = cue.transform.localScale;
            ResetEcho();
        }

        /// <summary>Delay this echo replays at, in seconds (Classic: GameConfig.echoDelay).</summary>
        public float Delay => delay;

        public void ResetEcho()
        {
            delay = config.echoDelay;
            cueSeconds = config.echoCueDuration;
            PlaybackTime = -delay;
            visualMode = EchoVisualMode.Normal;
            modeEndingSoon = false;
            SetPhase(EchoPhase.Hidden);
        }

        /// <summary>
        /// Swarm: this echo replays the run from its start, <paramref name="replayDelay"/> seconds late, after a
        /// <paramref name="cue"/>-second warning at the start point.
        /// </summary>
        /// <param name="runTime">Current run time, so the playback clock starts exactly on time (no catch-up).</param>
        public void SetDelay(float replayDelay, float cue, float runTime)
        {
            delay = replayDelay;
            cueSeconds = cue;
            PlaybackTime = runTime - delay;
            SetPhase(EchoPhase.Hidden);
        }

        /// <param name="endingSoon">True near the end of Ghost Echo: the echo flashes back to its dangerous look.</param>
        public void SetVisualMode(EchoVisualMode mode, bool endingSoon)
        {
            modeEndingSoon = endingSoon;
            if (mode == visualMode)
            {
                return;
            }

            visualMode = mode;
            SetPhase(Phase);
        }

        /// <param name="runTime">Seconds since the run started (same clock the recorder uses).</param>
        /// <param name="deltaTime">Run-clock seconds since the last tick.</param>
        /// <param name="frozen">True while Echo Freeze holds the echo in place.</param>
        public void Tick(float runTime, float deltaTime, bool frozen)
        {
            float target = runTime - delay;
            if (!frozen)
            {
                // Normally locked to exactly `delay` behind; after a freeze, replay faster until back on time.
                PlaybackTime = PlaybackTime < target
                    ? Mathf.Min(target, PlaybackTime + deltaTime * config.freezeCatchUpRate)
                    : target;
            }

            // Never fall further behind than the recorded history covers (moves smoothly, never jumps).
            PlaybackTime = Mathf.Max(PlaybackTime, target - config.maxEchoExtraLag);

            float cueDuration = Mathf.Min(cueSeconds, delay);
            EchoPhase next = PlaybackTime >= 0f ? EchoPhase.Active
                : PlaybackTime >= -cueDuration ? EchoPhase.Incoming
                : EchoPhase.Hidden;

            // Before the echo appears, sampling clamps to the oldest sample: the spot where it will emerge.
            if (next != EchoPhase.Hidden && recorder.TrySample(Mathf.Max(0f, PlaybackTime), out Vector2 p))
            {
                transform.position = new Vector3(p.x, p.y, transform.position.z);
            }

            if (next != Phase)
            {
                SetPhase(next);
            }

            if (Phase == EchoPhase.Incoming)
            {
                float progress = cueDuration > 0f ? Mathf.Clamp01((PlaybackTime + cueDuration) / cueDuration) : 1f;
                AnimateCue(progress, runTime);
            }
            else if (Phase == EchoPhase.Active)
            {
                // Near the end of Ghost Echo, alternate with the dangerous look as a warning.
                EchoVisualMode shown = visualMode == EchoVisualMode.Ghost && modeEndingSoon && Mathf.Repeat(runTime * 6f, 1f) < 0.5f
                    ? EchoVisualMode.Normal
                    : visualMode;
                ApplyLook(shown, runTime);
            }
        }

        // Visual language: the violet ring means "can hurt you"; only Ghost replaces it (pale, no glow).
        // The core and glow show the effect: icy for Freeze, gold (energy) for Ally.
        private void ApplyLook(EchoVisualMode mode, float runTime)
        {
            float flicker = mode == EchoVisualMode.Normal || mode == EchoVisualMode.Ally
                ? 0.7f + 0.3f * Mathf.Sin(runTime * flickerRate * 2f * Mathf.PI)
                : 1f;
            switch (mode)
            {
                case EchoVisualMode.Ghost:
                    shell.color = WithAlpha(config.echoGhostColor, 0.6f);
                    body.color = WithAlpha(config.echoGhostColor, 0.25f);
                    glow.color = WithAlpha(config.echoGhostColor, 0f);
                    break;
                case EchoVisualMode.Frozen:
                    shell.color = shellColor;
                    body.color = WithAlpha(config.echoFrozenColor, 0.95f);
                    glow.color = WithAlpha(config.echoFrozenColor, 0.55f);
                    break;
                case EchoVisualMode.Ally:
                    shell.color = shellColor;
                    body.color = WithAlpha(config.energyCellColor, 0.9f * flicker);
                    glow.color = WithAlpha(config.energyCellColor, 0.5f);
                    break;
                default:
                    shell.color = shellColor;
                    body.color = WithAlpha(bodyColor, bodyColor.a * flicker);
                    glow.color = glowColor;
                    break;
            }
        }

        private Color Accent(EchoVisualMode mode)
        {
            switch (mode)
            {
                case EchoVisualMode.Ghost:
                    return config.echoGhostColor;
                case EchoVisualMode.Frozen:
                    return config.echoFrozenColor;
                case EchoVisualMode.Ally:
                    return config.energyCellColor;
                default:
                    return WithAlpha(shellColor, 1f);
            }
        }

        private static Color WithAlpha(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        private void SetPhase(EchoPhase phase)
        {
            Phase = phase;
            bool active = phase == EchoPhase.Active;
            bool incoming = phase == EchoPhase.Incoming;

            body.enabled = active || incoming;
            shell.enabled = active || incoming;
            glow.enabled = active;
            cue.enabled = incoming;
            if (trail != null)
            {
                trail.Clear();
                trail.emitting = active;
            }

            ApplyLook(visualMode, 0f);
            cue.transform.localScale = cueBaseScale;
        }

        private void AnimateCue(float progress, float runTime)
        {
            // Ring closes in on the emergence point while a faint ghost fades up.
            cue.transform.localScale = cueBaseScale * Mathf.Lerp(cueStartScale, 1f, progress);
            float pulse = 0.6f + 0.4f * Mathf.Sin(runTime * cuePulseRate * 2f * Mathf.PI);
            Color c = cueColor;
            c.a = cueColor.a * pulse * Mathf.Lerp(0.5f, 1f, progress);
            cue.color = c;

            Color ghost = bodyColor;
            ghost.a = bodyColor.a * 0.4f * progress;
            body.color = ghost;
            Color s = shellColor;
            s.a = shellColor.a * 0.5f * progress;
            shell.color = s;
        }
    }
}
