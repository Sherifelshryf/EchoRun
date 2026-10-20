using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoRun.Tests
{
    /// <summary>Phase 4: pickups, echo collision, game over and restart, in the real scene.</summary>
    public class PickupAndCollisionTests : GameInputTestFixture
    {
        private GameManager game;
        private Camera cam;
        private Mouse mouse;
        private readonly List<(Collectible pickup, bool byEcho, float time)> collected = new List<(Collectible, bool, float)>();
        private readonly List<(Collectible pickup, float time)> spawned = new List<(Collectible, float)>();

        private IEnumerator LoadGame()
        {
            mouse = InputSystem.AddDevice<Mouse>();
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
            // Random power-up orbs would make these tests non-deterministic; PowerUpTests covers them.
            game.PowerUpsEnabled = false;
            cam = Camera.main;
            Assert.IsTrue(game != null && game.enabled);
            collected.Clear();
            spawned.Clear();
            game.Collectibles.Collected += (c, byEcho) => collected.Add((c, byEcho, game.ElapsedTime));
            game.Collectibles.Spawned += c => spawned.Add((c, game.ElapsedTime));
        }

        private void PointAt(Vector2 world)
        {
            Move(mouse.position, (Vector2)cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f)));
        }

        private static IEnumerator WaitUntilOrFail(Func<bool> condition, float timeoutSeconds, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > timeoutSeconds)
                {
                    Assert.Fail("Timed out waiting for " + what);
                }

                yield return null;
            }
        }

        /// <summary>Places a pickup, freeing a pool slot first if the automatic spawner has used them all.</summary>
        private Collectible ForceSpawn(CollectibleType type, Vector2 position)
        {
            CollectibleSpawner spawner = game.Collectibles;
            Collectible c = spawner.SpawnAt(type, position, game.ElapsedTime);
            if (c == null)
            {
                IReadOnlyList<Collectible> pool = type == CollectibleType.EnergyCell ? spawner.EnergyCells : spawner.ResonanceSparks;
                foreach (Collectible p in pool)
                {
                    if (p.IsActive)
                    {
                        p.Despawn();
                        break;
                    }
                }

                c = spawner.SpawnAt(type, position, game.ElapsedTime);
            }

            Assert.IsNotNull(c);
            return c;
        }

        /// <summary>Collections of this pooled object from event index <paramref name="since"/> on (earlier uses of the
        /// same pooled object don't count).</summary>
        private int CollectedCount(Collectible pickup, int since = 0)
        {
            int n = 0;
            for (int i = since; i < collected.Count; i++)
            {
                if (collected[i].pickup == pickup)
                {
                    n++;
                }
            }

            return n;
        }

        private int ExpectedScore()
        {
            int total = 0;
            foreach ((Collectible c, bool _, float _) in collected)
            {
                total += game.Collectibles.ScoreFor(c.Type);
            }

            return total;
        }

        private int ActivePickups()
        {
            int n = 0;
            foreach (Collectible c in game.Collectibles.EnergyCells)
            {
                n += c.IsActive ? 1 : 0;
            }

            foreach (Collectible c in game.Collectibles.ResonanceSparks)
            {
                n += c.IsActive ? 1 : 0;
            }

            return n;
        }

        [UnityTest]
        public IEnumerator EnergyCellPaysOnceToThePlayer()
        {
            yield return LoadGame();
            game.StartRun();
            yield return null;

            Collectible cell = ForceSpawn(CollectibleType.EnergyCell, game.Player.Position + new Vector2(0.2f, 0f));
            yield return null;
            Assert.IsFalse(cell.IsActive);
            Assert.AreEqual(1, CollectedCount(cell));
            Assert.IsFalse(collected[collected.Count - 1].byEcho);

            // Standing still: nothing else can be collected (automatic cells spawn away from the player).
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1, CollectedCount(cell));
            Assert.AreEqual(game.Collectibles.ScoreFor(CollectibleType.EnergyCell), game.Score);
        }

        [UnityTest]
        public IEnumerator PlayerCannotCollectResonanceSparks()
        {
            yield return LoadGame();
            game.StartRun();
            yield return null;

            Collectible spark = ForceSpawn(CollectibleType.ResonanceSpark, game.Player.Position);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(spark.IsActive, "the player must not collect a spark");
            Assert.AreEqual(0, CollectedCount(spark));
            Assert.AreEqual(0, game.Score);
        }

        [UnityTest]
        public IEnumerator EchoCollectsSparksOnceButNeverEnergyCells()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false;
            float delay = game.Config.echoDelay;
            Rect b = game.Arena.Bounds;
            Vector2 start = game.Player.Position;
            Vector2 far = new Vector2(b.center.x, b.yMax - 1f);

            game.StartRun();
            yield return new WaitForSeconds(0.5f);

            // Walk from the start to the top; the echo will repeat this walk 5 s later.
            PointAt(far);
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => (game.Player.Position - far).magnitude < 0.05f, 5f, "player to reach the top");
            Release(mouse.leftButton);

            // A spark at the start (where the echo emerges) and a cell midway along the echo's coming route.
            int since = collected.Count;
            Collectible spark = ForceSpawn(CollectibleType.ResonanceSpark, start);
            Collectible cell = ForceSpawn(CollectibleType.EnergyCell, Vector2.Lerp(start, far, 0.5f));

            yield return WaitUntilOrFail(() => game.ElapsedTime > delay + 2.5f, delay + 15f, "echo to replay the walk");
            Assert.AreEqual(EchoPhase.Active, game.Echo.Phase);
            Assert.Less((game.Echo.Position - far).magnitude, 0.1f, "echo should have replayed the walk to the top");

            Assert.AreEqual(1, CollectedCount(spark, since), "spark collected exactly once");
            Assert.IsTrue(collected.Exists(e => e.pickup == spark && e.byEcho), "spark collected by the echo");
            Assert.IsTrue(cell.IsActive, "the echo must not collect energy cells");
            Assert.AreEqual(0, CollectedCount(cell, since));
            Assert.AreEqual(ExpectedScore(), game.Score, "score equals exactly one payout per collection");
        }

        [UnityTest]
        public IEnumerator SpawnedPickupsFollowPlacementRules()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false;
            GameConfig c = game.Config;
            Rect b = game.Arena.Bounds;
            Vector2[] waypoints =
            {
                new Vector2(b.xMin + 1.2f, b.yMin + 1.5f),
                new Vector2(b.xMax - 1.2f, b.center.y - 1f),
                new Vector2(b.center.x, b.yMax - 1.2f),
                new Vector2(b.xMin + 1.5f, b.center.y + 1.5f),
            };

            var path = new List<Vector2>();
            int violations = 0;
            var problems = new List<string>();
            game.Collectibles.Spawned += pickup =>
            {
                if (pickup.Type == CollectibleType.PowerUp)
                {
                    return;
                }

                Vector2 p = pickup.Position;
                bool isCell = pickup.Type == CollectibleType.EnergyCell;
                float minPlayer = isCell ? c.cellMinDistanceFromPlayer : c.sparkMinDistanceFromPlayer;
                float minEcho = isCell ? c.cellMinDistanceFromEcho : c.sparkMinDistanceFromEcho;
                if ((p - game.Player.Position).magnitude < minPlayer - 1e-4f)
                {
                    problems.Add($"{pickup.Type} too close to player");
                }

                if (game.Echo.Phase != EchoPhase.Hidden && (p - game.Echo.Position).magnitude < minEcho - 1e-4f)
                {
                    problems.Add($"{pickup.Type} too close to echo");
                }

                if (isCell)
                {
                    float inset = c.energyCellRadius + c.pickupWallMargin - 1e-4f;
                    if (p.x < b.xMin + inset || p.x > b.xMax - inset || p.y < b.yMin + inset || p.y > b.yMax - inset)
                    {
                        problems.Add("cell too close to a wall");
                    }
                }
                else
                {
                    // Sparks must lie on the player's recorded path. The test samples once per frame and the orb
                    // can move ~0.7 units in a frame, so measure against the segments between samples.
                    bool onPath = path.Count == 1 && (path[0] - p).magnitude <= 0.15f;
                    for (int i = 1; i < path.Count && !onPath; i++)
                    {
                        onPath = CollisionMath.SegmentWithin(path[i - 1], path[i], p, 0.15f);
                    }

                    if (!onPath)
                    {
                        problems.Add($"spark at {p} is off the recorded path");
                    }
                }

                violations = problems.Count;
            };

            game.StartRun();
            path.Add(game.Player.Position);
            Press(mouse.leftButton);
            float started = Time.realtimeSinceStartup;
            while (game.ElapsedTime < 14f)
            {
                Assert.Less(Time.realtimeSinceStartup - started, 40f, "timed out");
                PointAt(waypoints[Mathf.FloorToInt(game.ElapsedTime / 1.3f) % waypoints.Length]);
                yield return null;
                path.Add(game.Player.Position);
            }

            Release(mouse.leftButton);
            Assert.AreEqual(0, violations, string.Join("; ", problems));

            int cells = spawned.FindAll(s => s.pickup.Type == CollectibleType.EnergyCell).Count;
            List<(Collectible pickup, float time)> sparkSpawns = spawned.FindAll(s => s.pickup.Type == CollectibleType.ResonanceSpark);
            Assert.Greater(cells, 0, "energy cells should spawn");
            Assert.Greater(sparkSpawns.Count, 0, "sparks should spawn once there is path history");

            // Every spark that had time to be reached was collected by the echo.
            foreach ((Collectible pickup, float time) s in sparkSpawns)
            {
                if (s.time < game.ElapsedTime - c.echoDelay)
                {
                    Assert.IsTrue(collected.Exists(e => e.pickup == s.pickup && e.byEcho && e.time >= s.time),
                        $"spark spawned at {s.time:0.00} was not collected by the echo");
                }
            }

            Assert.AreEqual(ExpectedScore(), game.Score);
        }

        [UnityTest]
        public IEnumerator EchoCollisionEndsTheRunExactlyOnceAndFreezesIt()
        {
            yield return LoadGame();
            float delay = game.Config.echoDelay;
            int stateChanges = 0;
            game.StateChanged += _ => stateChanges++;

            // Stand still: the echo emerges on top of the player after the delay.
            game.StartRun();
            stateChanges = 0;
            yield return WaitUntilOrFail(() =>
            {
                if (game.State == RunState.Playing && game.ElapsedTime < delay)
                {
                    Assert.AreNotEqual(EchoPhase.Active, game.Echo.Phase);
                }

                return game.State != RunState.Playing;
            }, delay + 10f, "game over");

            Assert.AreEqual(RunState.GameOver, game.State);
            Assert.AreEqual(1, stateChanges, "exactly one state change (Playing -> GameOver)");
            Assert.GreaterOrEqual(game.ElapsedTime, delay, "no collision while the echo is only incoming");
            Assert.Less(game.ElapsedTime, delay + 0.1f);
            Assert.IsNull(GameObject.Find("GameOverPanel"), "panel waits a moment so the impact is visible");
            yield return WaitUntilOrFail(() => GameObject.Find("GameOverPanel") != null, 3f, "game over panel");

            float time = game.ElapsedTime;
            int score = game.Score;
            int spawns = spawned.Count;
            Vector2 echoPos = game.Echo.Position;
            game.EndRun();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1, stateChanges, "repeated EndRun and continued contact add nothing");
            Assert.AreEqual(time, game.ElapsedTime, "timer stopped");
            Assert.AreEqual(score, game.Score, "score stopped");
            Assert.AreEqual(spawns, spawned.Count, "spawner stopped");
            Assert.AreEqual(echoPos, game.Echo.Position, "echo stopped");
        }

        [UnityTest]
        public IEnumerator RestartAndMenuResetEverythingRepeatedly()
        {
            yield return LoadGame();
            float delay = game.Config.echoDelay;
            game.StartRun();

            for (int run = 0; run < 2; run++)
            {
                yield return WaitUntilOrFail(() => GameObject.Find("RestartButton") != null, delay + 10f, "game over panel");

                Button restart = GameObject.Find("RestartButton").GetComponent<Button>();
                restart.onClick.Invoke();
                Assert.AreEqual(RunState.Playing, game.State, $"run {run}: restart");
                Assert.AreEqual(0f, game.ElapsedTime);
                Assert.AreEqual(0, game.Score);
                Assert.AreEqual(EchoPhase.Hidden, game.Echo.Phase);
                Assert.AreEqual(1, game.EchoHistory.Count);
                Assert.AreEqual(0, ActivePickups(), "no pickups carried over");
                Assert.IsNull(GameObject.Find("GameOverPanel"));
                yield return null;
            }

            yield return WaitUntilOrFail(() => GameObject.Find("MenuButton") != null, delay + 10f, "game over panel");
            GameObject.Find("MenuButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(RunState.Menu, game.State);
            Assert.AreEqual(0, ActivePickups());
            Assert.AreEqual(EchoPhase.Hidden, game.Echo.Phase);
            Assert.IsNotNull(GameObject.Find("MenuPanel"));
            Assert.IsNull(GameObject.Find("GameOverPanel"));
        }
    }
}
