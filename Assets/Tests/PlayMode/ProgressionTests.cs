using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoRun.Tests
{
    /// <summary>Coins, achievements, the shop and cosmetics, and the Swarm extras (near miss, combo, clear orb).</summary>
    public class ProgressionTests
    {
        private GameManager game;
        private string savedProfile;

        [SetUp]
        public void FreshProfile()
        {
            savedProfile = ProfileStore.Snapshot();
            ProfileStore.ResetProfile();
        }

        [TearDown]
        public void RestoreProfile()
        {
            ProfileStore.Restore(savedProfile);
            ProgressStore.SelectedMode = (int)GameMode.Classic;
        }

        private IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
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

        private static bool IsShown(string path)
        {
            GameObject go = GameObject.Find(path);
            return go != null && go.activeInHierarchy;
        }

        private void CollectCellNow()
        {
            foreach (Collectible cell in game.Collectibles.EnergyCells)
            {
                if (cell.IsActive)
                {
                    cell.Despawn();
                }
            }

            game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position, game.ElapsedTime);
        }

        [UnityTest]
        public IEnumerator FinishingARunPaysCoinsAndEarnsAchievementsWithAToast()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false;
            game.StartRun();
            for (int i = 0; i < 3; i++)
            {
                int before = game.Score;
                CollectCellNow();
                yield return WaitUntilOrFail(() => game.Score > before, 1f, "a cell");
            }

            Assert.AreEqual(3, ProfileStore.Stat(AchievementStat.TotalCells));
            int score = game.Score;
            game.EndRun();
            Assert.AreEqual(Progression.CoinsFor(GameMode.Classic, score), game.Progression.CoinsThisRun);
            Assert.IsTrue(ProfileStore.HasAchievement("firstrun"));
            Assert.AreEqual(game.Progression.CoinsThisRun + AchievementCatalog.Get("firstrun").Coins, ProfileStore.Coins);

            ToastView toast = Object.FindAnyObjectByType<ToastView>(FindObjectsInactive.Include);
            Assert.IsTrue(toast.IsShowing);
            Assert.AreEqual("FIRST STEPS", toast.ShownName);

            yield return WaitUntilOrFail(() => IsShown("UI/SafeArea/GameOverPanel"), 2f, "the game over panel");
            Assert.AreEqual("+" + game.Progression.CoinsThisRun + " COINS", GameObject.Find("GameOverPanel/CoinsEarned").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator PassingTheBestMidRunIsAnnouncedOnce()
        {
            yield return LoadGame();
            int savedBest = ProgressStore.GetBestScore(game.DifficultyIndex);
            try
            {
                ProgressStore.SetBestScore(game.DifficultyIndex, game.Config.energyCellScore + 5);
                int announced = 0;
                game.NewBestReached += () => announced++;
                game.EchoCollisionEnabled = false;
                game.StartRun();
                for (int i = 0; i < 3; i++)
                {
                    int before = game.Score;
                    CollectCellNow();
                    yield return WaitUntilOrFail(() => game.Score > before, 1f, "a cell");
                    Assert.AreEqual(i == 0 ? 0 : 1, announced, "announced once, when the old best is passed");
                }

                yield return WaitUntilOrFail(() => game.Feedback.IsShowingPopup("NEW BEST!"), 1f, "the NEW BEST popup");
            }
            finally
            {
                ProgressStore.SetBestScore(game.DifficultyIndex, savedBest);
                ProgressStore.Save();
            }
        }

        [UnityTest]
        public IEnumerator ShopBuysEquipsAndDressesThePlayerAndArena()
        {
            yield return LoadGame();
            ProfileStore.AddCoins(1000);
            GameObject.Find("UI/SafeArea/MenuPanel/ShopButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(IsShown("UI/SafeArea/ShopPanel"));
            Assert.IsFalse(IsShown("UI/SafeArea/MenuPanel"));
            Assert.AreEqual("1000", GameObject.Find("ShopPanel/Coins/Value").GetComponent<Text>().text);
            ShopController shop = Object.FindAnyObjectByType<ShopController>();

            ShopCard gold = GameObject.Find("Card color.gold").GetComponent<ShopCard>();
            gold.Button.onClick.Invoke();
            Assert.AreEqual("color.gold", ProfileStore.Equipped(CosmeticCategory.OrbColor), "bought and equipped");
            Assert.AreEqual(1000 - gold.Item.Price, ProfileStore.Coins);
            Assert.AreEqual("EQUIPPED", gold.Status);

            // The equipped colour, trail, shape and theme are applied.
            shop.ShowCategory(CosmeticCategory.Trail);
            GameObject.Find("Card trail.comet").GetComponent<ShopCard>().Button.onClick.Invoke();
            shop.ShowCategory(CosmeticCategory.Theme);
            GameObject.Find("Card theme.sunset").GetComponent<ShopCard>().Button.onClick.Invoke();
            game.StartRun();
            yield return null;
            var body = game.Player.transform.Find("Body").GetComponent<SpriteRenderer>();
            Assert.AreEqual(gold.Item.Color.r, body.color.r, 0.01f, "orb colour");
            Assert.AreEqual(0.5f, game.Player.GetComponent<TrailRenderer>().time, 0.01f, "comet trail");
            Assert.AreEqual(CosmeticCatalog.Get("theme.sunset").Background.r, game.GameCamera.backgroundColor.r, 0.01f, "theme");
            game.ReturnToMenu();

            // Exclusive items only come from achievements; unaffordable ones say how much more is needed.
            GameObject.Find("UI/SafeArea/MenuPanel/ShopButton").GetComponent<Button>().onClick.Invoke();
            shop.ShowCategory(CosmeticCategory.Trail);
            ShopCard rainbow = GameObject.Find("Card trail.rainbow").GetComponent<ShopCard>();
            rainbow.Button.onClick.Invoke();
            Assert.IsFalse(ProfileStore.Owns(rainbow.Item));
            StringAssert.StartsWith("UNLOCK:", GameObject.Find("ShopPanel/Message").GetComponent<Text>().text);
            ProfileStore.AddCoins(-ProfileStore.Coins);
            GameObject.Find("Card trail.sparkle").GetComponent<ShopCard>().Button.onClick.Invoke();
            StringAssert.StartsWith("NEED", GameObject.Find("ShopPanel/Message").GetComponent<Text>().text);
            GameObject.Find("ShopPanel/BackButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(IsShown("UI/SafeArea/MenuPanel"));
        }

        [UnityTest]
        public IEnumerator AchievementsScreenShowsProgress()
        {
            yield return LoadGame();
            ProfileStore.AddStat(AchievementStat.TotalCells, 50);
            GameObject.Find("UI/SafeArea/MenuPanel/AchievementsButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(IsShown("UI/SafeArea/AchievementsPanel"));
            Assert.AreEqual("50 / 100", GameObject.Find("Row cells100/Progress").GetComponent<Text>().text);
            Assert.AreEqual("0 / " + AchievementCatalog.All.Count, GameObject.Find("AchievementsPanel/Summary").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator SwarmNearMissComboAndClearOrb()
        {
            yield return LoadGame();
            game.SetGameMode(GameMode.Swarm);
            game.EchoCollisionEnabled = false;
            game.StartRun();
            yield return null;

            // Combo: two orbs in quick succession; the second counts double.
            CollectCellNow();
            yield return WaitUntilOrFail(() => game.Score == 1, 1f, "the first orb");
            CollectCellNow();
            yield return WaitUntilOrFail(() => game.Score >= 3, 1f, "the second orb");
            Assert.AreEqual(2, game.Swarm.Combo);
            Assert.AreEqual(3, game.Score, "1 + 2 with the x2 combo");
            yield return WaitUntilOrFail(() => IsShown("UI/SafeArea/HUD/Bar/Combo"), 0.5f, "the combo in the HUD");

            // Near miss: stand clear while the echoes appear at the start point, then brush past them.
            game.Player.ResetTo(new Vector2(2.5f, 0f));
            // The second echo is queued swarmEchoMinGap behind the first.
            yield return WaitUntilOrFail(() => game.Swarm.ActiveCount == 2,
                game.Config.swarmEchoWarnSeconds + game.Config.swarmEchoMinGap + 1f, "the echoes");
            yield return null;
            int nearMisses = 0;
            game.Swarm.NearMiss += () => nearMisses++;
            int scoreBefore = game.Score;
            game.Player.ResetTo(new Vector2(0.75f, 0f));
            yield return WaitUntilOrFail(() => nearMisses > 0, 1f, "a near miss");
            Assert.Greater(game.Score, scoreBefore, "a near miss scores");
            Assert.AreEqual(game.State, RunState.Playing);

            // Clear orb: removes the oldest echo.
            int active = game.Swarm.ActiveCount;
            game.Collectibles.SpawnPowerUpAt(PowerUpType.ClearEcho, game.Player.Position, game.ElapsedTime);
            yield return WaitUntilOrFail(() => game.Swarm.ActiveCount == active - 1, 1f, "an echo to be cleared");
            game.EndRun();
            Assert.Greater(ProfileStore.Stat(AchievementStat.SwarmNearMisses), 0);
            Assert.AreEqual(2, ProfileStore.Stat(AchievementStat.SwarmCombo));
        }
    }
}
