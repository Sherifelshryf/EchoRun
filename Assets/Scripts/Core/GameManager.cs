using System;
using UnityEngine;

namespace EchoRun
{
    public enum RunState
    {
        Menu,
        Playing,
        GameOver,

        /// <summary>Run frozen with the pause menu open.</summary>
        Paused,

        /// <summary>Run still frozen while the countdown after Resume runs.</summary>
        Resuming,
    }

    public enum GameMode
    {
        /// <summary>One echo 5 s behind you, pickups, sparks and power-ups. Portrait, finger-follow (or joystick setting).</summary>
        Classic,

        /// <summary>Every orb adds an echo that replays your run from its start. Landscape, floating joystick.</summary>
        Swarm,
    }

    /// <summary>
    /// Owns run state, score, elapsed time and power-up rules, and initialises the other scene systems explicitly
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
        [SerializeField] private AudioManager sound;
        [SerializeField] private SwarmMode swarm;

        [Tooltip("Debug/testing aid: when off, touching the echo doesn't end the run.")]
        [SerializeField] private bool echoCollisionEnabled = true;

        [Tooltip("Debug/testing aid: every power-up is available regardless of saved progress.")]
        [SerializeField] private bool unlockAllPowerUps;

        [Tooltip("Debug/testing aid: when off, no power-ups appear and no unlocks are earned.")]
        [SerializeField] private bool powerUpsEnabled = true;

        [Tooltip("Slow motion right after a death: time scale at the moment of impact, easing back to normal.")]
        [Range(0.05f, 1f)] [SerializeField] private float deathSlowMoScale = 0.2f;
        [Tooltip("Real seconds the death slow motion takes to ease back to normal speed.")]
        [Min(0f)] [SerializeField] private float deathSlowMoSeconds = 0.45f;

        [Tooltip("Where the player starts each run, as a fraction of arena height measured from the bottom edge.")]
        [Range(0f, 1f)] [SerializeField] private float playerStartHeight = 0.3f;

        private int runCount;
        private float deathSlowMoRemaining;
        private float ignoreFocusLossUntil;
        private int displayRefreshRate = 60;
        private string appliedTheme;
        private int bestAtRunStart;
        private bool newBestAnnounced;

        public RunState State { get; private set; } = RunState.Menu;

        /// <summary>True from the start of a run until it ends, including while paused.</summary>
        public bool IsRunActive => State == RunState.Playing || State == RunState.Paused || State == RunState.Resuming;

        /// <summary>Seconds left of the countdown after Resume (0 unless resuming).</summary>
        public float ResumeCountdownRemaining { get; private set; }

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
        public AudioManager Sound => sound;
        public SwarmMode Swarm => swarm;

        /// <summary>Coins and achievements.</summary>
        public Progression Progression { get; private set; }

        /// <summary>Selected mode (remembered between sessions). Applies from the next run.</summary>
        public GameMode Mode { get; private set; }
        public Camera GameCamera => gameCamera;
        public PowerUpState PowerUps { get; private set; }

        /// <summary>Best score on the current difficulty, including the run that just ended.</summary>
        public int BestScore { get; private set; }

        /// <summary>True when the run that just ended set a new best score.</summary>
        public bool IsNewBest { get; private set; }

        /// <summary>Power-up unlocked by the run that just ended, if any (shown on the game over screen).</summary>
        public PowerUpType? NewlyUnlocked { get; private set; }

        /// <summary>Selected difficulty (index into GameConfig.difficulties). Applies from the next run.</summary>
        public int DifficultyIndex { get; private set; }
        public DifficultySetting Difficulty => config.GetDifficulty(DifficultyIndex);

        public bool EchoCollisionEnabled
        {
            get => echoCollisionEnabled;
            set => echoCollisionEnabled = value;
        }

        public bool UnlockAllPowerUps
        {
            get => unlockAllPowerUps;
            set => unlockAllPowerUps = value;
        }

        public bool PowerUpsEnabled
        {
            get => powerUpsEnabled;
            set => powerUpsEnabled = value;
        }

        /// <summary>Centre distance below which the player and echo collide (both share the player's radius).</summary>
        public float EchoHitDistance => Mathf.Max(0.01f, 2f * config.playerRadius - config.echoHitForgiveness);

        public event Action<RunState> StateChanged;
        public event Action<int> DifficultyChanged;
        public event Action<GameMode> ModeChanged;

        /// <summary>Raised for every pickup that pays out: (pickup, collected by echo, points awarded after multipliers).</summary>
        public event Action<Collectible, bool, int> PickupCollected;

