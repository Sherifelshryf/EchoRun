using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Owns the pickup pools: where and when energy cells, Resonance sparks and power-up orbs appear, and who can
    /// collect them. Energy cells: the player (and the echo during Echo Ally). Resonance sparks: the active echo
    /// only, placed on the player's recorded path so the echo is guaranteed to reach them. Power-up orbs: the
    /// player only, rarer on harder difficulties. Ticked by GameManager while a run is playing.
    /// </summary>
    public class CollectibleSpawner : MonoBehaviour
    {
        private const int SpawnAttempts = 16;
        private const int PowerUpOrbPoolSize = 2;

        [SerializeField] private Collectible energyCellPrefab;
        [SerializeField] private Collectible resonanceSparkPrefab;
        [SerializeField] private Collectible powerUpOrbPrefab;

        private GameConfig config;
        private Arena arena;
        private EchoRecorder history;
        private PlayerController player;
        private EchoPlayback echo;
        private PowerUpState powerUps;
        private Collectible[] cells = Array.Empty<Collectible>();
        private Collectible[] sparks = Array.Empty<Collectible>();
        private Collectible[] orbs = Array.Empty<Collectible>();
        private System.Random rng = new System.Random(0);
        private float nextCellTime;
        private float nextSparkTime;
        private float nextOrbTime;
        private float rarity = 1f;

        public IReadOnlyList<Collectible> EnergyCells => cells;

        /// <summary>When off (Swarm), nothing spawns by itself; pickups are still collected and animated.</summary>
        public bool AutoSpawn { get; set; } = true;
        public IReadOnlyList<Collectible> ResonanceSparks => sparks;
        public IReadOnlyList<Collectible> PowerUpOrbs => orbs;

        /// <summary>Raised when a pickup appears.</summary>
        public event Action<Collectible> Spawned;

        /// <summary>Raised once per collected pickup; the flag is true when the echo collected it.</summary>
        public event Action<Collectible, bool> Collected;

        public void Initialize(GameConfig gameConfig, Arena gameArena, EchoRecorder echoHistory, PlayerController playerController,
            EchoPlayback echoPlayback, PowerUpState powerUpState)
        {
            config = gameConfig;
            arena = gameArena;
            history = echoHistory;
            player = playerController;
            echo = echoPlayback;
            powerUps = powerUpState;
            cells = CreatePool(energyCellPrefab, config.maxEnergyCells);
            sparks = CreatePool(resonanceSparkPrefab, config.maxResonanceSparks);
            orbs = CreatePool(powerUpOrbPrefab, PowerUpOrbPoolSize);
        }

        public float RadiusOf(CollectibleType type)
        {
            switch (type)
            {
                case CollectibleType.EnergyCell:
                    return config.energyCellRadius;
                case CollectibleType.ResonanceSpark:
                    return config.resonanceSparkRadius;
                default:
                    return config.powerUpOrbRadius;
            }
        }

        /// <summary>Base points (before any multiplier). Power-up orbs give their effect instead of points.</summary>
        public int ScoreFor(CollectibleType type)
        {
            switch (type)
            {
                case CollectibleType.EnergyCell:
                    return config.energyCellScore;
                case CollectibleType.ResonanceSpark:
                    return config.resonanceSparkScore;
                default:
                    return 0;
            }
        }

        /// <summary>Hides every pickup and restarts spawn timing with a new random sequence.</summary>
        /// <param name="powerUpRarity">Difficulty multiplier for the power-up orb interval (higher = rarer).</param>
        public void ResetSpawner(int seed, float powerUpRarity)
        {
            DespawnAll(cells);
            DespawnAll(sparks);
            DespawnAll(orbs);
            rng = new System.Random(seed);
            rarity = Mathf.Max(0.1f, powerUpRarity);
            nextCellTime = 0f;
            nextSparkTime = config.resonanceSparkSpawnInterval;
            nextOrbTime = config.powerUpOrbInterval * rarity * 0.6f;
        }

        /// <summary>
        /// Moves, collects, expires and spawns pickups for this frame. <paramref name="playerFrom"/> and
        /// <paramref name="echoFrom"/> are positions at the start of the frame, for swept collection.
        /// </summary>
        public void Tick(float runTime, float deltaTime, Vector2 playerFrom, Vector2 echoFrom)
        {
            Vector2 playerTo = player.Position;
            bool echoActive = echo.Phase == EchoPhase.Active;
            Vector2 echoTo = echo.Position;

            if (powerUps.IsActive(PowerUpType.Magnet))
            {
                PullCells(playerTo, deltaTime);
            }

            CollectCells(playerFrom, playerTo, echoActive && powerUps.IsActive(PowerUpType.EchoAlly), echoFrom, echoTo);
            CollectSparks(runTime, echoActive, echoFrom, echoTo);
            CollectOrbs(runTime, playerFrom, playerTo);

            if (!AutoSpawn)
            {
                Animate(cells, runTime);
                Animate(orbs, runTime);
                return;
            }

            if (runTime >= nextCellTime && TrySpawnEnergyCell(runTime))
            {
                nextCellTime = runTime + config.energyCellSpawnInterval;
            }

            if (runTime >= nextSparkTime && TrySpawnResonanceSpark(runTime))
            {
                nextSparkTime = runTime + config.resonanceSparkSpawnInterval;
            }

            if (runTime >= nextOrbTime && TrySpawnPowerUpOrb(runTime))
            {
                // +/-20% jitter so orbs don't feel metronomic.
                float jitter = 0.8f + 0.4f * (float)rng.NextDouble();
                nextOrbTime = runTime + config.powerUpOrbInterval * rarity * jitter;
            }

            Animate(cells, runTime);
            Animate(sparks, runTime);
            Animate(orbs, runTime);
        }

        /// <summary>Places a pickup at an exact position without validation. Used by spawning and by tests.</summary>
        public Collectible SpawnAt(CollectibleType type, Vector2 position, float runTime)
        {
            Collectible free = FindFree(PoolFor(type));
            if (free == null)
            {
                return null;
            }

            free.Spawn(position, runTime);
            Spawned?.Invoke(free);
            return free;
        }

        /// <summary>Places a power-up orb at an exact position without validation. Used by spawning and by tests.</summary>
        public Collectible SpawnPowerUpAt(PowerUpType powerUp, Vector2 position, float runTime)
        {
            Collectible free = FindFree(orbs);
            if (free == null)
            {
                return null;
            }

            free.Spawn(position, runTime, runTime + config.powerUpOrbLifetime, powerUp);
            free.SetTint(config.GetPowerUp(powerUp).color);
            Spawned?.Invoke(free);
            return free;
        }

        private void PullCells(Vector2 playerPosition, float deltaTime)
        {
            float radiusSq = config.magnetRadius * config.magnetRadius;
            foreach (Collectible cell in cells)
            {
                if (cell.IsActive && (cell.Position - playerPosition).sqrMagnitude < radiusSq)
                {
                    cell.MoveTowards(playerPosition, config.magnetSpeed * deltaTime);
                }
            }
        }

        private void CollectCells(Vector2 playerFrom, Vector2 playerTo, bool echoCollects, Vector2 echoFrom, Vector2 echoTo)
        {
            float reach = player.Radius + config.energyCellRadius;
            foreach (Collectible cell in cells)
            {
                if (!cell.IsActive)
                {
                    continue;
                }

                if (CollisionMath.SegmentWithin(playerFrom, playerTo, cell.Position, reach))
                {
                    if (cell.TryCollect())
                    {
                        Collected?.Invoke(cell, false);
                    }
                }
                else if (echoCollects && CollisionMath.SegmentWithin(echoFrom, echoTo, cell.Position, reach) && cell.TryCollect())
                {
                    Collected?.Invoke(cell, true);
                }
            }
        }

        private void CollectSparks(float runTime, bool echoActive, Vector2 echoFrom, Vector2 echoTo)
        {
            float reach = player.Radius + config.resonanceSparkRadius;
            // Safety net only: a spark sits on the echo's future path, so the echo should always reach it.
            float lifetime = config.echoDelay + config.maxEchoExtraLag + 1f;
            foreach (Collectible spark in sparks)
            {
                if (!spark.IsActive)
                {
                    continue;
                }

                if (echoActive && CollisionMath.SegmentWithin(echoFrom, echoTo, spark.Position, reach))
                {
                    if (spark.TryCollect())
                    {
                        Collected?.Invoke(spark, true);
                    }
                }
                else if (runTime - spark.SpawnTime > lifetime)
                {
                    spark.Despawn();
                }
            }
        }

        private void CollectOrbs(float runTime, Vector2 playerFrom, Vector2 playerTo)
        {
            float reach = player.Radius + config.powerUpOrbRadius;
            foreach (Collectible orb in orbs)
            {
                if (!orb.IsActive)
                {
                    continue;
                }

                if (CollisionMath.SegmentWithin(playerFrom, playerTo, orb.Position, reach))
                {
                    if (orb.TryCollect())
                    {
                        Collected?.Invoke(orb, false);
                    }
                }
                else if (runTime >= orb.ExpiresAt)
                {
                    orb.Despawn();
                }
            }
        }

        private bool TrySpawnEnergyCell(float runTime)
        {
            if (FindFree(cells) == null)
            {
                return false;
            }

            if (TryFindArenaSpot(config.energyCellRadius, config.cellMinDistanceFromPlayer, config.cellMinDistanceFromEcho, out Vector2 spot))
            {
                SpawnAt(CollectibleType.EnergyCell, spot, runTime);
                return true;
            }

            return false;
        }

        private bool TrySpawnPowerUpOrb(float runTime)
        {
            if (FindFree(orbs) == null || !powerUps.TryPickTimed(rng, out PowerUpType type))
            {
                return false;
            }

            if (TryFindArenaSpot(config.powerUpOrbRadius, config.cellMinDistanceFromPlayer, config.cellMinDistanceFromEcho, out Vector2 spot))
            {
                SpawnPowerUpAt(type, spot, runTime);
                return true;
            }

            return false;
        }

        private bool TrySpawnResonanceSpark(float runTime)
        {
            if (FindFree(sparks) == null || history.Count < 2)
            {
                return false;
            }

            // Path time window: the player left the spot at least sparkMinPathAge ago, and the echo (which is
            // replaying path time echo.PlaybackTime) reaches it no sooner than sparkMinLeadTime from now.
            float earliest = Mathf.Max(history.OldestTime, echo.PlaybackTime + config.sparkMinLeadTime);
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

        private bool TryFindArenaSpot(float radius, float minFromPlayer, float minFromEcho, out Vector2 spot)
        {
            spot = default;
            Rect b = arena.Bounds;
            float inset = radius + config.pickupWallMargin;
            if (b.width <= 2f * inset || b.height <= 2f * inset)
            {
                return false;
            }

            for (int i = 0; i < SpawnAttempts; i++)
            {
                var candidate = new Vector2(
                    Mathf.Lerp(b.xMin + inset, b.xMax - inset, (float)rng.NextDouble()),
                    Mathf.Lerp(b.yMin + inset, b.yMax - inset, (float)rng.NextDouble()));
                if (IsClear(candidate, minFromPlayer, minFromEcho))
                {
                    spot = candidate;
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
            return IsAwayFrom(cells, candidate, minBetween) && IsAwayFrom(sparks, candidate, minBetween)
                && IsAwayFrom(orbs, candidate, minBetween);
        }

        private Collectible[] PoolFor(CollectibleType type)
        {
            switch (type)
            {
                case CollectibleType.EnergyCell:
                    return cells;
                case CollectibleType.ResonanceSpark:
                    return sparks;
                default:
                    return orbs;
            }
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

        private static void DespawnAll(Collectible[] pool)
        {
            foreach (Collectible c in pool)
            {
                c.Despawn();
            }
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
