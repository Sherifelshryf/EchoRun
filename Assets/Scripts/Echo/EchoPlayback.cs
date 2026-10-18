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

    /// <summary>
    /// The echo: replays the player's recorded path <see cref="GameConfig.echoDelay"/> seconds late,
    /// after a short "incoming" cue. Driven explicitly by GameManager via <see cref="Tick"/>.
    /// </summary>
    public class EchoPlayback : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private SpriteRenderer cue;
        [SerializeField] private TrailRenderer trail;

        [Tooltip("Cue ring scale (relative to its rest size) at the start of the cue; it shrinks to 1.")]
        [SerializeField] private float cueStartScale = 3f;

        [Tooltip("Pulses per second of the incoming cue.")]
        [SerializeField] private float cuePulseRate = 3f;

        private GameConfig config;
        private EchoRecorder recorder;
        private Color bodyColor;
        private Color glowColor;
        private Color cueColor;
        private Vector3 cueBaseScale;

        public EchoPhase Phase { get; private set; } = EchoPhase.Hidden;
        public Vector2 Position => transform.position;

        /// <summary>Only an active echo can hurt the player.</summary>
        public bool IsDangerous => Phase == EchoPhase.Active;

        public void Initialize(GameConfig gameConfig, EchoRecorder history)
        {
            config = gameConfig;
            recorder = history;
            bodyColor = body.color;
            glowColor = glow.color;
            cueColor = cue.color;
            cueBaseScale = cue.transform.localScale;
            ResetEcho();
        }

        public void ResetEcho()
        {
            SetPhase(EchoPhase.Hidden);
            trail.Clear();
        }

        /// <param name="runTime">Seconds since the run started (same clock the recorder uses).</param>
        public void Tick(float runTime)
        {
            float delay = config.echoDelay;
            float cueDuration = Mathf.Min(config.echoCueDuration, delay);
            float playbackTime = runTime - delay;

            EchoPhase next = playbackTime >= 0f ? EchoPhase.Active
                : runTime >= delay - cueDuration ? EchoPhase.Incoming
                : EchoPhase.Hidden;

            // Before the delay, sampling clamps to the oldest sample: the spot where the echo will emerge.
            if (next != EchoPhase.Hidden && recorder.TrySample(Mathf.Max(0f, playbackTime), out Vector2 p))
            {
                transform.position = new Vector3(p.x, p.y, transform.position.z);
            }

            if (next != Phase)
            {
                SetPhase(next);
            }

            if (Phase == EchoPhase.Incoming)
            {
                float progress = cueDuration > 0f ? Mathf.Clamp01((runTime - (delay - cueDuration)) / cueDuration) : 1f;
                AnimateCue(progress, runTime);
            }
        }

        private void SetPhase(EchoPhase phase)
        {
            Phase = phase;
            bool active = phase == EchoPhase.Active;
            bool incoming = phase == EchoPhase.Incoming;

            body.enabled = active || incoming;
            glow.enabled = active;
            cue.enabled = incoming;
            body.color = bodyColor;
            cue.transform.localScale = cueBaseScale;

            if (active)
            {
                // Start a fresh trail at the emergence point so nothing streaks in from an old position.
                trail.Clear();
            }

            trail.emitting = active;
        }

        private void AnimateCue(float progress, float runTime)
        {
            // Ring closes in on the emergence point while a faint ghost fades up.
            float scale = Mathf.Lerp(cueStartScale, 1f, progress);
            cue.transform.localScale = cueBaseScale * scale;
            float pulse = 0.6f + 0.4f * Mathf.Sin(runTime * cuePulseRate * 2f * Mathf.PI);
            Color c = cueColor;
            c.a = cueColor.a * pulse * Mathf.Lerp(0.4f, 1f, progress);
            cue.color = c;

            Color ghost = bodyColor;
            ghost.a = bodyColor.a * 0.35f * progress;
            body.color = ghost;
        }
    }
}
