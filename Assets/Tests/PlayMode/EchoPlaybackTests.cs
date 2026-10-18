using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EchoRun.Tests
{
    /// <summary>
    /// Runs the real scene with the configured 5 s delay, steering the player with a virtual mouse,
    /// and checks the echo against the player's own positions logged by the test.
    /// </summary>
    public class EchoPlaybackTests : GameInputTestFixture
    {
        private GameManager game;
        private Camera cam;
        private Mouse mouse;

        private readonly List<float> loggedTimes = new List<float>();
        private readonly List<Vector2> loggedPositions = new List<Vector2>();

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

            // These tests check playback only; collisions are covered by EchoCollisionTests.
            game.EchoCollisionEnabled = false;
        }

        private static void FailIfTimedOut(float startRealtime, float limitSeconds)
        {
            if (Time.realtimeSinceStartup - startRealtime > limitSeconds)
            {
                Assert.Fail($"Timed out after {limitSeconds} s");
            }
        }

        private void PointAt(Vector2 world)
        {
            Move(mouse.position, (Vector2)cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f)));
        }

        private void Log()
        {
            loggedTimes.Add(game.ElapsedTime);
            loggedPositions.Add(game.Player.Position);
        }

        /// <summary>Player position at a run time, from the test's own per-frame log.</summary>
        private Vector2 LoggedPositionAt(float time)
        {
            if (time <= loggedTimes[0])
            {
                return loggedPositions[0];
            }

            for (int i = 1; i < loggedTimes.Count; i++)
            {
                if (loggedTimes[i] >= time)
                {
                    float u = (time - loggedTimes[i - 1]) / (loggedTimes[i] - loggedTimes[i - 1]);
                    return Vector2.Lerp(loggedPositions[i - 1], loggedPositions[i], u);
                }
            }

            return loggedPositions[loggedPositions.Count - 1];
        }

        [UnityTest]
        public IEnumerator EchoPhasesFollowTheConfiguredDelay()
        {
            yield return LoadGame();
            float delay = game.Config.echoDelay;
            float cueStart = delay - Mathf.Min(game.Config.echoCueDuration, delay);
            Assert.AreEqual(EchoPhase.Hidden, game.Echo.Phase, "hidden in the menu");

            game.StartRun();
            float started = Time.realtimeSinceStartup;
            while (game.ElapsedTime < delay + 0.2f)
            {
                FailIfTimedOut(started, delay + 10f);
                yield return null;
                float t = game.ElapsedTime;
                EchoPhase expected = t >= delay ? EchoPhase.Active : t >= cueStart ? EchoPhase.Incoming : EchoPhase.Hidden;
                Assert.AreEqual(expected, game.Echo.Phase, $"at run time {t:0.000}");
                Assert.AreEqual(t >= delay, game.Echo.IsDangerous);
            }
        }

        [UnityTest]
        public IEnumerator EchoRetracesThePlayerPathWithoutTeleporting()
        {
            yield return LoadGame();
            Rect b = game.Arena.Bounds;
            Vector2[] waypoints =
            {
                new Vector2(b.xMin + 1f, b.yMin + 1.5f),
                new Vector2(b.xMax - 1f, b.center.y),
                new Vector2(b.center.x, b.yMax - 1f),
                new Vector2(b.xMin + 1.5f, b.center.y + 1f),
            };

            game.StartRun();
            Log();
            Press(mouse.leftButton);
            float delay = game.Config.echoDelay;
            float maxSpeed = game.Config.playerMaxSpeed;
            float maxError = 0f;
            int activeFrames = 0;
            Vector2 previousEcho = default;
            bool hadPrevious = false;

            float started = Time.realtimeSinceStartup;
            while (game.ElapsedTime < delay + 4f)
            {
                FailIfTimedOut(started, delay + 15f);
                // Change direction every second so the path has corners.
                PointAt(waypoints[Mathf.FloorToInt(game.ElapsedTime) % waypoints.Length]);
                yield return null;
                Log();

                if (game.Echo.Phase != EchoPhase.Active)
                {
                    continue;
                }

                activeFrames++;
                Vector2 echo = game.Echo.Position;
                Vector2 expected = LoggedPositionAt(game.ElapsedTime - delay);
                maxError = Mathf.Max(maxError, (echo - expected).magnitude);

                if (hadPrevious)
                {
                    // The echo can never move faster than the player could (plus slack for uneven frames).
                    float step = (echo - previousEcho).magnitude;
                    Assert.LessOrEqual(step, maxSpeed * Time.deltaTime * 1.5f + 0.02f, "echo teleported");
                }

                previousEcho = echo;
                hadPrevious = true;
            }

            Release(mouse.leftButton);
            Assert.Greater(activeFrames, 10);
            // Samples are up to one interval apart; at a sharp turn the straight line between two samples
            // can be up to half the distance travelled in that interval away from the frame-by-frame path.
            float bound = maxSpeed * game.Config.echoSampleInterval * 0.5f + 0.02f;
            Assert.Less(maxError, bound, "echo drifted from the recorded path");
            Debug.Log($"[EchoPlaybackTests] max echo error {maxError:0.0000} (bound {bound:0.0000}) over {activeFrames} frames");
        }

        [UnityTest]
        public IEnumerator RestartClearsHistoryAndEchoEmergesAtNewStart()
        {
            yield return LoadGame();
            float delay = game.Config.echoDelay;
            Rect b = game.Arena.Bounds;

            // First run: wander to the top so the old path is far from the start position.
            game.StartRun();
            PointAt(new Vector2(b.center.x, b.yMax - 1f));
            Press(mouse.leftButton);
            float started = Time.realtimeSinceStartup;
            while (game.ElapsedTime < delay + 0.5f)
            {
                FailIfTimedOut(started, delay + 10f);
                yield return null;
            }

            Release(mouse.leftButton);
            Assert.AreEqual(EchoPhase.Active, game.Echo.Phase);
            game.EndRun();

            // Second run: stand still at the start position.
            game.StartRun();
            Vector2 start = game.Player.Position;
            Assert.AreEqual(EchoPhase.Hidden, game.Echo.Phase, "echo hidden after restart");
            Assert.AreEqual(1, game.EchoHistory.Count, "history cleared except the new start sample");

            started = Time.realtimeSinceStartup;
            while (game.Echo.Phase != EchoPhase.Active)
            {
                FailIfTimedOut(started, delay + 10f);
                yield return null;
            }

            Assert.Less((game.Echo.Position - start).magnitude, 0.01f, "echo must emerge at this run's start, not the old path");
        }
    }
}