        /// <summary>Raised once per run, the moment the score passes the best from before the run (if there was one).</summary>
        public event Action NewBestReached;

        private void Awake()
        {
            if (config == null || arena == null || gameCamera == null || hud == null || player == null || echo == null || collectibles == null
                || route == null || feedback == null || sound == null || swarm == null)
            {
                Debug.LogError("[GameManager] Missing scene references. Rebuild the scene via Echo Run > Rebuild Game Scene.", this);
                enabled = false;
                return;
            }

            // Phones default to 30 fps, which adds a frame of input lag. Play runs at the display's own refresh rate
            // (60/90/120 Hz); menus and pause drop to about 60 to save battery (see ApplyFrameRate).
            int refreshRate = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            displayRefreshRate = refreshRate >= 30 ? refreshRate : 60;

            gameCamera.backgroundColor = config.backgroundColor;
            arena.Initialize(config, gameCamera);
            player.Initialize(config, arena, gameCamera);

            // The history must cover the Classic delay plus the extra lag Echo Freeze can add, and a whole Swarm run
            // (Swarm echoes replay from the start). Changing echo timing in GameConfig takes effect on the next scene load.
            float historySeconds = Mathf.Max(config.echoDelay + config.maxEchoExtraLag, config.swarmHistorySeconds);
            EchoHistory = new EchoRecorder(
                EchoRecorder.CapacityFor(historySeconds, config.echoHistoryBufferSeconds, config.echoSampleInterval),
                config.echoSampleInterval);
            Mode = ProgressStore.SelectedMode == (int)GameMode.Swarm ? GameMode.Swarm : GameMode.Classic;
            PowerUps = new PowerUpState(config);
            PowerUps.Activated += OnPowerUpActivated;
            PowerUps.Ended += OnPowerUpEnded;

            echo.Initialize(config, EchoHistory);
            collectibles.Initialize(config, arena, EchoHistory, player, echo, PowerUps);
            collectibles.Collected += OnCollected;
            route.Initialize(config, EchoHistory);
            swarm.Initialize(config, arena, EchoHistory, collectibles, player);
            Progression = new Progression(this);
            feedback.Initialize(this, gameCamera);
            sound.Initialize(this);
            ProfileStore.Changed += ApplyTheme;
            ApplyTheme();

            ResetRun(false);
            hud.Initialize(this, gameCamera);
            SetState(RunState.Menu);
        }

        private void OnDestroy()
        {
            ProfileStore.Changed -= ApplyTheme;
            Time.timeScale = 1f;
        }

        // Fixed per-frame order: move the player, advance the clock, record where the player is at that
        // time, place the echo, check player/echo collision, then pickups, power-up timers and the route line.
        // Each sample's timestamp matches its position, and collisions are swept over the frame's movement so
        // nothing tunnels. Cosmetic feedback runs last, every frame, on unscaled time.
        private void Update()
        {
            // The Android back button (Escape) is handled by HUDController, which knows which panel is on top.
            if (State == RunState.Resuming)
            {
                ResumeCountdownRemaining -= Time.unscaledDeltaTime;
                if (ResumeCountdownRemaining <= 0f)
                {
                    ResumeCountdownRemaining = 0f;
                    Time.timeScale = PowerUps.IsActive(PowerUpType.SlowTime) ? config.slowTimeScale : 1f;
                    SetState(RunState.Playing);
                }
            }

            // Death slow motion eases back to normal speed (cosmetic: gameplay has already stopped).
            if (deathSlowMoRemaining > 0f)
            {
                deathSlowMoRemaining = Mathf.Max(0f, deathSlowMoRemaining - Time.unscaledDeltaTime);
                float t = 1f - deathSlowMoRemaining / deathSlowMoSeconds;
                Time.timeScale = Mathf.Lerp(deathSlowMoScale, 1f, t * t);
            }

            TickGameplay(Time.deltaTime, Time.unscaledDeltaTime);
            feedback.Tick(Time.unscaledDeltaTime);
            sound.Tick(Time.unscaledDeltaTime);
        }

