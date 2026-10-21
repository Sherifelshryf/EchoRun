using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Coins and achievements. Watches game events (pickups, power-ups, shields, Swarm echoes, near misses and
    /// combos), keeps progress stats in ProfileStore, awards achievement rewards (coins, and four exclusive looks)
    /// the moment they are earned, and pays coins for each finished run (Classic: score / 10; Swarm: score x 2).
    /// Owned and ticked by GameManager; it never changes gameplay.
    /// </summary>
    public class Progression
    {
        private readonly GameManager game;
        private int shownSecond = -1;
        private int swarmOrbs;
        private int nearMisses;
        private RunState lastState;

        /// <summary>An achievement was just earned (rewards already given).</summary>
        public event Action<Achievement> AchievementUnlocked;

        /// <summary>Coins paid for the run that just ended (shown on the game over screen).</summary>
        public int CoinsThisRun { get; private set; }

        public Progression(GameManager gameManager)
        {
            game = gameManager;
            game.PickupCollected += OnPickupCollected;
            game.StateChanged += OnStateChanged;
            game.PowerUps.Activated += OnPowerUpActivated;
            game.PowerUps.ShieldUsed += OnShieldUsed;
            game.Swarm.EchoActivated += OnSwarmEchoActivated;
            game.Swarm.NearMiss += OnNearMiss;
            game.Swarm.ComboChanged += OnComboChanged;
            lastState = game.State;
        }

        /// <summary>Coins a finished run pays.</summary>
        public static int CoinsFor(GameMode mode, int score)
        {
            return mode == GameMode.Swarm ? score * 2 : score / 10;
        }

        /// <summary>Per-frame check for time-based goals (once per run second).</summary>
        public void Tick()
        {
            if (game.State != RunState.Playing || game.Mode != GameMode.Classic)
            {
                return;
            }

            int second = Mathf.FloorToInt(game.ElapsedTime);
            if (second == shownSecond)
            {
                return;
            }

            shownSecond = second;
            ProfileStore.RaiseStat(AchievementStat.ClassicSurviveSeconds, second);
            int hardest = game.Config.difficulties != null ? game.Config.difficulties.Length - 1 : 0;
            if (game.DifficultyIndex == hardest && hardest > 0)
            {
                ProfileStore.RaiseStat(AchievementStat.HardSurviveSeconds, second);
            }

            CheckAchievements();
        }

        private void OnPickupCollected(Collectible pickup, bool byEcho, int points)
        {
            if (game.Mode == GameMode.Swarm)
            {
                if (pickup.Type == CollectibleType.EnergyCell)
                {
                    swarmOrbs++;
                    ProfileStore.RaiseStat(AchievementStat.SwarmOrbs, swarmOrbs);
                    CheckAchievements();
                }

                return;
            }

            if (pickup.Type == CollectibleType.EnergyCell && !byEcho)
            {
                ProfileStore.AddStat(AchievementStat.TotalCells, 1);
            }
            else if (pickup.Type == CollectibleType.ResonanceSpark && byEcho)
            {
                ProfileStore.AddStat(AchievementStat.TotalEchoSparks, 1);
            }

            ProfileStore.RaiseStat(AchievementStat.ClassicScore, game.Score);
            CheckAchievements();
        }

        private void OnPowerUpActivated(PowerUpType type)
        {
            ProfileStore.MarkPowerUpUsed(type);
            CheckAchievements();
        }

        private void OnShieldUsed()
        {
            ProfileStore.AddStat(AchievementStat.ShieldBlocks, 1);
            CheckAchievements();
        }

        private void OnSwarmEchoActivated(EchoPlayback echo)
        {
            ProfileStore.RaiseStat(AchievementStat.SwarmEchoesAtOnce, game.Swarm.ActiveCount);
            CheckAchievements();
        }

        private void OnNearMiss()
        {
            nearMisses++;
            ProfileStore.RaiseStat(AchievementStat.SwarmNearMisses, nearMisses);
            CheckAchievements();
        }

        private void OnComboChanged(int combo)
        {
            ProfileStore.RaiseStat(AchievementStat.SwarmCombo, combo);
            CheckAchievements();
        }

        private void OnStateChanged(RunState state)
        {
            bool newRun = state == RunState.Playing && lastState != RunState.Resuming;
            if (newRun)
            {
                shownSecond = -1;
                swarmOrbs = 0;
                nearMisses = 0;
                CoinsThisRun = 0;
            }

            if (state == RunState.GameOver)
            {
                ProfileStore.AddStat(AchievementStat.RunsFinished, 1);
                if (game.Mode == GameMode.Classic)
                {
                    ProfileStore.RaiseStat(AchievementStat.ClassicScore, game.Score);
                }

                CoinsThisRun = CoinsFor(game.Mode, game.Score);
                ProfileStore.AddCoins(CoinsThisRun);
                CheckAchievements();
                ProfileStore.Save();
            }

            lastState = state;
        }

        /// <summary>Awards every achievement whose stat has reached its target.</summary>
        public void CheckAchievements()
        {
            IReadOnlyList<Achievement> all = AchievementCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                Achievement achievement = all[i];
                if (ProfileStore.Stat(achievement.Stat) < achievement.Target || !ProfileStore.AddAchievement(achievement.Id))
                {
                    continue;
                }

                ProfileStore.AddCoins(achievement.Coins);
                CosmeticItem exclusive = achievement.Exclusive;
                if (exclusive != null)
                {
                    ProfileStore.Grant(exclusive);
                }

                AchievementUnlocked?.Invoke(achievement);
            }
        }
    }
}
