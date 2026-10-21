using System.Collections.Generic;

namespace EchoRun
{
    /// <summary>How an achievement measures progress.</summary>
    public enum AchievementStat
    {
        RunsFinished,
        ClassicSurviveSeconds,
        ClassicScore,
        HardSurviveSeconds,
        TotalCells,
        TotalEchoSparks,
        ShieldBlocks,
        PowerUpsTried,
        SwarmOrbs,
        SwarmEchoesAtOnce,
        SwarmNearMisses,
        SwarmCombo,
    }

    public class Achievement
    {
        public readonly string Id;
        public readonly string Name;
        public readonly string Description;
        public readonly AchievementStat Stat;
        public readonly int Target;
        public readonly int Coins;

        /// <summary>True when the stat is a best-in-one-run value (otherwise it accumulates over all runs).</summary>
        public readonly bool PerRun;

        public Achievement(string id, string name, string description, AchievementStat stat, int target, int coins, bool perRun)
        {
            Id = id;
            Name = name;
            Description = description;
            Stat = stat;
            Target = target;
            Coins = coins;
            PerRun = perRun;
        }

        /// <summary>The cosmetic only this achievement grants, if any.</summary>
        public CosmeticItem Exclusive
        {
            get
            {
                foreach (CosmeticItem item in CosmeticCatalog.All)
                {
                    if (item.ExclusiveTo == Id)
                    {
                        return item;
                    }
                }

                return null;
            }
        }
    }

    /// <summary>The 17 achievements, easy to hard, across both modes. Each gives coins; four also give an exclusive look.</summary>
    public static class AchievementCatalog
    {
        private static readonly Achievement[] Items =
        {
            new Achievement("firstrun", "FIRST STEPS", "Finish your first run", AchievementStat.RunsFinished, 1, 20, false),
            new Achievement("survive30", "ECHO DODGER", "Survive 30 s in Classic", AchievementStat.ClassicSurviveSeconds, 30, 40, true),
            new Achievement("survive60", "MARATHON", "Survive 60 s in Classic", AchievementStat.ClassicSurviveSeconds, 60, 80, true),
            new Achievement("survive120", "ECHO MASTER", "Survive 120 s in Classic", AchievementStat.ClassicSurviveSeconds, 120, 150, true),
            new Achievement("score500", "HIGH SCORER", "Score 500 in one Classic run", AchievementStat.ClassicScore, 500, 60, true),
            new Achievement("score1500", "LEGEND", "Score 1500 in one Classic run", AchievementStat.ClassicScore, 1500, 200, true),
            new Achievement("hard45", "HARD MODE", "Survive 45 s on HARD", AchievementStat.HardSurviveSeconds, 45, 120, true),
            new Achievement("cells100", "COLLECTOR", "Collect 100 energy cells", AchievementStat.TotalCells, 100, 50, false),
            new Achievement("cells1000", "HOARDER", "Collect 1000 energy cells", AchievementStat.TotalCells, 1000, 150, false),
            new Achievement("sparks25", "ECHO ASSIST", "Let your echo catch 25 sparks", AchievementStat.TotalEchoSparks, 25, 60, false),
            new Achievement("shield", "SHIELDED", "Block an echo hit with a shield", AchievementStat.ShieldBlocks, 1, 40, false),
            new Achievement("powerups", "POWER PLAYER", "Use every power-up once", AchievementStat.PowerUpsTried, 7, 100, false),
            new Achievement("swarm5", "SWARM STARTER", "Collect 5 orbs in one Swarm run", AchievementStat.SwarmOrbs, 5, 30, true),
            new Achievement("swarm20", "SWARM SURVIVOR", "Collect 20 orbs in one Swarm run", AchievementStat.SwarmOrbs, 20, 120, true),
            new Achievement("echoes10", "CROWD CONTROL", "Have 10 echoes at once in Swarm", AchievementStat.SwarmEchoesAtOnce, 10, 80, true),
            new Achievement("nearmiss10", "CLOSE CALL", "10 near misses in one Swarm run", AchievementStat.SwarmNearMisses, 10, 80, true),
            new Achievement("combo5", "COMBO ARTIST", "Reach a x5 combo in Swarm", AchievementStat.SwarmCombo, 5, 80, true),
        };

        public static IReadOnlyList<Achievement> All => Items;

        public static Achievement Get(string id)
        {
            foreach (Achievement a in Items)
            {
                if (a.Id == id)
                {
                    return a;
                }
            }

            return null;
        }
    }
}
