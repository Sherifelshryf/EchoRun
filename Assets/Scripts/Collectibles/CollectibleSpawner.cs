using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Owns the pickup pools: where and when energy cells and Resonance sparks appear, and who can collect them.
    /// Energy cells: player only. Resonance sparks: active echo only, placed on the player's recorded path so
    /// the echo is guaranteed to reach them later. Ticked by GameManager while a run is playing.
    /// </summary>
    public class CollectibleSpawner : MonoBehaviour
    {
        private const int SpawnAttempts = 16;

        [SerializeField] private Collectible energyCellPrefab;
        [SerializeField] private Collectible resonanceSparkPrefab;

        private GameConfig config;
        private Arena arena;
        private EchoRecorder history;
        private PlayerController player;
        private EchoPlayback echo;
        private Collectible[] cells = Array.Empty<Collectible>();
        private Collectible[] sparks = Array.Empty<Collectible>();
        private System.Random rng = new System.Random(0);
        private float nextCellTime;
        private float nextSparkTime;

        public IReadOnlyList<Collectible> EnergyCells => cells;
        public IReadOnlyList<Collectible> ResonanceSparks => sparks;

        /// <summary>Raised when a pickup appears.</summary>
        public event Action<Collectible> Spawned;

        /// <summary>Raised once per collected pickup; the flag is true when the echo collected it.</summary>
        public event Action<Collectible, bool> Collected;

        public void Initialize(GameConfig gameConfig, Arena gameArena, EchoRecorder echoHistory, PlayerController playerController, EchoPlayback echoPlayback)
        {
            config = gameConfig;
            arena = gameArena;
            history = echoHistory;
            player = playerController;
            echo = echoPlayback;
            cells = CreatePool(energyCellPrefab, config.maxEnergyCells);
            sparks = CreatePool(resonanceSparkPrefab, config.maxResonanceSparks);
        }

        public float RadiusOf(CollectibleType type)
        {
            return type == CollectibleType.EnergyCell ? config.energyCellRadius : config.resonanceSparkRadius;
        }

        public int ScoreFor(CollectibleType type)
        {
            return type == CollectibleType.EnergyCell ? config.energyCellScore : config.resonanceSparkScore;
        }

        /// <summary>Hides every pickup and restarts spawn timing with a new random sequence.</summary>
        public void ResetSpawner(int seed)
        {
            foreach (Collectible c in cells)
            {
                c.Despawn();
            }

            foreach (Collectible s in sparks)
            {
                s.Despawn();
            }

            rng = new System.Random(seed);
            nextCellTime = 0f;
            nextSparkTime = config.resonanceSparkSpawnInterval;
        }

        /// <summary>
        /// Collects, expires and spawns pickups for this frame. <paramref name="playerFrom"/> and
        /// <paramref name="echoFrom"/> are positions at the start of the frame, for swept collection.
        /// </summary>
        public void Tick(float runTime, Vector2 playerFrom, Vector2 echoFrom)
        {
            Vector2 playerTo = player.Position;
            float playerReach = player.Radius + config.energyCellRadius;
            foreach (Collectible cell in cells)
            {
                if (cell.IsActive && CollisionMath.SegmentWithin(playerFrom, playerTo, cell.Position, playerReach)
                    && cell.TryCollect())
                {
                    Collected?.Invoke(cell, false);
                }
            }

            bool echoActive = echo.Phase == EchoPhase.Active;
            Vector2 echoTo = echo.Position;
            float echoReach = player.Radius + config.resonanceSparkRadius;
            float sparkLifetime = config.echoDelay + 1f;
            foreach (Collectible spark in sparks)
            {
                if (!spark.IsActive)
                {
                    continue;
                }

                if (echoActive && CollisionMath.SegmentWithin(echoFrom, echoTo, spark.Position, echoReach))
                {
                    if (spark.TryCollect())
                    {
                        Collected?.Invoke(spark, true);
                    }
                }
                else if (runTime - spark.SpawnTime > sparkLifetime)
                {
                    // Safety net only: a spark sits on the echo's future path, so the echo should always reach it.
                    spark.Despawn();
                }
            }

            if (runTime >= nextCellTime && TrySpawnEnergyCell(runTime))
            {
                nextCellTime = runTime + config.energyCellSpawnInterval;
            }

            if (runTime >= nextSparkTime && TrySpawnResonanceSpark(runTime))
            {
                nextSparkTime = runTime + config.resonanceSparkSpawnInterval;
            }

            Animate(cells, runTime);
            Animate(sparks, runTime);
        }

        private static void Animate(Collectible[] pool, float runTime)
        {
            foreach (Collectible c in pool)
            {
                if (c.IsActive)
                {
                    c.Animate(runTime);
                }
            }
        }

        /// <summary>Places a pickup at an exact position without validation. Used by spawning and by tests.</summary>
        public Collectible SpawnAt(CollectibleType type, Vector2 position, float runTime)
        {
            Collectible free = FindFree(type == CollectibleType.EnergyCell ? cells : sparks);
            if (free == null)
            {
                return null;
            }

            free.Spawn(position, runTime);
            Spawned?.Invoke(free);
            return free;
        }

        private bool TrySpawnEnergyCell(float runTime)
        {
            if (FindFree(cells) == null)
            {
                return false;
            }

            Rect b = arena.Bounds;
            float inset = config.energyCellRadius + config.pickupWallMargin;
            if (b.width <= 2f * inset || b.height <= 2f * inset)
            {
                return false;
            }

            for (int i = 0; i < SpawnAttempts; i++)
            {
                var candidate = new Vector2(
                    Mathf.Lerp(b.xMin + inset, b.xMax - inset, (float)rng.NextDouble()),
                    Mathf.Lerp(b.yMin + inset, b.yMax - inset, (float)rng.NextDouble()));
                if (IsClear(candidate, config.cellMinDistanceFromPlayer, config.cellMinDistanceFromEcho))
                {
                    SpawnAt(CollectibleType.EnergyCell, candidate, runTime);
                    return true;
                }
            }

            return false;
        }

        private bool TrySpawnResonanceSpark(float runTime)
        {
            if (FindFree(sparks) == null || history.Count < 2)
            {
                return false;
            }

            // Path time window: the player left the spot at least sparkMinPathAge ago, and the echo
            // (which replays time t at t + echoDelay) reaches it no sooner than sparkMinLeadTime from now.
            float earliest = Mathf.Max(history.OldestTime, runTime - config.echoDelay + config.sparkMinLeadTime);
            float latest = runTime - config.sparkMinPathAge;
            if (latest < earliest)
            {
                return false;
            }

            Rect b = arena.Bounds;
            for (int i = 0; i < SpawnAttempts; i++)
            {
                float pathTime = Mathf.Lerp(earliest, latest, (float)rng.NextDouble());
                if (!history.TrySample(pathTime, out Vector2 candidate) || !b.Contains(candidate))
                {
                    continue;
                }

                if (IsClear(candidate, config.sparkMinDistanceFromPlayer, config.sparkMinDistanceFromEcho))
                {
                    SpawnAt(CollectibleType.ResonanceSpark, candidate, runTime);
                    return true;
                }
            }

            return false;
        }

        private bool IsClear(Vector2 candidate, float minFromPlayer, float minFromEcho)
        {
            if ((candidate - player.Position).sqrMagnitude < minFromPlayer * minFromPlayer)
            {
                return false;
            }

            if (echo.Phase != EchoPhase.Hidden && (candidate - echo.Position).sqrMagnitude < minFromEcho * minFromEcho)
            {
                return false;
            }

            float minBetween = config.minDistanceBetweenPickups;
            return IsAwayFrom(cells, candidate, minBetween) && IsAwayFrom(sparks, candidate, minBetween);
        }

        private static bool IsAwayFrom(Collectible[] pool, Vector2 candidate, float minDistance)
        {
            foreach (Collectible c in pool)
            {
                if (c.IsActive && (c.Position - candidate).sqrMagnitude < minDistance * minDistance)
                {
                    return false;
                }
            }

            return true;
        }

        private static Collectible FindFree(Collectible[] pool)
        {
            foreach (Collectible c in pool)
            {
                if (!c.IsActive)
                {
                    return c;
                }
            }

            return null;
        }

        private Collectible[] CreatePool(Collectible prefab, int size)
        {
            var pool = new Collectible[Mathf.Max(0, size)];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = Instantiate(prefab, transform);
                pool[i].name = prefab.name + " " + i;
                pool[i].Despawn();
            }

            return pool;
        }
    }
}
