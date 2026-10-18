using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EchoRun.Tests
{
    /// <summary>
    /// Not a correctness test: plays a scripted run in the real scene and saves screenshots of key moments to
    /// Logs/Previews/Run, so the look can be reviewed without a device. Renders at 1080x1920 into a texture.
    /// </summary>
    [Category("Capture")]
    public class RunCaptureTests : GameInputTestFixture
    {
        private const string Folder = "Logs/Previews/Run";
        private const int Width = 1080;
        private const int Height = 1920;

        private GameManager game;
        private Camera cam;
        private Mouse mouse;
        private RenderTexture target;

        private void PointAt(Vector2 world)
        {
            Move(mouse.position, (Vector2)cam.WorldToScreenPoint(new Vector3(world.x, world.y, 0f)));
        }

        private Vector2 Waypoint(float t)
        {
            Rect b = game.Arena.Bounds;
            Vector2[] points =
            {
                new Vector2(b.xMin + 1.3f, b.yMin + 2f),
                new Vector2(b.xMax - 1.5f, b.center.y - 1f),
                new Vector2(b.center.x + 0.5f, b.yMax - 1.5f),
                new Vector2(b.xMin + 1.6f, b.center.y + 1.5f),
            };
            return points[Mathf.FloorToInt(t / 1.25f) % points.Length];
        }

        private IEnumerator Steer(float untilRunTime)
        {
            float started = Time.realtimeSinceStartup;
            while (game.ElapsedTime < untilRunTime && game.State == RunState.Playing)
            {
                Assert.Less(Time.realtimeSinceStartup - started, 30f, "timed out");
                PointAt(Waypoint(game.ElapsedTime));
                yield return null;
            }
        }

        private void Capture(string name)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), texture.EncodeToPNG());
            Object.Destroy(texture);
        }

        [UnityTest]
        public IEnumerator CaptureScriptedRun()
        {
            mouse = InputSystem.AddDevice<Mouse>();
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
            cam = Camera.main;

            // Render the camera and the UI into a portrait texture.
            target = new RenderTexture(Width, Height, 24);
            cam.targetTexture = target;
            var canvas = Object.FindAnyObjectByType<HUDController>().GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = 100;
            yield return null;
            yield return null;

            try
            {
                Capture("00_menu_easy");

                game.EchoCollisionEnabled = false;
                game.SetDifficulty(0);
                game.StartRun();
                Press(mouse.leftButton);
                yield return Steer(2.5f);
                Capture("01_easy_route_draws");
                yield return Steer(3.4f);
                Capture("02_echo_countdown");
                yield return Steer(game.Config.echoDelay + 0.25f);
                Capture("03_echo_appears");
                yield return Steer(game.Config.echoDelay + 1.6f);
                Capture("04_echo_follows_route");

                bool echoCollected = false;
                game.Collectibles.Collected += (c, byEcho) => echoCollected |= byEcho;
                float limit = game.ElapsedTime + 8f;
                while (!echoCollected && game.ElapsedTime < limit)
                {
                    yield return Steer(game.ElapsedTime + 0.01f);
                }

                yield return Steer(game.ElapsedTime + 0.12f);
                Capture(echoCollected ? "05_echo_collects_spark" : "05_no_spark_collected");

                // Stop moving: the echo walks the route back to the player.
                Release(mouse.leftButton);
                game.EchoCollisionEnabled = true;
                float started = Time.realtimeSinceStartup;
                while (game.State == RunState.Playing && Time.realtimeSinceStartup - started < 15f)
                {
                    yield return null;
                }

                yield return null;
                Capture("06_impact");
                yield return new WaitForSeconds(1.2f);
                Capture("07_game_over");

                game.ReturnToMenu();
                game.SetDifficulty(game.Config.difficulties.Length - 1);
                yield return null;
                Capture("08_menu_hard");

                game.EchoCollisionEnabled = false;
                game.StartRun();
                Press(mouse.leftButton);
                yield return Steer(game.Config.echoDelay + 1.6f);
                Capture("09_hard_route_near_echo_only");
                Release(mouse.leftButton);
            }
            finally
            {
                cam.targetTexture = null;
                target.Release();
            }
        }
    }
}