        // Leaving the app (home button, a call) pauses the run instead of letting it play on unseen.
        private void OnApplicationPause(bool paused)
        {
            if (paused && Time.realtimeSinceStartup >= ignoreFocusLossUntil)
            {
                Pause();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // On phones, pulling down the notification shade only removes focus. Desktop and the Editor ignore
            // focus so clicking another window doesn't interrupt a run.
            if (!hasFocus && Application.isMobilePlatform && Time.realtimeSinceStartup >= ignoreFocusLossUntil)
            {
                Pause();
            }
        }

        private void TickGameplay(float deltaTime, float realDeltaTime)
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
            if (Mode == GameMode.Swarm)
            {
                TickSwarm(deltaTime, playerFrom, echoFrom);
                return;
            }

            echo.Tick(ElapsedTime, deltaTime, PowerUps.EchoFrozen);

            // An echo that only just became active has no meaningful previous position to sweep from.
            if (!echoWasActive)
            {
                echoFrom = echo.Position;
            }

            if (echoCollisionEnabled && echo.IsDangerous && !PowerUps.IsActive(PowerUpType.GhostEcho)
                && CollisionMath.MovingWithin(playerFrom, player.Position, echoFrom, echo.Position, EchoHitDistance)
                && !PowerUps.TryAbsorbHit())
            {
                EndRun();
                return;
            }

            collectibles.Tick(ElapsedTime, deltaTime, playerFrom, echoFrom);
            PowerUps.Tick(realDeltaTime);
            UpdateEffectVisuals();
            route.Tick(ElapsedTime, echo.PlaybackTime);
            Progression.Tick();
        }

        /// <summary>Equipped arena theme: arena colours, camera background and the reactive background's palette.</summary>
        private void ApplyTheme()
        {
            CosmeticItem theme = ProfileStore.EquippedItem(CosmeticCategory.Theme);
            if (theme.Id == appliedTheme)
            {
                return;
            }

            appliedTheme = theme.Id;
            arena.ApplyTheme(theme.Border, theme.Floor, theme.Grid);
            gameCamera.backgroundColor = theme.Background;
            Color calm = theme.Grid;
            calm.a = 1f;
            Color intense = theme.Border;
            intense.a = 1f;
            feedback.Ambience.SetPalette(calm, intense);
        }

        // Swarm frame order: echoes, then collision with any of them, then the orb.
        private void TickSwarm(float deltaTime, Vector2 playerFrom, Vector2 echoFrom)
        {
            swarm.Tick(ElapsedTime, deltaTime);
            if (echoCollisionEnabled && swarm.HitsPlayer(playerFrom, player.Position, EchoHitDistance))
            {
                EndRun();
                return;
            }

            int nearMisses = swarm.CheckNearMisses(player.Position, EchoHitDistance);
            AddScore(nearMisses * config.swarmNearMissScore);

            collectibles.Tick(ElapsedTime, deltaTime, playerFrom, echoFrom);
            swarm.EnsureOrb(ElapsedTime);
            Progression.Tick();
        }

        private void UpdateEffectVisuals()
        {
            EchoVisualMode mode = EchoVisualMode.Normal;
            if (PowerUps.IsActive(PowerUpType.EchoFreeze))
            {
                mode = EchoVisualMode.Frozen;
            }
            else if (PowerUps.IsActive(PowerUpType.GhostEcho))
            {
                mode = EchoVisualMode.Ghost;
            }
            else if (PowerUps.IsActive(PowerUpType.EchoAlly))
            {
                mode = EchoVisualMode.Ally;
            }

            bool ghostEnding = PowerUps.IsActive(PowerUpType.GhostEcho) && PowerUps.Remaining <= config.ghostEndWarningSeconds;
            echo.SetVisualMode(mode, ghostEnding);
            player.SetShieldVisual(PowerUps.HasShield, PowerUps.GraceRemaining > 0f);
        }

        private void OnCollected(Collectible collectible, bool byEcho)
        {
            if (State != RunState.Playing)
            {
                return;
            }

            if (Mode == GameMode.Swarm)
            {
                if (collectible.Type == CollectibleType.PowerUp)
                {
                    // The rare clear orb: removes the oldest echo, no points.
                    swarm.ClearOldest();
                    PickupCollected?.Invoke(collectible, byEcho, 0);
                    return;
                }

                int orbPoints = config.swarmOrbScore * swarm.OnOrbCollected(ElapsedTime);
                AddScore(orbPoints);
                PickupCollected?.Invoke(collectible, byEcho, orbPoints);
                return;
            }

            if (collectible.Type == CollectibleType.PowerUp)
            {
                PowerUps.Grant(collectible.PowerUp);
                PickupCollected?.Invoke(collectible, byEcho, 0);
                return;
            }

            int points = collectibles.ScoreFor(collectible.Type) * PowerUps.ScoreMultiplier;
            AddScore(points);
            if (collectible.Type == CollectibleType.EnergyCell)
            {
                PowerUps.AddMeterCell();
            }

            PickupCollected?.Invoke(collectible, byEcho, points);
        }

