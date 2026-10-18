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
        [SerializeField] private CollectibleSpawner collectibles;
        [SerializeField] private EchoRoute route;
        [SerializeField] private FeedbackController feedback;

        [Tooltip("Debug/testing aid: when off, touching the echo doesn't end the run.")]
        [SerializeField] private bool echoCollisionEnabled = true;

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
        public CollectibleSpawner Collectibles => collectibles;
        public EchoRoute Route => route;
        public FeedbackController Feedback => feedback;
        public Camera GameCamera => gameCamera;

        /// <summary>Selected difficulty (index into GameConfig.difficulties). Applies from the next run.</summary>
        public int DifficultyIndex { get; private set; }
        public DifficultySetting Difficulty => config.GetDifficulty(DifficultyIndex);

        public bool EchoCollisionEnabled
        {
            get => echoCollisionEnabled;
            set => echoCollisionEnabled = value;
        }

        private int runCount;

        public event Action<RunState> StateChanged;
        public event Action<int> DifficultyChanged;

        private void Awake()
        {
            if (config == null || arena == null || gameCamera == null || hud == null || player == null || echo == null || collectibles == null
                || route == null || feedback == null)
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
            collectibles.Initialize(config, arena, EchoHistory, player, echo);
            collectibles.Collected += OnCollected;
            route.Initialize(config, EchoHistory);
            feedback.Initialize(this, gameCamera);

            ResetRun();
            hud.Initialize(this, gameCamera);
            SetState(RunState.Menu);
        }

        // Fixed per-frame order: move the player, advance the clock, record where the player is at that
        // time, place the echo, check player/echo collision, then pickups and the route line. Each sample's
        // timestamp matches its position, and collisions are swept over the frame's movement so nothing tunnels.
        // Cosmetic feedback runs last, every frame, on unscaled time.
        private void Update()
        {
            TickGameplay(Time.deltaTime);
            feedback.Tick(Time.unscaledDeltaTime);
        }

        private void TickGameplay(float deltaTime)
        {
            Vector2 playerFrom = player.Position;
            Vector2 echoFrom = echo.Position;
            bool echoWasActive = echo.IsDangerous;

            player.Tick(deltaTime);
            if (State != RunState.Playing)
            {
                return;
            }

            ElapsedTime += deltaTime;
            EchoHistory.Record(ElapsedTime, player.Position);
            echo.Tick(ElapsedTime);

            // An echo that only just became active has no meaningful previous position to sweep from.
            if (!echoWasActive)
            {
                echoFrom = echo.Position;
            }

            if (echoCollisionEnabled && echo.IsDangerous && CollisionMath.MovingWithin(playerFrom, player.Position, echoFrom, echo.Position, EchoHitDistance))
            {
                EndRun();
                return;
            }

            collectibles.Tick(ElapsedTime, playerFrom, echoFrom);
            route.Tick(ElapsedTime);
        }

        /// <summary>Centre distance below which the player and echo collide (both share the player's radius).</summary>
        public float EchoHitDistance => Mathf.Max(0.01f, 2f * config.playerRadius - config.echoHitForgiveness);

        private void OnCollected(Collectible collectible, bool byEcho)
        {
            if (State == RunState.Playing)
            {
                Score += collectibles.ScoreFor(collectible.Type);
            }
        }

        /// <summary>Changes difficulty for the next run. Ignored during a run.</summary>
        public void SetDifficulty(int index)
        {
            if (State == RunState.Playing)
            {
                return;
            }

            int count = config.difficulties != null ? config.difficulties.Length : 1;
            DifficultyIndex = Mathf.Clamp(index, 0, Mathf.Max(0, count - 1));
            DifficultyChanged?.Invoke(DifficultyIndex);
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
            route.Clear();
            route.SetVisibleSeconds(Difficulty.routeVisibleSeconds);
            runCount++;
            collectibles.ResetSpawner(unchecked(Environment.TickCount + runCount * 7919));
        }

        private void SetState(RunState next)
        {
            State = next;
            player.SetControlEnabled(next == RunState.Playing);
            StateChanged?.Invoke(next);
        }
    }
}
