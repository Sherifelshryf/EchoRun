using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace EchoRun.Tests
{
    /// <summary>
    /// Loads Game.unity in Play Mode. The Test Framework fails a test on any logged error,
    /// so these also cover "the scene opens without errors".
    /// </summary>
    public class GameSceneSmokeTests
    {
        private GameManager game;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
            // Random power-up orbs would make these tests non-deterministic; PowerUpTests covers them.
            game.PowerUpsEnabled = false;
        }

        [Test]
        public void SceneInitialisesInMenuState()
        {
            Assert.IsNotNull(game, "GameManager missing from scene");
            Assert.IsTrue(game.enabled, "GameManager disabled itself (missing references)");
            Assert.AreEqual(RunState.Menu, game.State);
            Assert.Greater(game.Arena.Bounds.width, 0f);
            Assert.Greater(game.Arena.Bounds.height, 0f);
            Assert.IsNotNull(GameObject.Find("MenuPanel"), "Menu should be visible");
            Assert.IsNull(GameObject.Find("HUD"), "HUD should be hidden in the menu");
        }

        [UnityTest]
        public IEnumerator PlayButtonStartsRunAndTimerAdvances()
        {
            GameObject.Find("PlayButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(RunState.Playing, game.State);
            Assert.IsNull(GameObject.Find("MenuPanel"), "Menu should hide when playing");
            Assert.IsNotNull(GameObject.Find("HUD"), "HUD should show when playing");

            float before = game.ElapsedTime;
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(game.ElapsedTime, before);
        }

        [UnityTest]
        public IEnumerator EndRunOnlyOnceAndRestartResets()
        {
            game.StartRun();
            yield return new WaitForSeconds(0.1f);

            int changes = 0;
            game.StateChanged += _ => changes++;
            game.EndRun();
            game.EndRun();
            Assert.AreEqual(RunState.GameOver, game.State);
            Assert.AreEqual(1, changes, "EndRun must only take effect once");

            float frozen = game.ElapsedTime;
            yield return null;
            Assert.AreEqual(frozen, game.ElapsedTime, "Timer must stop after game over");

            game.StartRun();
            Assert.AreEqual(RunState.Playing, game.State);
            Assert.AreEqual(0f, game.ElapsedTime);
            Assert.AreEqual(0, game.Score);
        }
    }
}