        private void AddScore(int points)
        {
            if (points == 0)
            {
                return;
            }

            Score += points;
            if (!newBestAnnounced && bestAtRunStart > 0 && Score > bestAtRunStart)
            {
                newBestAnnounced = true;
                NewBestReached?.Invoke();
            }
        }

        private void OnPowerUpActivated(PowerUpType type)
        {
            if (type == PowerUpType.SlowTime)
            {
                Time.timeScale = config.slowTimeScale;
            }
        }

        private void OnPowerUpEnded(PowerUpType type)
        {
            if (type == PowerUpType.SlowTime)
            {
                Time.timeScale = 1f;
            }
        }

        /// <summary>Changes difficulty for the next run. Ignored during a run.</summary>
        public void SetDifficulty(int index)
        {
            if (IsRunActive)
            {
                return;
            }

            int count = config.difficulties != null ? config.difficulties.Length : 1;
            DifficultyIndex = Mathf.Clamp(index, 0, Mathf.Max(0, count - 1));
            DifficultyChanged?.Invoke(DifficultyIndex);
        }

        /// <summary>Changes the mode for the next run (and remembers it). Ignored during a run.</summary>
        public void SetGameMode(GameMode mode)
        {
            if (IsRunActive)
            {
                return;
            }

            Mode = mode;
            ProgressStore.SelectedMode = (int)mode;
            ProgressStore.Save();
            BestScore = BestFor(mode);
            ModeChanged?.Invoke(mode);
        }

        public void StartRun()
        {
            if (State == RunState.Playing)
            {
                return;
            }

            ResetRun(true);
            EchoHistory.Record(0f, player.Position);
            SetState(RunState.Playing);
        }

        /// <summary>
        /// Freezes the run and opens the pause menu. Pausing during the resume countdown goes back to the menu.
        /// Time.timeScale is 0 while paused so trails and anything else on scaled time freeze too.
        /// </summary>
        public void Pause()
        {
            if (State != RunState.Playing && State != RunState.Resuming)
            {
                return;
            }

            ResumeCountdownRemaining = 0f;
            Time.timeScale = 0f;
            SetState(RunState.Paused);
        }

        /// <summary>Closes the pause menu and starts the countdown; play continues when it reaches zero.</summary>
        public void Resume()
        {
            if (State != RunState.Paused)
            {
                return;
            }

            ResumeCountdownRemaining = config.resumeCountdownSeconds;
            SetState(RunState.Resuming);
        }

        /// <summary>Ends the active run. Safe to call repeatedly: only the first call has any effect.</summary>
        public void EndRun()
        {
            if (State != RunState.Playing)
            {
                return;
            }

            PowerUps.EndActive();
            deathSlowMoRemaining = deathSlowMoSeconds;
            Time.timeScale = deathSlowMoSeconds > 0f ? deathSlowMoScale : 1f;
            RecordBestScore();
            if (Mode == GameMode.Classic)
            {
                RecordRunCompleted();
            }
            else
            {
                NewlyUnlocked = null;
            }

            SetState(RunState.GameOver);
        }

        public void ReturnToMenu()
        {
            ResetRun(false);
            SetState(RunState.Menu);
        }

        /// <summary>Best score for a mode (Classic: on the selected difficulty).</summary>
        public int BestFor(GameMode mode)
        {
            return mode == GameMode.Swarm ? ProgressStore.SwarmBestScore : ProgressStore.GetBestScore(DifficultyIndex);
        }

        private void RecordBestScore()
        {
            int previous = BestFor(Mode);
            IsNewBest = Score > previous;
            BestScore = Mathf.Max(previous, Score);
            if (IsNewBest)
            {
                if (Mode == GameMode.Swarm)
                {
                    ProgressStore.SwarmBestScore = Score;
                }
                else
                {
                    ProgressStore.SetBestScore(DifficultyIndex, Score);
                }

                ProgressStore.Save();
            }
        }

