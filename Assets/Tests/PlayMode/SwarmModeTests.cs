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
    /// <summary>Swarm mode (every orb adds an echo replaying the run from its start), the floating joystick and the mode selector.</summary>
    public class SwarmModeTests : GameInputTestFixture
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
        }

        // Mode and steering are saved preferences; later tests expect Classic with finger-follow.
        public override void TearDown()
        {
            ProgressStore.SelectedMode = (int)GameMode.Classic;
            SettingsStore.Joystick = false;
            SettingsStore.FixedStick = false;
            SettingsStore.JoystickSpeed = 1f;
            SettingsStore.SetFixedStickPosition(false, SettingsStore.DefaultFixedPortrait);
            SettingsStore.SetFixedStickPosition(true, SettingsStore.DefaultFixedLandscape);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator FixedStickStaysPutAndOnlyAnswersTouchesNearIt()
        {
            yield return LoadGame();
            game.PowerUpsEnabled = false;
            SettingsStore.Joystick = true;
            SettingsStore.FixedStick = true;
            SettingsStore.SetFixedStickPosition(false, new Vector2(0.5f, 0.3f));
            game.StartRun();
            yield return null;
            Vector2 centre = PlayerController.FixedStickCentre;
            float radius = game.Player.JoystickRadiusPixels;
            Assert.IsTrue(game.Player.JoystickHasRest, "a fixed stick is always there");
            yield return WaitUntilOrFail(() => IsShown("UI/Joystick"), 0.5f, "the resting stick to show");

            // A touch far from the stick does nothing.
            Vector2 start = game.Player.Position;
            Move(mouse.position, centre + new Vector2(0f, radius * 5f));
            yield return null;
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsPressHeld, 1f, "the far press");
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(game.Player.IsSteering, "far touches are ignored");
            Assert.AreEqual(start, game.Player.Position);
            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release");

            // A touch beside the stick steers from the stick's centre, and the stick never moves.
            Move(mouse.position, centre + new Vector2(radius * 0.6f, 0f));
            yield return null;
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsSteering, 1f, "steering");
            Assert.AreEqual(centre.x, game.Player.JoystickOrigin.x, 0.5f);
            Move(mouse.position, centre + new Vector2(radius * 4f, 0f));
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(centre.x, game.Player.JoystickOrigin.x, 0.5f, "a fixed stick doesn't follow the thumb");
            Assert.Greater(game.Player.Position.x, start.x + 0.2f, "it steers");
            Release(mouse.leftButton);
        }

        [UnityTest]
        public IEnumerator MoveEditorPlacesTheStickPerArena()
        {
            yield return LoadGame();
            GameObject.Find("UI/SafeArea/MenuPanel/SettingsButton").GetComponent<Button>().onClick.Invoke();
            GameObject.Find("UI/SafeArea/SettingsPanel/Tab CONTROLS").GetComponent<Button>().onClick.Invoke();
            GameObject.Find("MoveButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(IsShown("UI/StickEditorPanel"), "editor open");
            Assert.IsFalse(IsShown("UI/SafeArea/SettingsPanel"), "settings hidden while placing");
            StickEditor editor = Object.FindAnyObjectByType<StickEditor>();

            // Classic (portrait) arena first, since Classic is selected.
            Assert.IsFalse(editor.EditingLandscape);
            Assert.IsFalse(game.Arena.Landscape);
            editor.Place(new Vector2(Screen.width * 0.8f, Screen.height * 0.25f));
            Assert.AreEqual(0.8f, SettingsStore.FixedStickPosition(false).x, 0.02f);

            // SWARM tab shows the landscape arena and keeps its own spot.
            GameObject.Find("Tab SWARM").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(editor.EditingLandscape);
            Assert.IsTrue(game.Arena.Landscape, "landscape arena shown for Swarm");
            editor.Place(new Vector2(Screen.width * 0.2f, Screen.height * 0.3f));
            Assert.AreEqual(0.2f, SettingsStore.FixedStickPosition(true).x, 0.02f);
            Assert.AreEqual(0.8f, SettingsStore.FixedStickPosition(false).x, 0.02f, "portrait spot unchanged");

            // Positions keep the whole stick on screen.
            editor.Place(new Vector2(-500f, -500f));
            Vector2 n = SettingsStore.FixedStickPosition(true);
            Assert.Greater(n.x * Screen.width, game.Player.JoystickRadiusPixels - 1f);

            GameObject.Find("UI/StickEditorPanel/Controls/DoneButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(IsShown("UI/StickEditorPanel"));
            Assert.IsTrue(IsShown("UI/SafeArea/SettingsPanel"), "back to settings");
            Assert.IsFalse(game.Arena.Landscape, "back to portrait for the menu");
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

        // GameObject.Find with a hierarchy path also returns inactive objects, so check visibility explicitly.
        private static bool IsShown(string path)
        {
            GameObject go = GameObject.Find(path);
            return go != null && go.activeInHierarchy;
        }

        private Vector2 ScreenPointFor(Vector2 world)
        {
            return cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
        }

        private Collectible ActiveOrb()
        {
            foreach (Collectible cell in game.Collectibles.EnergyCells)
            {
                if (cell.IsActive)
                {
                    return cell;
                }
            }

            return null;
        }

        /// <summary>Moves the orb onto the player, so the next frame collects it.</summary>
        private void CollectOrbNow()
        {
            Collectible orb = ActiveOrb();
            Assert.IsNotNull(orb, "an orb should be on the field");
            orb.Despawn();
            game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position, game.ElapsedTime);
        }

        [UnityTest]
        public IEnumerator JoystickSteersByTiltAndShowsTheStick()
        {
            yield return LoadGame();
            game.PowerUpsEnabled = false;
            SettingsStore.Joystick = true;
            game.StartRun();
            Assert.IsTrue(game.Player.UseJoystick, "the Joystick setting applies to Classic");
            Vector2 start = game.Player.Position;

            Vector2 thumb = ScreenPointFor(new Vector2(0f, game.Arena.Bounds.center.y));
            Move(mouse.position, thumb);
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsSteering, 1f, "the press to steer");
            // The HUD may update before the player within a frame, so the stick can appear one frame later.
            yield return WaitUntilOrFail(() => IsShown("UI/Joystick"), 0.5f, "the stick to appear where the thumb went down");

            // The tiny centre spot doesn't move the orb; the middle zone moves it slowly.
            float radius = game.Player.JoystickRadiusPixels;
            Move(mouse.position, thumb + new Vector2(radius * game.Config.joystickStillSpot * 0.5f, 0f));
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(start.x, game.Player.Position.x, 1e-3f, "still spot");
            // (Leftwards, so the full-tilt run to the right below has room before the wall.)
            Move(mouse.position, thumb - new Vector2(radius * game.Config.joystickDeadZone * 0.9f, 0f));
            yield return new WaitForSeconds(0.5f);
            float slowSpeed = (start.x - game.Player.Position.x) / 0.5f;
            Assert.Greater(slowSpeed, 0.05f, "the middle moves the player");
            Assert.Less(slowSpeed, game.Config.joystickSpeed * game.Config.joystickPrecisionSpeed * 1.2f, "slowly");
            start = game.Player.Position;

            // Full tilt to the right: moves right at about joystickSpeed, not up or down.
            Move(mouse.position, thumb + new Vector2(radius * 1.5f, 0f));
            yield return WaitUntilOrFail(() => game.Player.Position.x > start.x + 0.05f, 1f, "the orb to move");
            yield return new WaitForSeconds(0.3f); // let the light smoothing settle
            float x0 = game.Player.Position.x;
            float t0 = game.ElapsedTime;
            yield return new WaitForSeconds(0.25f);
            float speed = (game.Player.Position.x - x0) / (game.ElapsedTime - t0);
            Assert.AreEqual(game.Config.joystickSpeed, speed, game.Config.joystickSpeed * 0.15f, "full-tilt speed");
            Assert.AreEqual(start.y, game.Player.Position.y, 1e-3f);
            Assert.AreEqual(1f, game.Player.JoystickTilt.magnitude, 1e-3f, "past the rim is full tilt");
            Assert.AreEqual(1f, game.Player.JoystickOutput, 1e-3f, "full output");
            Color ring = GameObject.Find("UI/Joystick/Ring").GetComponent<Image>().color;
            Assert.AreEqual(game.Config.playerColor.g, ring.g, 0.02f, "the ring lights up cyan at full speed");
            Assert.AreEqual(game.Config.playerColor.r, ring.r, 0.02f);
            Assert.AreEqual(thumb.x, game.Player.JoystickOrigin.x, 0.5f, "a thumb just past the rim doesn't drag the base");

            // Only a thumb far past the rim drags the base along.
            float farThumb = radius * (game.Config.joystickFollowSlack + 1.5f);
            Move(mouse.position, thumb + new Vector2(farThumb, 0f));
            yield return WaitUntilOrFail(() => game.Player.JoystickOrigin.x > thumb.x + radius, 1f, "the base to follow");
            Assert.AreEqual(radius * game.Config.joystickFollowSlack, thumb.x + farThumb - game.Player.JoystickOrigin.x, 1f);

            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release");
            Vector2 stopped = game.Player.Position;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(stopped, game.Player.Position, "stops when released");
            // The stick stays where it was, faint, so the thumb can find its centre again.
            yield return WaitUntilOrFail(() => GameObject.Find("UI/Joystick").GetComponent<CanvasGroup>().alpha < 0.5f, 0.5f, "the stick to rest faintly");
            Assert.IsTrue(game.Player.JoystickHasRest);
            Vector2 rest = game.Player.JoystickRestOrigin;

            // A new touch near the resting stick reuses its centre; one far away moves the stick there.
            Vector2 near = rest + new Vector2(radius * 0.5f, 0f);
            Move(mouse.position, near);
            yield return null;
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsSteering, 1f, "the second press");
            Assert.AreEqual(rest.x, game.Player.JoystickOrigin.x, 0.5f, "near touch keeps the centre");
            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release");
            Vector2 far = rest + new Vector2(0f, radius * 2.5f);
            Move(mouse.position, far);
            yield return null;
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsSteering, 1f, "the third press");
            Assert.AreEqual(far.y, game.Player.JoystickOrigin.y, 0.5f, "far touch moves the stick");
            Release(mouse.leftButton);
        }

        [UnityTest]
        public IEnumerator EachOrbAddsAnEchoThatReplaysTheRunFromItsStart()
        {
            yield return LoadGame();
            game.SetGameMode(GameMode.Swarm);
            game.EchoCollisionEnabled = false; // the replaying echo will reach where the player stopped
            game.StartRun();
            yield return null;

            int nearMisses = 0;
            game.Swarm.NearMiss += () => nearMisses++;
            Assert.IsTrue(game.Arena.Landscape, "Swarm lays the arena on its side");
            Assert.Greater(game.Arena.Bounds.width, game.Arena.Bounds.height);
            Assert.IsTrue(game.Player.UseJoystick, "Swarm always uses the joystick");
            Assert.AreEqual(EchoPhase.Hidden, game.Echo.Phase, "no Classic echo in Swarm");
            Assert.IsNotNull(ActiveOrb(), "one orb on the field from the start");
            Vector2 startPoint = game.Player.Position;
            Assert.AreEqual(Vector2.zero, startPoint, "starts in the centre");

            // Keep the field's orb out of the walk (towards +x, +y), so only the test's pickup counts.
            ActiveOrb().Despawn();
            Rect b = game.Arena.Bounds;
            game.Collectibles.SpawnAt(CollectibleType.EnergyCell, new Vector2(b.xMin + 1f, b.yMin + 1f), game.ElapsedTime);

            // Walk away from the start, then pick up an orb.
            Vector2 thumb = ScreenPointFor(Vector2.zero);
            Move(mouse.position, thumb);
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsSteering, 1f, "steering");
            Move(mouse.position, thumb + new Vector2(game.Player.JoystickRadiusPixels, game.Player.JoystickRadiusPixels * 0.4f));
            yield return new WaitForSeconds(0.6f);
            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release");
            Assert.Greater(game.Player.Position.magnitude, 2f, "moved away from the start");

            float pickupTime = game.ElapsedTime;
            CollectOrbNow();
            yield return WaitUntilOrFail(() => game.Score == 1, 1f, "the orb to be collected");
            Assert.AreEqual(1, game.Swarm.Count);
            EchoPlayback echo = game.Swarm.EchoAt(0);
            Assert.AreEqual(pickupTime + game.Config.swarmEchoWarnSeconds, echo.Delay, 0.1f, "appears after the warning");
            yield return null;
            Assert.AreEqual(EchoPhase.Incoming, echo.Phase, "warning first (harmless)");
            Assert.AreEqual(startPoint.x, echo.Position.x, 1e-3f, "warning shows at the start point");
            Assert.AreEqual(startPoint.y, echo.Position.y, 1e-3f);

            Collectible next = ActiveOrb();
            Assert.IsNotNull(next, "a new orb appears at once");
            Assert.GreaterOrEqual((next.Position - game.Player.Position).magnitude, game.Config.swarmOrbMinDistanceFromPlayer - 1e-3f);
            Assert.GreaterOrEqual((next.Position - startPoint).magnitude, game.Config.swarmOrbMinDistanceFromStart - 1e-3f,
                "never next to the start point, where echoes emerge");

            // Once active it replays the run from its start, exactly `Delay` behind.
            yield return WaitUntilOrFail(() => echo.Phase == EchoPhase.Active, 3f, "the echo to appear");
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(game.EchoHistory.TrySample(game.ElapsedTime - echo.Delay, out Vector2 expected));
            Assert.AreEqual(expected.x, echo.Position.x, 0.02f);
            Assert.AreEqual(expected.y, echo.Position.y, 0.02f);
            Assert.Greater((echo.Position - startPoint).magnitude, 0.1f, "it is following the path out of the start");
            Assert.AreEqual(1, game.Swarm.ActiveCount);
            Assert.AreEqual(RunState.Playing, game.State);

            // A second orb adds a second, later echo.
            CollectOrbNow();
            yield return WaitUntilOrFail(() => game.Score == 2, 1f, "the second orb");
            Assert.AreEqual(2, game.Swarm.Count);
            Assert.GreaterOrEqual(game.Swarm.EchoAt(1).Delay - echo.Delay, game.Config.swarmEchoMinGap - 1e-3f,
                "a quick second orb queues its echo a gap behind the first");
            // The second echo is queued: its warning (and tick) comes when the gap is up.
            yield return WaitUntilOrFail(() => game.Swarm.EchoAt(1).Phase != EchoPhase.Hidden,
                game.Config.swarmEchoMinGap + game.Config.swarmEchoWarnSeconds + 1f, "the second warning");
            Assert.AreEqual(2 + nearMisses, game.Sound.TimesPlayed(Sfx.Tick), "only the two Swarm warnings (and any near-miss ticks), no Classic countdown");
        }

        [UnityTest]
        public IEnumerator TouchingAnEchoCatchesYouAndSavesTheSwarmBest()
        {
            yield return LoadGame();
            ProgressStore.SwarmBestScore = 0;
            game.SetGameMode(GameMode.Swarm);
            game.StartRun();
            yield return null;

            // Standing still on the start point: the first echo appears right on top of you.
            CollectOrbNow();
            yield return WaitUntilOrFail(() => game.State == RunState.GameOver, game.Config.swarmEchoWarnSeconds + 2f, "being caught");
            Assert.AreEqual(1, game.Score);
            Assert.IsTrue(game.IsNewBest);
            Assert.AreEqual(1, ProgressStore.SwarmBestScore, "Swarm keeps its own best");
            Assert.AreEqual(null, game.NewlyUnlocked, "Swarm runs don't unlock power-ups");

            yield return WaitUntilOrFail(() => IsShown("UI/SafeArea/GameOverPanel"), 2f, "the game over panel");
            Assert.AreEqual("CAUGHT", GameObject.Find("GameOverPanel/Title").GetComponent<Text>().text);
            StringAssert.Contains("1 echo caught you", GameObject.Find("GameOverPanel/Cause").GetComponent<Text>().text);

            // Back to the menu: portrait again.
            game.ReturnToMenu();
            Assert.IsFalse(game.Arena.Landscape);
            Assert.Greater(game.Arena.Bounds.height, game.Arena.Bounds.width);
        }

        [UnityTest]
        public IEnumerator ModeButtonsSwitchModesAndTheChoiceIsRemembered()
        {
            yield return LoadGame();
            Assert.AreEqual(GameMode.Classic, game.Mode);
            Assert.IsTrue(IsShown("UI/SafeArea/MenuPanel/DifficultyRow"), "difficulty shown for Classic");

            GameObject.Find("Mode SWARM").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(GameMode.Swarm, game.Mode);
            Assert.IsFalse(IsShown("UI/SafeArea/MenuPanel/DifficultyRow"), "no difficulty for Swarm");
            StringAssert.Contains("echo", GameObject.Find("DifficultyHint").GetComponent<Text>().text);
            StringAssert.Contains("whole run", GameObject.Find("DemoHint").GetComponent<Text>().text, "the demo line describes Swarm");
            Assert.AreEqual((int)GameMode.Swarm, ProgressStore.SelectedMode);

            // How to Play explains the selected mode.
            GameObject.Find("HowToPlayButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(IsShown("UI/SafeArea/HowToPlayPanel/SwarmCards"));
            Assert.IsFalse(IsShown("UI/SafeArea/HowToPlayPanel/ClassicCards"));
            Assert.AreEqual("SWARM MODE", GameObject.Find("HowToPlayPanel/Title").GetComponent<Text>().text);
            GameObject.Find("HowToPlayPanel/CloseButton").GetComponent<Button>().onClick.Invoke();

            yield return LoadGame();
            Assert.AreEqual(GameMode.Swarm, game.Mode, "remembered after reload");

            GameObject.Find("Mode CLASSIC").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(GameMode.Classic, game.Mode);
            Assert.AreEqual(game.Difficulty.description, GameObject.Find("DifficultyHint").GetComponent<Text>().text);
        }
    }
}
