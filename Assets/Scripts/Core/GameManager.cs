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

        [Tooltip("Where the player starts each run, as a fraction of arena height measured from the bottom edge.")]
        [Range(0f, 1f)] [SerializeField] private float playerStartHeight = 0.3f;

        public RunState State { get; private set; } = RunState.Menu;
        public float ElapsedTime { get; private set; }
        public int Score { get; private set; }
        public GameConfig Config => config;
        public Arena Arena => arena;
        public PlayerController Player => player;

        public event Action<RunState> StateChanged;

        private void Awake()
        {
            if (config == null || arena == null || gameCamera == null || hud == null || player == null)
            {
                Debug.LogError("[GameManager] Missing scene references. Rebuild the scene via Echo Run > Rebuild Game Scene.", this);
                enabled = false;
                return;
            }

            gameCamera.backgroundColor = config.backgroundColor;
            arena.Initialize(config, gameCamera);
            player.Initialize(config, arena, gameCamera);
            ResetRun();
            hud.Initialize(this);
            SetState(RunState.Menu);
        }

        private void Update()
        {
            if (State == RunState.Playing)
            {
                ElapsedTime += Time.deltaTime;
            }
        }

        public void StartRun()
        {
            if (State == RunState.Playing)
            {
                return;
            }

            ResetRun();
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
        }

        private void SetState(RunState next)
        {
            State = next;
            player.SetControlEnabled(next == RunState.Playing);
            StateChanged?.Invoke(next);
        }
    }
}
