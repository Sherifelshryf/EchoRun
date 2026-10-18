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

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(UnlockedPowerUpsKey);
            PlayerPrefs.DeleteKey(RunsCompletedKey);
            PlayerPrefs.Save();
        }
    }
}
