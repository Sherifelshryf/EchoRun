using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// The player's collection: coins, owned and equipped cosmetics, unlocked achievements and progress stats.
    /// Stored as one JSON string in PlayerPrefs (easy to snapshot and restore, e.g. by tests). Cached after the
    /// first read; Changed fires after every change.
    /// </summary>
    public static class ProfileStore
    {
        private const string Key = "echorun.profile";
        private static readonly int StatCount = Enum.GetValues(typeof(AchievementStat)).Length;

        [Serializable]
        private class Data
        {
            public int coins;
            public List<string> owned = new List<string>();
            public string color = CosmeticCatalog.DefaultColor;
            public string trail = CosmeticCatalog.DefaultTrail;
            public string shape = CosmeticCatalog.DefaultShape;
            public string theme = CosmeticCatalog.DefaultTheme;
            public List<string> achievements = new List<string>();
            public int[] stats = new int[0];
            public int powerUpMask;
        }

        private static Data data;

        public static event Action Changed;

        public static int Coins => Load().coins;

        public static void AddCoins(int amount)
        {
            if (amount == 0)
            {
                return;
            }

            Load().coins = Mathf.Max(0, data.coins + amount);
            Commit();
        }

        public static bool Owns(CosmeticItem item)
        {
            return item.IsFree || Load().owned.Contains(item.Id);
        }

        /// <summary>Buys an item for coins. False if it is exclusive, already owned, or unaffordable.</summary>
        public static bool TryBuy(CosmeticItem item)
        {
            Load();
            if (item.ExclusiveTo != null || Owns(item) || data.coins < item.Price)
            {
                return false;
            }

            data.coins -= item.Price;
            data.owned.Add(item.Id);
            Commit();
            return true;
        }

        /// <summary>Gives an item without paying (achievement rewards).</summary>
        public static void Grant(CosmeticItem item)
        {
            if (!Load().owned.Contains(item.Id))
            {
                data.owned.Add(item.Id);
                Commit();
            }
        }

        public static string Equipped(CosmeticCategory category)
        {
            Load();
            switch (category)
            {
                case CosmeticCategory.OrbColor:
                    return data.color;
                case CosmeticCategory.Trail:
                    return data.trail;
                case CosmeticCategory.Shape:
                    return data.shape;
                default:
                    return data.theme;
            }
        }

        public static CosmeticItem EquippedItem(CosmeticCategory category)
        {
            return CosmeticCatalog.Get(Equipped(category)) ?? CosmeticCatalog.Get(CosmeticCatalog.DefaultFor(category));
        }

        /// <summary>Equips an owned item. False if not owned.</summary>
        public static bool Equip(CosmeticItem item)
        {
            if (!Owns(item))
            {
                return false;
            }

            switch (item.Category)
            {
                case CosmeticCategory.OrbColor:
                    data.color = item.Id;
                    break;
                case CosmeticCategory.Trail:
                    data.trail = item.Id;
                    break;
                case CosmeticCategory.Shape:
                    data.shape = item.Id;
                    break;
                default:
                    data.theme = item.Id;
                    break;
            }

            Commit();
            return true;
        }

        public static bool HasAchievement(string id)
        {
            return Load().achievements.Contains(id);
        }

        /// <summary>Marks an achievement earned. False if it already was.</summary>
        public static bool AddAchievement(string id)
        {
            if (Load().achievements.Contains(id))
            {
                return false;
            }

            data.achievements.Add(id);
            Commit();
            return true;
        }

        public static int AchievementCount => Load().achievements.Count;

        public static int Stat(AchievementStat stat)
        {
            int[] stats = Load().stats;
            int i = (int)stat;
            return i < stats.Length ? stats[i] : 0;
        }

        /// <summary>Adds to an accumulating stat (no save; call Save at the end of a run).</summary>
        public static void AddStat(AchievementStat stat, int amount)
        {
            EnsureStats();
            data.stats[(int)stat] += amount;
        }

        /// <summary>Raises a best-in-one-run stat if the new value is higher (no save).</summary>
        public static void RaiseStat(AchievementStat stat, int value)
        {
            EnsureStats();
            data.stats[(int)stat] = Mathf.Max(data.stats[(int)stat], value);
        }

        /// <summary>Records that a power-up was used; returns how many different ones have been used.</summary>
        public static int MarkPowerUpUsed(PowerUpType type)
        {
            EnsureStats();
            data.powerUpMask |= 1 << (int)type;
            int count = 0;
            for (int mask = data.powerUpMask; mask != 0; mask &= mask - 1)
            {
                count++;
            }

            data.stats[(int)AchievementStat.PowerUpsTried] = count;
            return count;
        }

        public static void Save()
        {
            Commit();
        }

        /// <summary>The whole profile as text (tests snapshot it and restore it afterwards).</summary>
        public static string Snapshot()
        {
            return JsonUtility.ToJson(Load());
        }

        public static void Restore(string json)
        {
            data = string.IsNullOrEmpty(json) ? new Data() : JsonUtility.FromJson<Data>(json) ?? new Data();
            Commit();
        }

        /// <summary>Clears everything (tests start from a fresh profile with this).</summary>
        public static void ResetProfile()
        {
            Restore(null);
        }

        private static Data Load()
        {
            if (data != null)
            {
                return data;
            }

            string json = PlayerPrefs.GetString(Key, string.Empty);
            try
            {
                data = string.IsNullOrEmpty(json) ? new Data() : JsonUtility.FromJson<Data>(json);
            }
            catch (ArgumentException)
            {
                data = null;
            }

            data = data ?? new Data();
            return data;
        }

        private static void EnsureStats()
        {
            if (Load().stats == null || data.stats.Length < StatCount)
            {
                var stats = new int[StatCount];
                if (data.stats != null)
                {
                    Array.Copy(data.stats, stats, data.stats.Length);
                }

                data.stats = stats;
            }
        }

        private static void Commit()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Load()));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
