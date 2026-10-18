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

        public EchoPhase Phase { get; private set; } = EchoPhase.Hidden;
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

        public void ResetEcho()
        {
            PlaybackTime = -config.echoDelay;
            visualMode = EchoVisualMode.Normal;
            SetPhase(EchoPhase.Hidden);
        }

        public void SetVisualMode(EchoVisualMode mode)
        {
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
            float delay = config.echoDelay;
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

            float cueDuration = Mathf.Min(config.echoCueDuration, delay);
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
                float flicker = visualMode == EchoVisualMode.Frozen ? 1f : 0.7f + 0.3f * Mathf.Sin(runTime * flickerRate * 2f * Mathf.PI);
                Color c = ModeColor(bodyColor);
                c.a *= flicker;
                body.color = c;
            }
        }

        // Tint and fade the echo to show power-up effects on it.
        private Color ModeColor(Color baseColor)
        {
            switch (visualMode)
            {
                case EchoVisualMode.Frozen:
                    return new Color(0.55f, 0.85f, 1f, baseColor.a);
                case EchoVisualMode.Ghost:
                    return new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * 0.3f);
                case EchoVisualMode.Ally:
                    return new Color(0.45f, 1f, 0.6f, baseColor.a);
                default:
                    return baseColor;
            }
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
            body.color = ModeColor(bodyColor);
            shell.color = ModeColor(shellColor);
            glow.color = ModeColor(glowColor);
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
