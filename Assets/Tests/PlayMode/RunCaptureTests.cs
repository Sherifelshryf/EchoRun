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

        /// <summary>The pause button's touch area, in pixels of the render target, must be at least this big.</summary>
        private void AssertPauseTouchTarget(float minPixels)
        {
            var corners = new Vector3[4];
            ((RectTransform)GameObject.Find("UI/SafeArea/HUD/PauseButton/TouchArea").transform).GetWorldCorners(corners);
            Vector2 min = cam.WorldToScreenPoint(corners[0]);
            Vector2 max = cam.WorldToScreenPoint(corners[2]);
            Assert.GreaterOrEqual(max.x - min.x, minPixels, "pause touch target width");
            Assert.GreaterOrEqual(max.y - min.y, minPixels, "pause touch target height");
        }

        private void Capture(string name)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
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
            game.PowerUpsEnabled = false; // core-loop frames first; power-ups get their own section below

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

                GameObject.Find("HowToPlayButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.4f);
                Capture("00b_how_to_play");
                GameObject.Find("HowToPlayPanel/CloseButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;

                // The Swarm page of How to Play.
                game.SetGameMode(GameMode.Swarm);
                GameObject.Find("HowToPlayButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.4f);
                Capture("00b2_how_to_play_swarm");
                GameObject.Find("HowToPlayPanel/CloseButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                game.SetGameMode(GameMode.Classic);
                yield return null;

                GameObject.Find("UI/SafeArea/MenuPanel/SettingsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.4f);
                Capture("00c_settings");
                GameObject.Find("UI/SafeArea/SettingsPanel/Tab CONTROLS").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.2f);
                Capture("00d_settings_controls");
                GameObject.Find("UI/SafeArea/SettingsPanel/DoneButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;

                // Shop and achievements, with some coins and progress so the cards show every state.
                string profile = ProfileStore.Snapshot();
                ProfileStore.AddCoins(130);
                ProfileStore.AddStat(AchievementStat.TotalCells, 42);
                ProfileStore.AddAchievement("firstrun");
                GameObject.Find("UI/SafeArea/MenuPanel/ShopButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.4f);
                Capture("00e_shop");
                GameObject.Find("ShopPanel/Tab THEMES").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                Capture("00f_shop_themes");
                GameObject.Find("ShopPanel/BackButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                GameObject.Find("UI/SafeArea/MenuPanel/AchievementsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.4f);
                Capture("00g_achievements");
                GameObject.Find("AchievementsPanel/BackButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                ProfileStore.Restore(profile);
                yield return null;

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
                // A release and a new press in the same frame read as one continuous hold; let the release land.
                float releasedAt = Time.realtimeSinceStartup;
                while (game.Player.IsPressHeld && Time.realtimeSinceStartup - releasedAt < 2f)
                {
                    yield return null;
                }

                // Power-ups: all unlocked, Easy, no deaths.
                game.ReturnToMenu();
                game.SetDifficulty(0);
                game.PowerUpsEnabled = true;
                game.UnlockAllPowerUps = true;
                game.StartRun();
                Press(mouse.leftButton);
                yield return Steer(game.Config.echoDelay + 1f);
                Vector2 p = game.Player.Position;
                Rect b = game.Arena.Bounds;
                Vector2 orbSpot = new Vector2(Mathf.Clamp(p.x + 2.2f, b.xMin + 1f, b.xMax - 1f), Mathf.Clamp(p.y - 1.5f, b.yMin + 1f, b.yMax - 1f));
                game.Collectibles.SpawnPowerUpAt(PowerUpType.Magnet, orbSpot, game.ElapsedTime);
                game.PowerUps.Grant(PowerUpType.Shield);
                yield return Steer(game.ElapsedTime + 0.4f);
                Capture("10_shield_and_powerup_orb");

                game.PowerUps.Grant(PowerUpType.EchoFreeze);
                yield return Steer(game.ElapsedTime + 1.2f);
                Capture("11_echo_frozen");

                game.PowerUps.Grant(PowerUpType.GhostEcho);
                yield return Steer(game.ElapsedTime + 0.6f);
                Capture("12_ghost_echo");

                game.PowerUps.Grant(PowerUpType.EchoAlly);
                yield return Steer(game.ElapsedTime + 0.6f);
                Capture("13_echo_ally");
                Release(mouse.leftButton);

                // 48 dp on a 1080-wide, 420 dpi phone is 126 px.
                AssertPauseTouchTarget(126f);

                // Pause menu (after its fade-in), then the countdown after Resume.
                game.Pause();
                yield return new WaitForSecondsRealtime(0.35f);
                Capture("15_paused");
                game.Resume();
                yield return new WaitForSecondsRealtime(0.2f);
                Capture("16_resume_countdown");
                game.Pause();
                yield return null;
                game.Resume();
                yield return new WaitForSecondsRealtime(game.Config.resumeCountdownSeconds + 0.1f);

                // Unlock announcement on game over (progress is restored by ProgressGuard).
                game.UnlockAllPowerUps = false;
                ProgressStore.UnlockedPowerUps = 2;
                game.EndRun();
                yield return new WaitForSecondsRealtime(1.2f);
                Capture("14_unlock_on_game_over");
            }
            finally
            {
                cam.targetTexture = null;
                target.Release();
            }
        }

        /// <summary>Swarm in landscape: a joystick run that collects orbs until several echoes trail the player.</summary>
        [UnityTest]
        public IEnumerator CaptureSwarmLandscape()
        {
            mouse = InputSystem.AddDevice<Mouse>();
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
            cam = Camera.main;

            target = new RenderTexture(Height, Width, 24);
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
                game.SetGameMode(GameMode.Swarm);
                yield return null;
                Capture("20_swarm_menu_landscape");

                game.EchoCollisionEnabled = false;
                game.StartRun();
                yield return null;
                Vector2 thumb = new Vector2(Height * 0.75f, Width * 0.35f);
                Move(mouse.position, thumb);
                Press(mouse.leftButton);
                float radius = game.Player.JoystickRadiusPixels;
                float nextOrb = 1.2f;
                float started = Time.realtimeSinceStartup;
                while (game.ElapsedTime < 9f)
                {
                    Assert.Less(Time.realtimeSinceStartup - started, 30f, "timed out");
                    float a = game.ElapsedTime * 2.3f;
                    Move(mouse.position, thumb + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * 0.85f);
                    if (game.ElapsedTime >= nextOrb)
                    {
                        nextOrb += 1.4f;
                        foreach (Collectible cell in game.Collectibles.EnergyCells)
                        {
                            if (cell.IsActive)
                            {
                                cell.Despawn();
                            }
                        }

                        game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position, game.ElapsedTime);
                    }

                    yield return null;
                }

                Capture("21_swarm_play");
                Assert.IsTrue(Object.FindAnyObjectByType<HudLayout>().IsLandscape, "one-row landscape HUD");
                AssertPauseTouchTarget(126f);
                Release(mouse.leftButton);

                game.Pause();
                yield return new WaitForSecondsRealtime(0.35f);
                Capture("23_swarm_paused");
                GameObject.Find("UI/SafeArea/PausePanel/SettingsButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.35f);
                Capture("24_swarm_settings");
                GameObject.Find("UI/SafeArea/SettingsPanel/Tab CONTROLS").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                GameObject.Find("UI/SafeArea/SettingsPanel/ControlsTab/Card FIXED STICK/MoveButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);
                Capture("24b_swarm_stick_editor");
                GameObject.Find("UI/StickEditorPanel/Controls/DoneButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                GameObject.Find("UI/SafeArea/SettingsPanel/DoneButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                game.Resume();
                yield return new WaitForSecondsRealtime(0.3f);
                Capture("25_swarm_resume_countdown");
                float waitStart = Time.realtimeSinceStartup;
                while (game.State != RunState.Playing)
                {
                    Assert.Less(Time.realtimeSinceStartup - waitStart, 5f, "timed out resuming");
                    yield return null;
                }

                game.EndRun();
                // Panel delay + score count-up, so the final score has settled.
                yield return new WaitForSecondsRealtime(1.8f);
                Capture("22_swarm_caught");
                game.ReturnToMenu();
            }
            finally
            {
                ProgressStore.SelectedMode = (int)GameMode.Classic;
                cam.targetTexture = null;
                target.Release();
            }
        }
    }
}
