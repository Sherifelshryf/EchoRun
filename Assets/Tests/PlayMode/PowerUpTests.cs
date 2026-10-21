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
    /// <summary>Each power-up in the real scene. Power-ups are granted directly unless the test is about orbs/meter.</summary>
    public class PowerUpTests : GameInputTestFixture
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
            game.UnlockAllPowerUps = true;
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
                Assert.Less(Time.realtimeSinceStartup - start, timeoutSeconds, "timed out waiting for " + what);
                yield return null;
            }
        }

        /// <summary>Removes random arena orbs: picking one up would replace the power-up a test is timing.</summary>
        private void ClearArenaOrbs()
        {
            foreach (Collectible orb in game.Collectibles.PowerUpOrbs)
            {
                if (orb.IsActive)
                {
                    orb.Despawn();
                }
            }
        }

        private Collectible ForceSpawnCell(Vector2 position)
        {
            Collectible c = game.Collectibles.SpawnAt(CollectibleType.EnergyCell, position, game.ElapsedTime);
            if (c == null)
            {
                game.Collectibles.EnergyCells[0].Despawn();
                c = game.Collectibles.SpawnAt(CollectibleType.EnergyCell, position, game.ElapsedTime);
            }

            Assert.IsNotNull(c);
            return c;
        }

        [UnityTest]
        public IEnumerator ShieldAbsorbsOneEchoHitAndTheNextHitEndsTheRun()
        {
            yield return LoadGame();
            float delay = game.Config.echoDelay;
            game.StartRun();
            SpriteRenderer ring = GameObject.Find("ShieldRing").GetComponent<SpriteRenderer>();
            Assert.IsFalse(ring.enabled);
            game.PowerUps.Grant(PowerUpType.Shield);
            yield return null;
            Assert.IsTrue(ring.enabled, "shield ring shown while holding a shield");

            // Stand still: the echo emerges on top of the player.
            yield return WaitUntilOrFail(() => game.ElapsedTime > delay + 0.2f || game.State != RunState.Playing, delay + 10f, "echo hit");
            Assert.AreEqual(RunState.Playing, game.State, "the shield absorbed the hit");
            Assert.IsFalse(game.PowerUps.HasShield);
            Assert.IsTrue(game.Feedback.IsShowingPopup("SHIELD BROKE"));

            // Still standing in the echo: once the grace period ends, the next contact ends the run.
            yield return WaitUntilOrFail(() => game.State == RunState.GameOver, 5f, "second hit");
            Assert.Greater(game.ElapsedTime, delay + game.Config.shieldGraceSeconds * 0.9f);
        }

        [UnityTest]
        public IEnumerator GhostEchoIsHarmlessWhileActive()
        {
            yield return LoadGame();
            float delay = game.Config.echoDelay;
            float ghost = game.Config.GetPowerUp(PowerUpType.GhostEcho).duration;
            game.StartRun();
            yield return WaitUntilOrFail(() => game.ElapsedTime > delay - 0.5f, delay + 5f, "almost echo time");
            game.PowerUps.Grant(PowerUpType.GhostEcho);
            float grantedAt = Time.realtimeSinceStartup;

            // The echo overlaps the player for the whole ghost period without ending the run.
            yield return WaitUntilOrFail(() => Time.realtimeSinceStartup - grantedAt > ghost - 0.3f, ghost + 2f, "ghost period");
            Assert.AreEqual(RunState.Playing, game.State);
            Assert.AreEqual(EchoPhase.Active, game.Echo.Phase);

            yield return WaitUntilOrFail(() => game.State == RunState.GameOver, 3f, "hit after ghost ends");
        }

        [UnityTest]
        public IEnumerator EchoFreezeStopsTheEchoThenItCatchesUpWithoutJumping()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false;
            float delay = game.Config.echoDelay;
            Rect b = game.Arena.Bounds;
            Vector2[] waypoints =
            {
                new Vector2(b.xMin + 1.2f, b.yMin + 1.5f),
                new Vector2(b.xMax - 1.2f, b.center.y),
                new Vector2(b.center.x, b.yMax - 1.2f),
            };

            game.StartRun();
            Press(mouse.leftButton);
            float started = Time.realtimeSinceStartup;
            while (game.ElapsedTime < delay + 1f)
            {
                Assert.Less(Time.realtimeSinceStartup - started, 20f);
                ClearArenaOrbs();
                PointAt(waypoints[Mathf.FloorToInt(game.ElapsedTime / 1.2f) % waypoints.Length]);
                yield return null;
            }

            game.PowerUps.Grant(PowerUpType.EchoFreeze);
            yield return null;
            Vector2 frozenAt = game.Echo.Position;
            float freezeLength = game.Config.GetPowerUp(PowerUpType.EchoFreeze).duration;
            float frozeAt = Time.realtimeSinceStartup;
            while (game.PowerUps.IsActive(PowerUpType.EchoFreeze))
            {
                Assert.Less((game.Echo.Position - frozenAt).magnitude, 1e-4f, "echo must not move while frozen");
                ClearArenaOrbs();
                PointAt(waypoints[Mathf.FloorToInt(game.ElapsedTime / 1.2f) % waypoints.Length]);
                yield return null;
            }

            Assert.AreEqual(freezeLength, Time.realtimeSinceStartup - frozeAt, 0.2f);
            Assert.Greater(game.Echo.LagAt(game.ElapsedTime), delay + freezeLength * 0.8f, "echo fell behind");

            // Catch-up: never faster than the catch-up rate allows, ends exactly `delay` behind.
            float maxStep = game.Config.playerMaxSpeed * game.Config.freezeCatchUpRate;
            Vector2 previous = game.Echo.Position;
            started = Time.realtimeSinceStartup;
            while (game.Echo.LagAt(game.ElapsedTime) > delay + 1e-3f)
            {
                Assert.Less(Time.realtimeSinceStartup - started, 10f, "echo never caught up");
                ClearArenaOrbs();
                PointAt(waypoints[Mathf.FloorToInt(game.ElapsedTime / 1.2f) % waypoints.Length]);
                yield return null;
                float step = (game.Echo.Position - previous).magnitude;
                Assert.LessOrEqual(step, maxStep * Time.deltaTime * 1.3f + 0.02f, "echo jumped");
                previous = game.Echo.Position;
            }

            Release(mouse.leftButton);
            Assert.AreEqual(delay, game.Echo.LagAt(game.ElapsedTime), 0.01f);
        }

        [UnityTest]
        public IEnumerator EchoAllyCollectsEnergyOnItsRoute()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false;
            Vector2 start = game.Player.Position;
            Vector2 far = new Vector2(start.x, game.Arena.Bounds.yMax - 1f);
            game.StartRun();
            Press(mouse.leftButton);
            PointAt(far);
            yield return WaitUntilOrFail(() => (game.Player.Position - far).magnitude < 0.05f, 5f, "reach the top");
            Release(mouse.leftButton);

            Collectible cell = ForceSpawnCell(Vector2.Lerp(start, far, 0.5f));
            bool byEcho = false;
            game.Collectibles.Collected += (c, echo) => byEcho |= c == cell && echo;
            yield return WaitUntilOrFail(() => game.ElapsedTime > game.Config.echoDelay - 0.5f, 10f, "almost echo time");
            game.PowerUps.Grant(PowerUpType.EchoAlly);
            yield return WaitUntilOrFail(() => byEcho, 6f, "echo to collect the cell");
            yield return null;
            Assert.IsTrue(game.Feedback.IsShowingPopup("ECHO +" + game.Config.energyCellScore));
        }

        [UnityTest]
        public IEnumerator MagnetPullsNearbyEnergyIn()
        {
            yield return LoadGame();
            game.StartRun();
            yield return null;
            game.PowerUps.Grant(PowerUpType.Magnet);
            Collectible cell = ForceSpawnCell(game.Player.Position + new Vector2(2.5f, 0f));
            bool collected = false;
            game.Collectibles.Collected += (c, echo) => collected |= c == cell && !echo;
            yield return WaitUntilOrFail(() => collected, 2f, "magnet to bring the cell to the standing player");
        }

        [UnityTest]
        public IEnumerator ScoreDoubleDoublesPointsAndPopups()
        {
            yield return LoadGame();
            game.StartRun();
            yield return null;
            game.PowerUps.Grant(PowerUpType.ScoreDouble);
            ForceSpawnCell(game.Player.Position + new Vector2(0.2f, 0f));
            yield return null;
            yield return null;
            Assert.AreEqual(2 * game.Config.energyCellScore, game.Score);
            Assert.IsTrue(game.Feedback.IsShowingPopup("+" + 2 * game.Config.energyCellScore));
        }

        [UnityTest]
        public IEnumerator SlowTimeSlowsEverythingAndAlwaysRestores()
        {
            yield return LoadGame();
            game.StartRun();
            game.PowerUps.Grant(PowerUpType.SlowTime);
            Assert.AreEqual(game.Config.slowTimeScale, Time.timeScale);
            float duration = game.Config.GetPowerUp(PowerUpType.SlowTime).duration;
            yield return new WaitForSecondsRealtime(duration + 0.3f);
            Assert.AreEqual(1f, Time.timeScale, "restored when it ends");

            game.PowerUps.Grant(PowerUpType.SlowTime);
            game.EndRun();
            Assert.IsFalse(game.PowerUps.IsActive(PowerUpType.SlowTime), "Slow Time ends at game over");

            // The brief death slow motion then eases back to normal speed.
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.AreEqual(1f, Time.timeScale, "restored after game over");
        }

        [UnityTest]
        public IEnumerator OrbsGrantTheirPowerUpShowANameAndExpire()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false; // the wait for expiry outlasts the echo delay
            game.StartRun();
            yield return null;

            Collectible orb = game.Collectibles.SpawnPowerUpAt(PowerUpType.EchoFreeze, game.Player.Position + Vector2.right * 3f, game.ElapsedTime);
            yield return null;
            yield return null;
            Text label = GameObject.Find("OrbLabel 0").GetComponent<Text>();
            Assert.AreEqual(game.Config.GetPowerUp(PowerUpType.EchoFreeze).displayName, label.text);

            // Collect it by steering into it.
            Press(mouse.leftButton);
            PointAt(orb.Position);
            yield return WaitUntilOrFail(() => game.PowerUps.IsActive(PowerUpType.EchoFreeze), 3f, "orb pickup");
            Release(mouse.leftButton);
            Assert.IsTrue(game.Feedback.IsShowingPopup(game.Config.GetPowerUp(PowerUpType.EchoFreeze).displayName));

            // An orb that isn't collected disappears after its lifetime.
            Collectible ignored = game.Collectibles.SpawnPowerUpAt(PowerUpType.Magnet, game.Player.Position + Vector2.up * 3f, game.ElapsedTime);
            Assert.AreEqual(game.ElapsedTime + game.Config.powerUpOrbLifetime, ignored.ExpiresAt, 1e-3f);
            yield return WaitUntilOrFail(() => !ignored.IsActive, game.Config.powerUpOrbLifetime + 2f, "orb expiry");
            Assert.IsFalse(game.PowerUps.IsActive(PowerUpType.Magnet));
        }

        [UnityTest]
        public IEnumerator EnergyFillsTheMeterAndEarnsAShield()
        {
            yield return LoadGame();
            game.StartRun();
            yield return null;
            int needed = game.PowerUps.MeterTarget;
            Assert.IsNotNull(GameObject.Find("ShieldMeter"), "meter shown once the shield is unlocked");
            for (int i = 0; i < needed; i++)
            {
                Assert.IsFalse(game.PowerUps.HasShield);
                ForceSpawnCell(game.Player.Position + new Vector2(0.2f, 0f));
                yield return null;
                yield return null;
            }

            Assert.IsTrue(game.PowerUps.HasShield);
            yield return null;
            StringAssert.EndsWith("READY", GameObject.Find("ShieldMeter/Label").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator EachFinishedRunUnlocksTheNextPowerUp()
        {
            yield return LoadGame();
            game.UnlockAllPowerUps = false;
            ProgressStore.ResetAll();

            game.StartRun();
            Assert.AreEqual(0, game.PowerUps.UnlockedCount, "the first run has no power-ups");
            yield return null;
            Assert.IsNull(GameObject.Find("ShieldMeter"));

            game.EndRun();
            Assert.AreEqual(PowerUpType.Shield, game.NewlyUnlocked);
            Assert.AreEqual(1, ProgressStore.UnlockedPowerUps);
            yield return WaitUntilOrFail(() => GameObject.Find("UnlockText") != null, 3f, "unlock message");
            StringAssert.Contains(game.Config.GetPowerUp(PowerUpType.Shield).displayName, GameObject.Find("UnlockText").GetComponent<Text>().text);

            game.StartRun();
            Assert.IsTrue(game.PowerUps.IsUnlocked(PowerUpType.Shield));
            Assert.IsFalse(game.PowerUps.IsUnlocked(PowerUpType.EchoFreeze));
            game.EndRun();
            Assert.AreEqual(PowerUpType.EchoFreeze, game.NewlyUnlocked);
        }

        private static bool SameRgb(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
        }

        [UnityTest]
        public IEnumerator EchoChangesItsLookForEachPowerUpThatAffectsIt()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false;
            GameConfig c = game.Config;
            game.StartRun();
            Press(mouse.leftButton);
            PointAt(new Vector2(game.Arena.Bounds.center.x, game.Arena.Bounds.yMax - 1f));
            yield return WaitUntilOrFail(() => game.Echo.Phase == EchoPhase.Active, c.echoDelay + 5f, "echo to appear");
            Release(mouse.leftButton);
            Assert.IsTrue(SameRgb(c.echoColor, game.Echo.ShellColor), "normal echo: violet ring (dangerous)");

            // Ghost: pale, passive ring and a HARMLESS label.
            game.PowerUps.Grant(PowerUpType.GhostEcho);
            yield return null;
            yield return null;
            Text label = GameObject.Find("EchoLabel").GetComponent<Text>();
            Assert.AreEqual(EchoVisualMode.Ghost, game.Echo.VisualMode);
            Assert.IsTrue(SameRgb(c.echoGhostColor, game.Echo.ShellColor), "ghost: pale ring, no violet");
            Assert.AreEqual("HARMLESS", label.text);

            // Last moments of Ghost: the danger colour flashes back as a warning.
            bool warned = false;
            float started = Time.realtimeSinceStartup;
            while (game.PowerUps.IsActive(PowerUpType.GhostEcho))
            {
                Assert.Less(Time.realtimeSinceStartup - started, 6f);
                if (game.PowerUps.Remaining > c.ghostEndWarningSeconds)
                {
                    Assert.IsTrue(SameRgb(c.echoGhostColor, game.Echo.ShellColor), "steady pale look before the warning");
                }
                else
                {
                    warned |= SameRgb(c.echoColor, game.Echo.ShellColor);
                }

                yield return null;
            }

            Assert.IsTrue(warned, "violet flashes back before Ghost ends");
            yield return null;
            Assert.AreEqual(EchoVisualMode.Normal, game.Echo.VisualMode);
            Assert.IsTrue(SameRgb(c.echoColor, game.Echo.ShellColor), "back to the dangerous look");

            // Freeze and Ally keep the violet ring (still dangerous) but say what changed.
            game.PowerUps.Grant(PowerUpType.EchoFreeze);
            yield return null;
            yield return null;
            Assert.AreEqual(EchoVisualMode.Frozen, game.Echo.VisualMode);
            Assert.IsTrue(SameRgb(c.echoColor, game.Echo.ShellColor));
            Assert.AreEqual("FROZEN", GameObject.Find("EchoLabel").GetComponent<Text>().text);

            game.PowerUps.Grant(PowerUpType.EchoAlly);
            yield return null;
            yield return null;
            Assert.AreEqual(EchoVisualMode.Ally, game.Echo.VisualMode);
            Assert.IsTrue(SameRgb(c.echoColor, game.Echo.ShellColor));
            Assert.AreEqual("COLLECTING ENERGY", GameObject.Find("EchoLabel").GetComponent<Text>().text);
        }
    }
}
