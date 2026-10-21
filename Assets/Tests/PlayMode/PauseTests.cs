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
    /// <summary>Pause button, pause menu, the countdown after Resume, and automatic pausing.</summary>
    public class PauseTests : GameInputTestFixture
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
            cam = Camera.main;
            Assert.IsTrue(game != null && game.enabled);
            game.PowerUpsEnabled = false;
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

        private static IEnumerator WaitRealSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        // GameObject.Find with a hierarchy path also returns inactive objects, so check visibility explicitly.
        private static bool IsShown(string path)
        {
            GameObject go = GameObject.Find(path);
            return go != null && go.activeInHierarchy;
        }

        private static Button FindButton(string path)
        {
            Assert.IsTrue(IsShown(path), path + " should be visible");
            return GameObject.Find(path).GetComponent<Button>();
        }

        /// <summary>Clicks a UI button through the real input path (press and release over it).</summary>
        private IEnumerator Click(Button button)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
            Move(mouse.position, screen);
            yield return null;
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsPressHeld, 1f, "press to be observed");
            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release to be observed");
            yield return null;
        }

        // Press, let the game see it, then release (a press and release inside one frame may not register).
        private IEnumerator Tap(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Press(key);
            yield return WaitUntilOrFail(() => key.isPressed, 1f, "key press to be observed");
            yield return null;
            Release(key);
            yield return WaitUntilOrFail(() => !key.isPressed, 1f, "key release to be observed");
        }

        private Vector2 ScreenPointFor(Vector2 world)
        {
            return cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
        }

        [UnityTest]
        public IEnumerator PauseButtonFreezesTheRunAndResumeCountsDownBeforePlayContinues()
        {
            yield return LoadGame();
            game.StartRun();
            yield return WaitUntilOrFail(() => game.ElapsedTime > 1f, 3f, "the run to get going");
            Vector2 playerBefore = game.Player.Position;

            yield return Click(FindButton("UI/SafeArea/HUD/PauseButton"));
            Assert.AreEqual(RunState.Paused, game.State);
            Assert.AreEqual(0f, Time.timeScale, "scaled time stops while paused");
            Assert.AreEqual(playerBefore, game.Player.Position, "tapping pause must not steer");
            Assert.IsFalse(IsShown("UI/SafeArea/HUD/PauseButton"), "pause button hidden while the menu is open");
            Assert.IsTrue(IsShown("UI/SafeArea/PausePanel"), "pause menu shown");

            float frozenTime = game.ElapsedTime;
            Vector2 echoBefore = game.Echo.Position;
            yield return WaitRealSeconds(0.5f);
            Assert.AreEqual(frozenTime, game.ElapsedTime, "run clock frozen while paused");
            Assert.AreEqual(echoBefore, game.Echo.Position);

            // Resume: the menu closes, a 3-2-1 shows, and the run stays frozen until it reaches zero.
            float resumedAt = Time.realtimeSinceStartup;
            yield return Click(FindButton("UI/SafeArea/PausePanel/ResumeButton"));
            Assert.AreEqual(RunState.Resuming, game.State);
            Assert.IsFalse(IsShown("UI/SafeArea/PausePanel"), "pause menu closed");
            Assert.IsTrue(IsShown("UI/SafeArea/ResumeCountdown"), "countdown shown");
            GameObject countdown = GameObject.Find("UI/SafeArea/ResumeCountdown");
            Assert.AreEqual("3", countdown.GetComponent<Text>().text);

            yield return WaitUntilOrFail(() => game.ResumeCountdownRemaining <= 1.9f, 3f, "the countdown to reach 2");
            Assert.AreEqual("2", countdown.GetComponent<Text>().text);
            Assert.AreEqual(frozenTime, game.ElapsedTime, "still frozen during the countdown");
            Assert.IsTrue(IsShown("UI/SafeArea/HUD/PauseButton"), "pause works again during the countdown");

            yield return WaitUntilOrFail(() => game.State == RunState.Playing, 4f, "play to continue");
            float countdownSeconds = Time.realtimeSinceStartup - resumedAt;
            Assert.AreEqual(game.Config.resumeCountdownSeconds, countdownSeconds, 0.25f, "countdown length");
            Assert.IsFalse(countdown.activeSelf, "countdown hidden once play continues");
            Assert.AreEqual(1f, Time.timeScale);

            yield return WaitRealSeconds(0.3f);
            Assert.Greater(game.ElapsedTime, frozenTime + 0.1f, "run clock moving again");
        }

        [UnityTest]
        public IEnumerator PauseMenuRestartAndMenuButtons()
        {
            yield return LoadGame();
            game.StartRun();
            yield return WaitUntilOrFail(() => game.ElapsedTime > 1f, 3f, "the run to get going");

            game.Pause();
            yield return null;
            yield return Click(FindButton("UI/SafeArea/PausePanel/RestartButton"));
            Assert.AreEqual(RunState.Playing, game.State, "restart starts a new run straight away");
            Assert.Less(game.ElapsedTime, 0.5f, "new run");
            Assert.AreEqual(1f, Time.timeScale);

            yield return WaitUntilOrFail(() => game.ElapsedTime > 0.5f, 3f, "the new run to get going");
            game.Pause();
            yield return null;
            yield return Click(FindButton("UI/SafeArea/PausePanel/MenuButton"));
            Assert.AreEqual(RunState.Menu, game.State);
            Assert.AreEqual(0f, game.ElapsedTime);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(IsShown("UI/SafeArea/PausePanel"));
            Assert.IsTrue(IsShown("UI/SafeArea/MenuPanel"));
        }

        [UnityTest]
        public IEnumerator FingerPlacedDuringTheCountdownSteersAsSoonAsPlayContinues()
        {
            yield return LoadGame();
            game.StartRun();
            yield return WaitUntilOrFail(() => game.ElapsedTime > 0.5f, 3f, "the run to get going");
            game.Pause();
            yield return null;
            game.Resume();
            yield return null;

            Rect b = game.Arena.Bounds;
            Vector2 target = new Vector2(b.xMin + 1f, b.yMax - 2f);
            Vector2 start = game.Player.Position;
            Move(mouse.position, ScreenPointFor(target));
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsPressHeld, 1f, "press to be observed");
            yield return WaitRealSeconds(0.3f);
            Assert.AreEqual(start, game.Player.Position, "no movement during the countdown");

            yield return WaitUntilOrFail(() => game.State == RunState.Playing, 4f, "play to continue");
            Assert.IsTrue(game.Player.IsSteering, "the resting finger steers without lifting it");
            yield return WaitRealSeconds(0.5f);
            Assert.AreEqual(target.x, game.Player.Position.x, 0.05f);
            Assert.AreEqual(target.y, game.Player.Position.y, 0.05f);
            Release(mouse.leftButton);
        }

        [UnityTest]
        public IEnumerator EscapeOrBackButtonTogglesPauseAndLeavingTheAppPauses()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadGame();

            // Not in a run: nothing to pause.
            yield return Tap(keyboard.escapeKey);
            Assert.AreEqual(RunState.Menu, game.State);

            game.StartRun();
            yield return null;
            yield return Tap(keyboard.escapeKey);
            Assert.AreEqual(RunState.Paused, game.State, "escape pauses");
            yield return Tap(keyboard.escapeKey);
            Assert.AreEqual(RunState.Resuming, game.State, "escape resumes");
            yield return Tap(keyboard.escapeKey);
            Assert.AreEqual(RunState.Paused, game.State, "escape during the countdown pauses again");

            game.Resume();
            yield return WaitUntilOrFail(() => game.State == RunState.Playing, 4f, "play to continue");

            // The OS sends this when the app goes to the background.
            game.SendMessage("OnApplicationPause", true);
            Assert.AreEqual(RunState.Paused, game.State);
            game.SendMessage("OnApplicationPause", false);
            Assert.AreEqual(RunState.Paused, game.State, "coming back keeps the pause menu up");

            // Back closes the panel on top first: Settings over the pause menu closes, the run stays paused.
            GameObject.Find("UI/SafeArea/PausePanel/SettingsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.IsTrue(GameObject.Find("UI/SafeArea/SettingsPanel").activeInHierarchy);
            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(GameObject.Find("UI/SafeArea/SettingsPanel").activeInHierarchy, "back closes Settings");
            Assert.AreEqual(RunState.Paused, game.State, "and doesn't resume");

            // On the game over screen, back goes to the menu once the panel is up.
            game.Resume();
            yield return WaitUntilOrFail(() => game.State == RunState.Playing, 4f, "play to continue");
            game.EndRun();
            yield return WaitUntilOrFail(() => GameObject.Find("UI/SafeArea/GameOverPanel").activeInHierarchy, 3f, "the game over panel");
            yield return Tap(keyboard.escapeKey);
            Assert.AreEqual(RunState.Menu, game.State, "back from game over goes to the menu");
        }

        [UnityTest]
        public IEnumerator PowerUpsFreezeWhilePausedAndSlowTimeComesBack()
        {
            yield return LoadGame();
            game.PowerUpsEnabled = true;
            game.UnlockAllPowerUps = true;
            game.StartRun();
            yield return null;

            game.PowerUps.Grant(PowerUpType.SlowTime);
            Assert.AreEqual(game.Config.slowTimeScale, Time.timeScale);
            yield return WaitRealSeconds(0.3f);

            game.Pause();
            float remaining = game.PowerUps.Remaining;
            Assert.AreEqual(0f, Time.timeScale);
            yield return WaitRealSeconds(0.5f);
            Assert.AreEqual(remaining, game.PowerUps.Remaining, "power-up timer frozen while paused");

            game.Resume();
            yield return WaitUntilOrFail(() => game.State == RunState.Playing, 4f, "play to continue");
            Assert.IsTrue(game.PowerUps.IsActive(PowerUpType.SlowTime));
            Assert.AreEqual(game.Config.slowTimeScale, Time.timeScale, "Slow Time resumes where it left off");

            yield return WaitUntilOrFail(() => !game.PowerUps.IsActive(PowerUpType.SlowTime), remaining + 1f, "Slow Time to end");
            Assert.AreEqual(1f, Time.timeScale);
        }
    }
}
