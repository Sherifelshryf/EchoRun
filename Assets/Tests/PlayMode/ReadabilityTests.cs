using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoRun.Tests
{
    /// <summary>Route line, difficulty, echo cues and feedback popups in the real scene.</summary>
    public class ReadabilityTests : GameInputTestFixture
    {
        private GameManager game;
        private Camera cam;
        private Mouse mouse;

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
            game.EchoCollisionEnabled = false;
        }

        private void PointAt(Vector2 world)
        {
            Move(mouse.position, (Vector2)cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f)));
        }

        private Vector2 Waypoint(float t)
        {
            Rect b = game.Arena.Bounds;
            Vector2[] points =
            {
                new Vector2(b.xMin + 1.2f, b.yMin + 1.5f),
                new Vector2(b.xMax - 1.2f, b.center.y),
                new Vector2(b.center.x, b.yMax - 1.2f),
            };
            return points[Mathf.FloorToInt(t / 1.2f) % points.Length];
        }

        private IEnumerator RunUntil(float runTime, float timeoutSeconds = 20f)
        {
            float started = Time.realtimeSinceStartup;
            while (game.ElapsedTime < runTime)
            {
                Assert.Less(Time.realtimeSinceStartup - started, timeoutSeconds, "timed out");
                PointAt(Waypoint(game.ElapsedTime));
                yield return null;
            }
        }

        private static IEnumerator WaitUntilOrFail(Func<bool> condition, float timeoutSeconds, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup - start, timeoutSeconds, "timed out waiting for " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator EasyRouteRunsFromTheEchoToThePlayer()
        {
            yield return LoadGame();
            game.SetDifficulty(0);
            game.StartRun();
            Vector2 start = game.Player.Position;
            Press(mouse.leftButton);

            yield return RunUntil(2f);
            EchoRoute route = game.Route;
            Assert.GreaterOrEqual(route.PointCount, 2);
            Assert.Less((route.GetPoint(0) - start).magnitude, 0.02f, "before the echo appears, the route starts at the run start");
            float maxStep = game.Config.playerMaxSpeed * game.Config.echoSampleInterval + 0.02f;
            Assert.Less((route.GetPoint(route.PointCount - 1) - game.Player.Position).magnitude, maxStep, "route ends at the player");

            yield return RunUntil(game.Config.echoDelay + 1f);
            Assert.AreEqual(EchoPhase.Active, game.Echo.Phase);
            Assert.Less((route.GetPoint(0) - game.Echo.Position).magnitude, 0.01f, "the echo eats the route as it replays");
            Release(mouse.leftButton);
        }

        [UnityTest]
        public IEnumerator HardShowsOnlyOneSecondAheadOfTheEcho()
        {
            yield return LoadGame();
            int hard = game.Config.difficulties.Length - 1;
            game.SetDifficulty(hard);
            float visible = game.Difficulty.routeVisibleSeconds;
            game.StartRun();
            Press(mouse.leftButton);

            game.SetDifficulty(0);
            Assert.AreEqual(hard, game.DifficultyIndex, "difficulty can't change mid-run");

            yield return RunUntil(2f);
            Assert.AreEqual(0, game.Route.PointCount, "nothing drawn while the route is far from the echo");

            yield return RunUntil(game.Config.echoDelay + 1.5f);
            Assert.AreEqual(visible, game.Route.VisibleEnd - game.Route.VisibleStart, 0.01f);
            Assert.Less((game.Route.GetPoint(0) - game.Echo.Position).magnitude, 0.01f);
            Vector2 tail = game.Route.GetPoint(game.Route.PointCount - 1);
            Assert.Greater((tail - game.Player.Position).magnitude, 0.5f, "the route near the player is hidden on Hard");
            Release(mouse.leftButton);
        }

        [UnityTest]
        public IEnumerator MenuDifficultyButtonsSelectAndPersist()
        {
            yield return LoadGame();
            DifficultySetting normal = game.Config.difficulties[1];
            GameObject.Find("Difficulty " + normal.name).GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, game.DifficultyIndex);
            Assert.AreEqual(normal.description, GameObject.Find("DifficultyHint").GetComponent<Text>().text);

            game.StartRun();
            yield return null;
            game.ReturnToMenu();
            Assert.AreEqual(1, game.DifficultyIndex, "selection persists across runs");
        }

        [UnityTest]
        public IEnumerator EchoCountdownWarningAndLabelAppearOnTime()
        {
            yield return LoadGame();
            float delay = game.Config.echoDelay;
            game.StartRun();
            Press(mouse.leftButton);

            yield return RunUntil(delay - 2.9f);
            Text banner = GameObject.Find("EchoBanner").GetComponent<Text>();
            StringAssert.EndsWith("3", banner.text);

            yield return RunUntil(delay - 0.5f);
            StringAssert.EndsWith("1", banner.text);
            Assert.IsNull(GameObject.Find("EchoLabel"), "no label before the echo appears");

            yield return RunUntil(delay + 0.2f);
            Assert.AreEqual("AVOID YOUR ECHO", banner.text);
            Assert.IsNotNull(GameObject.Find("EchoLabel"), "label names the echo when it appears");

            yield return RunUntil(delay + 4f);
            Assert.IsNull(GameObject.Find("EchoBanner"));
            Assert.IsNull(GameObject.Find("EchoLabel"));
            Release(mouse.leftButton);
        }

        [UnityTest]
        public IEnumerator CollectingShowsScorePopups()
        {
            yield return LoadGame();
            game.StartRun();
            Vector2 start = game.Player.Position;
            yield return null;

            Collectible cell = game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position + new Vector2(0.2f, 0f), game.ElapsedTime);
            if (cell == null)
            {
                game.Collectibles.EnergyCells[0].Despawn();
                cell = game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position + new Vector2(0.2f, 0f), game.ElapsedTime);
            }

            yield return null;
            yield return null;
            Assert.IsTrue(game.Feedback.IsShowingPopup("+" + game.Config.energyCellScore));

            // Walk away, then drop a spark where the run started: the echo will pass through it.
            Press(mouse.leftButton);
            PointAt(new Vector2(start.x, game.Arena.Bounds.yMax - 1f));
            yield return new WaitForSeconds(1.2f);
            Release(mouse.leftButton);
            game.Collectibles.SpawnAt(CollectibleType.ResonanceSpark, start, game.ElapsedTime);

            bool echoCollected = false;
            game.Collectibles.Collected += (c, byEcho) => echoCollected |= byEcho;
            yield return WaitUntilOrFail(() => echoCollected, game.Config.echoDelay + 10f, "echo to collect the spark");
            yield return null;
            Assert.IsTrue(game.Feedback.IsShowingPopup("ECHO +" + game.Config.resonanceSparkScore));
        }
    }
}
