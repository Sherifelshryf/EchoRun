using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace EchoRun.Tests
{
    /// <summary>Drives the real input path with virtual devices from the Input System test fixture.</summary>
    public class PlayerMovementTests : GameInputTestFixture
    {
        private const float Tolerance = 0.05f;

        private GameManager game;
        private Camera cam;

        private IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
            // Random power-up orbs would make these tests non-deterministic; PowerUpTests covers them.
            game.PowerUpsEnabled = false;
            cam = Camera.main;
            Assert.IsNotNull(game);
            Assert.IsTrue(game.enabled);
        }

        private Vector2 ScreenPointFor(Vector2 world)
        {
            return cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
        }

        /// <summary>A world point well beyond the arena's top-right corner.</summary>
        private Vector2 BeyondTopRight()
        {
            Rect b = game.Arena.Bounds;
            return new Vector2(b.xMax + 2f, b.yMax + 2f);
        }

        private void AssertInsideArena(Vector2 p)
        {
            Rect b = game.Arena.Bounds;
            float r = game.Player.Radius;
            Assert.That(p.x, Is.InRange(b.xMin + r - 1e-4f, b.xMax - r + 1e-4f), "x outside arena");
            Assert.That(p.y, Is.InRange(b.yMin + r - 1e-4f, b.yMax - r + 1e-4f), "y outside arena");
        }

        [UnityTest]
        public IEnumerator MouseDragSteersTowardPointerAndIsClampedToArena()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            yield return LoadGame();
            game.StartRun();

            Move(mouse.position, ScreenPointFor(BeyondTopRight()));
            Press(mouse.leftButton);
            yield return new WaitForSeconds(1.5f);

            Vector2 p = game.Player.Position;
            AssertInsideArena(p);
            Rect b = game.Arena.Bounds;
            float r = game.Player.Radius;
            Assert.AreEqual(b.xMax - r, p.x, Tolerance, "should reach the right edge");
            Assert.AreEqual(b.yMax - r, p.y, Tolerance, "should reach the top edge");

            // Releasing stops movement.
            Move(mouse.position, ScreenPointFor(Vector2.zero));
            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release to be observed");
            Vector2 released = game.Player.Position;
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(released, game.Player.Position);
        }

        [UnityTest]
        public IEnumerator TouchDragSteersTowardFinger()
        {
            InputSystem.AddDevice<Touchscreen>();
            yield return LoadGame();
            game.StartRun();
            Vector2 start = game.Player.Position;

            Rect b = game.Arena.Bounds;
            Vector2 target = new Vector2(b.xMin + 1f, b.center.y);
            BeginTouch(1, ScreenPointFor(target));
            yield return new WaitForSeconds(1.5f);

            Vector2 p = game.Player.Position;
            Assert.AreNotEqual(start, p);
            Assert.AreEqual(target.x, p.x, Tolerance);
            Assert.AreEqual(target.y, p.y, Tolerance);
            EndTouch(1, ScreenPointFor(target));
        }

        [UnityTest]
        public IEnumerator PressThatBeginsOverUIDoesNotSteer()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            yield return LoadGame();
            game.StartRun();

            // A full-screen raycast-target image stands in for any interactive UI element.
            var blocker = new GameObject("TestUIBlocker", typeof(Canvas), typeof(GraphicRaycaster));
            blocker.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var image = new GameObject("Image", typeof(RectTransform), typeof(Image));
            image.transform.SetParent(blocker.transform, false);
            var rect = (RectTransform)image.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            yield return null;

            // Must be on-screen: UI raycasts ignore positions outside the screen (real touches always are inside).
            Rect b = game.Arena.Bounds;
            Vector2 screenPoint = ScreenPointFor(new Vector2(b.xMax - 1f, b.yMax - 1f));
            Assert.That(screenPoint.x, Is.InRange(0f, Screen.width));
            Assert.That(screenPoint.y, Is.InRange(0f, Screen.height));

            Vector2 start = game.Player.Position;
            Move(mouse.position, screenPoint);
            Press(mouse.leftButton);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(start, game.Player.Position, "press over UI must not steer");

            // Even after the UI goes away, the same press keeps ignoring movement until released.
            Object.Destroy(blocker);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(start, game.Player.Position);

            // A fresh press away from UI steers again (shows the test above isn't vacuous).
            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release to be observed");
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsSteering, 1f, "new press to start steering");
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotEqual(start, game.Player.Position);
        }

        private static IEnumerator WaitUntilOrFail(System.Func<bool> condition, float timeoutSeconds, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup - start, timeoutSeconds, "timed out waiting for " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PressHeldWhenRunStartsDoesNotSteerUntilRepressed()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            yield return LoadGame();

            // Simulates the finger still being down from tapping PLAY.
            Move(mouse.position, ScreenPointFor(BeyondTopRight()));
            Press(mouse.leftButton);
            yield return null;
            Assert.AreEqual(RunState.Menu, game.State);

            game.StartRun();
            Vector2 start = game.Player.Position;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(start, game.Player.Position);

            // Lift the finger and wait until the game has observed it before pressing again. In PlayMode tests
            // the fixture only queues device events, so how many frames that takes isn't fixed. (A real release
            // and re-press inside one frame is indistinguishable from a continuous hold.)
            Release(mouse.leftButton);
            yield return WaitUntilOrFail(() => !game.Player.IsPressHeld, 1f, "release to be observed");
            Press(mouse.leftButton);
            yield return WaitUntilOrFail(() => game.Player.IsSteering, 1f, "new press to start steering");
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotEqual(start, game.Player.Position);
        }

        [UnityTest]
        public IEnumerator NoMovementAfterGameOverAndRestartResetsPosition()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            yield return LoadGame();
            game.StartRun();
            Vector2 start = game.Player.Position;

            Move(mouse.position, ScreenPointFor(BeyondTopRight()));
            Press(mouse.leftButton);
            yield return new WaitForSeconds(0.2f);
            game.EndRun();
            Vector2 atGameOver = game.Player.Position;
            Assert.AreNotEqual(start, atGameOver);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(atGameOver, game.Player.Position, "no movement after game over");

            Release(mouse.leftButton);
            game.StartRun();
            Assert.AreEqual(start, game.Player.Position, "restart resets the player");
        }
    }
}
