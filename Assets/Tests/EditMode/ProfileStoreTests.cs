using NUnit.Framework;

namespace EchoRun.Tests
{
    /// <summary>Coins, buying, equipping and stats. Each test restores the real profile afterwards.</summary>
    public class ProfileStoreTests
    {
        private string saved;

        [SetUp]
        public void Fresh()
        {
            saved = ProfileStore.Snapshot();
            ProfileStore.ResetProfile();
        }

        [TearDown]
        public void Restore()
        {
            ProfileStore.Restore(saved);
        }

        [Test]
        public void FreeItemsAreOwnedAndEquippedByDefault()
        {
            foreach (CosmeticCategory category in new[] { CosmeticCategory.OrbColor, CosmeticCategory.Trail, CosmeticCategory.Shape, CosmeticCategory.Theme })
            {
                CosmeticItem item = ProfileStore.EquippedItem(category);
                Assert.AreEqual(CosmeticCatalog.DefaultFor(category), item.Id);
                Assert.IsTrue(ProfileStore.Owns(item));
            }

            Assert.AreEqual(0, ProfileStore.Coins);
        }

        [Test]
        public void BuyingNeedsEnoughCoinsAndOnlyChargesOnce()
        {
            CosmeticItem gold = CosmeticCatalog.Get("color.gold");
            Assert.IsFalse(ProfileStore.TryBuy(gold), "can't afford");
            ProfileStore.AddCoins(100);
            Assert.IsTrue(ProfileStore.TryBuy(gold));
            Assert.AreEqual(100 - gold.Price, ProfileStore.Coins);
            Assert.IsFalse(ProfileStore.TryBuy(gold), "already owned");
            Assert.AreEqual(100 - gold.Price, ProfileStore.Coins, "not charged twice");
            Assert.IsTrue(ProfileStore.Equip(gold));
            Assert.AreEqual("color.gold", ProfileStore.Equipped(CosmeticCategory.OrbColor));
        }

        [Test]
        public void ExclusiveItemsCannotBeBoughtOnlyGranted()
        {
            CosmeticItem rainbow = CosmeticCatalog.Get("trail.rainbow");
            ProfileStore.AddCoins(10000);
            Assert.IsFalse(ProfileStore.TryBuy(rainbow));
            Assert.IsFalse(ProfileStore.Equip(rainbow), "not owned yet");
            ProfileStore.Grant(rainbow);
            Assert.IsTrue(ProfileStore.Equip(rainbow));
        }

        [Test]
        public void StatsAccumulateOrKeepTheBestAndSurviveASnapshot()
        {
            ProfileStore.AddStat(AchievementStat.TotalCells, 3);
            ProfileStore.AddStat(AchievementStat.TotalCells, 4);
            ProfileStore.RaiseStat(AchievementStat.ClassicScore, 300);
            ProfileStore.RaiseStat(AchievementStat.ClassicScore, 120);
            Assert.AreEqual(7, ProfileStore.Stat(AchievementStat.TotalCells));
            Assert.AreEqual(300, ProfileStore.Stat(AchievementStat.ClassicScore));

            string snapshot = ProfileStore.Snapshot();
            ProfileStore.ResetProfile();
            Assert.AreEqual(0, ProfileStore.Stat(AchievementStat.TotalCells));
            ProfileStore.Restore(snapshot);
            Assert.AreEqual(7, ProfileStore.Stat(AchievementStat.TotalCells));
        }

        [Test]
        public void EveryExclusiveBelongsToARealAchievementAndIdsAreUnique()
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (CosmeticItem item in CosmeticCatalog.All)
            {
                Assert.IsTrue(ids.Add(item.Id), "duplicate " + item.Id);
                if (item.ExclusiveTo != null)
                {
                    Assert.IsNotNull(AchievementCatalog.Get(item.ExclusiveTo), item.Id);
                }
            }

            Assert.GreaterOrEqual(AchievementCatalog.All.Count, 15);
        }

        [Test]
        public void RunCoinsFollowTheMediumPace()
        {
            Assert.AreEqual(30, Progression.CoinsFor(GameMode.Classic, 300));
            Assert.AreEqual(24, Progression.CoinsFor(GameMode.Swarm, 12));
        }
    }
}