        /// <summary>
        /// Phones only (desktop and the Editor keep vsync, so tests are unaffected): full refresh rate while playing or
        /// counting down for the lowest input lag; about 60 fps elsewhere. Android needs the refresh rate divided by
        /// a whole number, so 120 Hz gives 60, 90 Hz gives 45 and 60 Hz stays 60.
        /// </summary>
        private void ApplyFrameRate(RunState state)
        {
            if (!Application.isMobilePlatform)
            {
                return;
            }

            bool live = state == RunState.Playing || state == RunState.Resuming;
            int divisor = live ? 1 : Mathf.Max(1, Mathf.RoundToInt(displayRefreshRate / 60f));
            Application.targetFrameRate = displayRefreshRate / divisor;
        }

        /// <summary>
        /// Stick editor (Settings ▸ MOVE, from the menu): show the landscape (Swarm) or portrait (Classic) arena so the
        /// fixed stick can be placed where it will be used. Ignored during a run.
        /// </summary>
        public void PreviewOrientation(bool landscape)
        {
            if (!IsRunActive)
            {
                SetLandscape(landscape);
            }
        }

        // Swarm plays in landscape (on phones the screen rotates); the menu and Classic stay portrait.
        // The orientation is forced: auto-rotation would wait for the player to turn the phone and never happens
        // with rotation lock on (found on device, 2026-10-21).
        private void SetLandscape(bool landscape)
        {
            arena.Landscape = landscape;
            ScreenOrientation wanted = landscape ? ScreenOrientation.LandscapeLeft : ScreenOrientation.Portrait;
            if (!Application.isMobilePlatform || Screen.orientation == wanted)
            {
                return;
            }

            // Rotating can briefly take focus from the app; don't let that auto-pause the run that is starting.
            ignoreFocusLossUntil = Time.realtimeSinceStartup + 1.5f;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.orientation = wanted;
        }

        /// <summary>One power-up unlocks per completed run, in GameConfig.powerUpUnlockOrder. Saved locally.</summary>
        private void RecordRunCompleted()
        {
            NewlyUnlocked = null;
            if (!powerUpsEnabled)
            {
                return;
            }

            ProgressStore.RunsCompleted++;
            int unlocked = ProgressStore.UnlockedPowerUps;
            PowerUpType[] order = config.powerUpUnlockOrder;
            if (order != null && unlocked < order.Length)
            {
                NewlyUnlocked = order[unlocked];
                ProgressStore.UnlockedPowerUps = unlocked + 1;
            }

            ProgressStore.Save();
        }

        /// <param name="forRun">True when a run is about to start (Swarm then switches to landscape); false for the menu.</param>
        private void ResetRun(bool forRun)
        {
            bool swarmRun = forRun && Mode == GameMode.Swarm;
            SetLandscape(swarmRun);
            ResumeCountdownRemaining = 0f;
            deathSlowMoRemaining = 0f;
            IsNewBest = false;
            BestScore = BestFor(Mode);
            bestAtRunStart = BestScore;
            newBestAnnounced = false;
            ElapsedTime = 0f;
            Score = 0;
            Time.timeScale = 1f;
            Rect b = arena.Bounds;
            // Swarm starts in the centre: echoes emerge from the start point, and the centre survives the rotation.
            player.ResetTo(swarmRun ? b.center : new Vector2(b.center.x, b.yMin + b.height * playerStartHeight));
            player.UseJoystick = swarmRun || SettingsStore.Joystick;
            EchoHistory.Clear();
            echo.ResetEcho();
            route.Clear();
            route.SetVisibleSeconds(Difficulty.routeVisibleSeconds);

            int orderLength = config.powerUpUnlockOrder != null ? config.powerUpUnlockOrder.Length : 0;
            PowerUps.UnlockedCount = !powerUpsEnabled || swarmRun ? 0 : unlockAllPowerUps ? orderLength : ProgressStore.UnlockedPowerUps;
            PowerUps.ResetForRun(Mathf.CeilToInt(config.shieldMeterCells * Difficulty.powerUpRarity));
            UpdateEffectVisuals();

            runCount++;
            int seed = unchecked(Environment.TickCount + runCount * 7919);
            collectibles.ResetSpawner(seed, Difficulty.powerUpRarity);
            collectibles.AutoSpawn = !swarmRun;
            swarm.ResetSwarm(seed);
        }

        private void SetState(RunState next)
        {
            // After the resume countdown, a finger already resting on the arena steers straight away.
            bool resumed = State == RunState.Resuming && next == RunState.Playing;
            State = next;
            player.SetControlEnabled(next == RunState.Playing, resumed);

            // The menu legend shows the orb; a live one behind the buttons only gets in the way.
            player.gameObject.SetActive(next != RunState.Menu);
            ApplyFrameRate(next);
            StateChanged?.Invoke(next);
        }
    }
}
