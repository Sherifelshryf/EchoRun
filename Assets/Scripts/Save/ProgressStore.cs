using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Small local progress values in PlayerPrefs (non-sensitive). Saving is never required for a run to work.
    /// </summary>
    public static class ProgressStore
    {
        private const string UnlockedPowerUpsKey = "echorun.powerups.unlocked";
        private const string RunsCompletedKey = "echorun.runs.completed";
        private const string BestScoreKeyPrefix = "echorun.best.";
        private const int MaxDifficulties = 8;

        public static int UnlockedPowerUps
        {
            get => PlayerPrefs.GetInt(UnlockedPowerUpsKey, 0);
            set => PlayerPrefs.SetInt(UnlockedPowerUpsKey, Mathf.Max(0, value));
        }

        public static int RunsCompleted
        {
            get => PlayerPrefs.GetInt(RunsCompletedKey, 0);
            set => PlayerPrefs.SetInt(RunsCompletedKey, Mathf.Max(0, value));
        }

        /// <summary>Best score for a difficulty (index into GameConfig.difficulties); 0 if none yet.</summary>
        public static int GetBestScore(int difficulty)
        {
            return PlayerPrefs.GetInt(BestScoreKeyPrefix + difficulty, 0);
        }

        public static void SetBestScore(int difficulty, int score)
        {
            PlayerPrefs.SetInt(BestScoreKeyPrefix + difficulty, Mathf.Max(0, score));
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(UnlockedPowerUpsKey);
            PlayerPrefs.DeleteKey(RunsCompletedKey);
            for (int i = 0; i < MaxDifficulties; i++)
            {
                PlayerPrefs.DeleteKey(BestScoreKeyPrefix + i);
            }
            PlayerPrefs.Save();
        }
    }
}
