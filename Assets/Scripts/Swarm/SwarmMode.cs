using System;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Swarm mode rules. One energy orb is on the field at a time. Every orb collected adds an echo: after a short
    /// warning at the run's start point it appears there and replays your whole run from the beginning, as late
    /// as the moment it appeared. Echoes arrive at least swarmEchoMinGap apart, so a fast orb streak doesn't bunch
    /// them right behind you. Echoes pile up; touching any active one ends the run.
    /// Ticked by GameManager in the gameplay frame order; echoes come from a fixed pool built by the scene builder.
    /// </summary>
    public class SwarmMode : MonoBehaviour
    {
        [Tooltip("Pre-built echoes (each with a trail); the pool size caps how many can exist.")]
        [SerializeField] private EchoPlayback[] echoes;

        private GameConfig config;
        private Arena arena;
        private CollectibleSpawner collectibles;
        private PlayerController player;
        private EchoPlayback[] pool;
        private Vector2[] previous;
        private bool[] wasActive;
        private bool[] warned;
        private bool[] cleared;
        private bool[] nearMissArmed;
        private int count;
        private float lastOrbTime = float.NegativeInfinity;
        private float lastEchoDelay = float.NegativeInfinity;
        private Vector2 startPoint;
        private System.Random rng = new System.Random(1);

        /// <summary>A new echo started its warning at the start point.</summary>
        public event Action<EchoPlayback> EchoSpawned;

        /// <summary>An echo appeared and is now dangerous.</summary>
        public event Action<EchoPlayback> EchoActivated;

        /// <summary>The player passed very close to an active echo without touching it.</summary>
        public event Action NearMiss;

        /// <summary>The orb combo grew (2 = x2, ...).</summary>
        public event Action<int> ComboChanged;

        /// <summary>The clear orb removed this echo (at its position).</summary>
        public event Action<Vector2> EchoCleared;

        /// <summary>Current orb combo multiplier (1 = none).</summary>
        public int Combo { get; private set; } = 1;

        /// <summary>Fraction (1..0) of the combo window left before the combo resets.</summary>
        public float ComboTimeLeft(float runTime)
        {
            return Combo <= 1 ? 0f : Mathf.Clamp01(1f - (runTime - lastOrbTime) / config.swarmComboWindow);
        }

        /// <summary>Echoes added this run (queued, warning or active).</summary>
        public int Count => count;

        /// <summary>Where the echo that caught the player was (valid after HitsPlayer returned true).</summary>
        public Vector2 CatcherPosition { get; private set; }

        public int ActiveCount { get; private set; }

        public EchoPlayback EchoAt(int index) => pool[index];

        public void Initialize(GameConfig gameConfig, Arena gameArena, EchoRecorder history, CollectibleSpawner spawner,
            PlayerController playerController)
        {
            config = gameConfig;
            arena = gameArena;
            collectibles = spawner;
            player = playerController;
            int size = Mathf.Min(echoes.Length, config.swarmMaxEchoes);
            pool = new EchoPlayback[size];
            previous = new Vector2[size];
            wasActive = new bool[size];
            warned = new bool[size];
            cleared = new bool[size];
            nearMissArmed = new bool[size];
            for (int i = 0; i < size; i++)
            {
                pool[i] = echoes[i];
                pool[i].Initialize(config, history);
            }

            ResetSwarm(1);
        }

        public void ResetSwarm(int seed)
        {
            rng = new System.Random(seed);
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i].ResetEcho();
                wasActive[i] = false;
                warned[i] = false;
                cleared[i] = false;
                nearMissArmed[i] = false;
            }

            count = 0;
            ActiveCount = 0;
            Combo = 1;
            lastOrbTime = float.NegativeInfinity;
            lastEchoDelay = float.NegativeInfinity;
            // GameManager places the player on the start point before resetting the swarm.
            startPoint = player.Position;
        }

        /// <summary>
        /// Call when the player collects the orb: queue the next echo, update the combo, maybe offer a clear orb.
        /// Returns the combo multiplier for this orb's points.
        /// </summary>
        public int OnOrbCollected(float runTime)
        {
            if (count < pool.Length)
            {
                EchoPlayback echo = pool[count++];
                // Queued behind the previous echo if it is still close: its warning starts once the gap is up.
                lastEchoDelay = Mathf.Max(runTime + config.swarmEchoWarnSeconds, lastEchoDelay + config.swarmEchoMinGap);
                echo.SetDelay(lastEchoDelay, config.swarmEchoWarnSeconds, runTime);
            }

            Combo = runTime - lastOrbTime <= config.swarmComboWindow ? Mathf.Min(Combo + 1, config.swarmMaxCombo) : 1;
            lastOrbTime = runTime;
            if (Combo > 1)
            {
                ComboChanged?.Invoke(Combo);
            }

            if (ActiveCount >= config.swarmClearOrbMinEchoes && !ClearOrbOnField() && rng.NextDouble() < config.swarmClearOrbChance)
            {
                collectibles.SpawnPowerUpAt(PowerUpType.ClearEcho, FindOrbSpot(), runTime);
            }

            return Combo;
        }

        /// <summary>The clear orb was collected: the oldest echo still out disappears.</summary>
        public void ClearOldest()
        {
            for (int i = 0; i < count; i++)
            {
                if (!cleared[i])
                {
                    cleared[i] = true;
                    Vector2 at = pool[i].Position;
                    bool wasDangerous = pool[i].IsDangerous;
                    pool[i].ResetEcho();
                    if (wasDangerous)
                    {
                        ActiveCount = Mathf.Max(0, ActiveCount - 1);
                    }

                    EchoCleared?.Invoke(at);
                    return;
                }
            }
        }

        /// <summary>
        /// Counts near misses this frame: passing within the near-miss margin of an active echo (re-armed once the
        /// player is clearly away again). Call after the collision check.
        /// </summary>
        public int CheckNearMisses(Vector2 playerPosition, float hitDistance)
        {
            int misses = 0;
            float close = hitDistance + config.swarmNearMissMargin;
            float rearm = close + 0.6f;
            for (int i = 0; i < count; i++)
            {
                if (cleared[i] || !pool[i].IsDangerous)
                {
                    continue;
                }

                float distance = (pool[i].Position - playerPosition).magnitude;
                if (nearMissArmed[i] && distance < close)
                {
                    nearMissArmed[i] = false;
                    misses++;
                    NearMiss?.Invoke();
                }
                else if (distance > rearm)
                {
                    nearMissArmed[i] = true;
                }
            }

            return misses;
        }

        private bool ClearOrbOnField()
        {
            for (int i = 0; i < collectibles.PowerUpOrbs.Count; i++)
            {
                if (collectibles.PowerUpOrbs[i].IsActive)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Advances every echo and keeps one orb on the field.</summary>
        public void Tick(float runTime, float deltaTime)
        {
            ActiveCount = 0;
            if (Combo > 1 && runTime - lastOrbTime > config.swarmComboWindow)
            {
                Combo = 1;
            }

            for (int i = 0; i < count; i++)
            {
                if (cleared[i])
                {
                    continue;
                }

                EchoPlayback echo = pool[i];
                previous[i] = echo.Position;
                echo.Tick(runTime, deltaTime, false);
                // Cues follow the echo's own warning (a queued echo starts it a while after its orb).
                if (!warned[i] && echo.Phase != EchoPhase.Hidden)
                {
                    warned[i] = true;
                    EchoSpawned?.Invoke(echo);
                }

                bool active = echo.IsDangerous;
                if (active)
                {
                    ActiveCount++;
                    if (!wasActive[i])
                    {
                        // Just appeared: no meaningful previous position to sweep from; near misses arm once clear.
                        previous[i] = echo.Position;
                        nearMissArmed[i] = false;
                        EchoActivated?.Invoke(echo);
                    }
                }

                wasActive[i] = active;
            }
        }

        /// <summary>Places the orb if none is on the field (after Tick, so echo positions are current).</summary>
        public void EnsureOrb(float runTime)
        {
            for (int i = 0; i < collectibles.EnergyCells.Count; i++)
            {
                if (collectibles.EnergyCells[i].IsActive)
                {
                    return;
                }
            }

            collectibles.SpawnAt(CollectibleType.EnergyCell, FindOrbSpot(), runTime);
        }

        /// <summary>True if the player's movement this frame touched any active echo (swept, so nothing tunnels).</summary>
        public bool HitsPlayer(Vector2 playerFrom, Vector2 playerTo, float hitDistance)
        {
            for (int i = 0; i < count; i++)
            {
                if (!cleared[i] && pool[i].IsDangerous && CollisionMath.MovingWithin(playerFrom, playerTo, previous[i], pool[i].Position, hitDistance))
                {
                    CatcherPosition = pool[i].Position;
                    return true;
                }
            }

            return false;
        }

        // A random spot clear of the walls, far enough from the player, the start point and every echo (including
        // ones still warning).
        private Vector2 FindOrbSpot()
        {
            Rect b = arena.Bounds;
            float inset = collectibles.RadiusOf(CollectibleType.EnergyCell) + config.pickupWallMargin;
            Vector2 best = b.center;
            float bestScore = float.MinValue;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var spot = new Vector2(
                    Mathf.Lerp(b.xMin + inset, b.xMax - inset, (float)rng.NextDouble()),
                    Mathf.Lerp(b.yMin + inset, b.yMax - inset, (float)rng.NextDouble()));
                float fromPlayer = (spot - player.Position).magnitude;
                float fromEchoes = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (!cleared[i])
                    {
                        fromEchoes = Mathf.Min(fromEchoes, (spot - pool[i].Position).magnitude);
                    }
                }

                float fromStart = (spot - startPoint).magnitude;
                if (fromPlayer >= config.swarmOrbMinDistanceFromPlayer && fromEchoes >= config.swarmOrbMinDistanceFromEchoes
                    && fromStart >= config.swarmOrbMinDistanceFromStart)
                {
                    return spot;
                }

                // Remember the least-bad spot in case the arena is crowded.
                float score = Mathf.Min(fromPlayer / Mathf.Max(0.01f, config.swarmOrbMinDistanceFromPlayer),
                    Mathf.Min(fromEchoes / Mathf.Max(0.01f, config.swarmOrbMinDistanceFromEchoes),
                        fromStart / Mathf.Max(0.01f, config.swarmOrbMinDistanceFromStart)));
                if (score > bestScore)
                {
                    bestScore = score;
                    best = spot;
                }
            }

            return best;
        }
    }
}
