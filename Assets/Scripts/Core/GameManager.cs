using System;
using UnityEngine;

namespace EchoRun
{
    public enum RunState
    {
        Menu,
        Playing,
        GameOver,
    }

    /// <summary>
    /// Owns run state, score and elapsed time, and initialises the other scene systems explicitly
    /// (instead of relying on script execution order).
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private Camera gameCamera;
        [SerializeField] private Arena arena;
        [SerializeField] private HUDController hud;
        [SerializeField] private PlayerController player;
        [SerializeField] private EchoPlayback echo;

        [Tooltip("Where the player starts each run, as a fraction of arena height measured from the bottom edge.")]
        [Range(0f, 1f)] [SerializeField] private float playerStartHeight = 0.3f;

        public RunState State { get; private set; } = RunState.Menu;
        public float ElapsedTime { get; private set; }
        public int Score { get; private set; }
        public GameConfig Config => config;
        public Arena Arena => arena;
        public PlayerController Player => player;
        public EchoPlayback Echo => echo;
        public EchoRecorder EchoHistory { get; private set; }

        public event Action<RunState> StateChanged;

        private void Awake()
        {
            if (config == null || arena == null || gameCamera == null || hud == null || player == null || echo == null)
            {
                Debug.LogError("[GameManager] Missing scene references. Rebuild the scene via Echo Run > Rebuild Game Scene.", this);
                enabled = false;
                return;
            }

            gameCamera.backgroundColor = config.backgroundColor;
            arena.Initialize(config, gameCamera);
            player.Initialize(config, arena, gameCamera);

            // Changing echo timing in GameConfig takes effect on the next scene load.
            EchoHistory = new EchoRecorder(
                EchoRecorder.CapacityFor(config.echoDelay, config.echoHistoryBufferSeconds, config.echoSampleInterval),
                config.echoSampleInterval);
            echo.Initialize(config, EchoHistory);

            ResetRun();
            hud.Initialize(this);
            SetState(RunState.Menu);
        }

        // Fixed per-frame order: move the player, advance the clock, record where the player is
        // at that time, then place the echo. Each sample's timestamp matches its position exactly.
        private void Update()
        {
            float deltaTime = Time.deltaTime;
            player.Tick(deltaTime);
            if (State != RunState.Playing)
            {
                return;
            }

            ElapsedTime += deltaTime;
            EchoHistory.Record(ElapsedTime, player.Position);
            echo.Tick(ElapsedTime);
        }

        public void StartRun()
        {
            if (State == RunState.Playing)
            {
                return;
            }

            ResetRun();
            EchoHistory.Record(0f, player.Position);
            SetState(RunState.Playing);
        }

        /// <summary>Ends the active run. Safe to call repeatedly: only the first call has any effect.</summary>
        public void EndRun()
        {
            if (State != RunState.Playing)
            {
                return;
            }

            SetState(RunState.GameOver);
        }

        public void ReturnToMenu()
        {
            ResetRun();
            SetState(RunState.Menu);
        }

        private void ResetRun()
        {
            ElapsedTime = 0f;
            Score = 0;
            Rect b = arena.Bounds;
            player.ResetTo(new Vector2(b.center.x, b.yMin + b.height * playerStartHeight));
            EchoHistory.Clear();
            echo.ResetEcho();
        }

        private void SetState(RunState next)
        {
            State = next;
            player.SetControlEnabled(next == RunState.Playing);
            StateChanged?.Invoke(next);
        }
    }
}
