using NUnit.Framework;

namespace EchoRun.Tests
{
    /// <summary>
    /// Saves the locally stored progress before the PlayMode tests and restores it afterwards, so running the
    /// tests never changes what the developer sees when playtesting in the Editor.
    /// </summary>
    [SetUpFixture]
    public class ProgressGuard
    {
        private int unlockedPowerUps;
        private int runsCompleted;
        private readonly int[] bestScores = new int[8];

        [OneTimeSetUp]
        public void SaveProgress()
        {
            unlockedPowerUps = ProgressStore.UnlockedPowerUps;
            runsCompleted = ProgressStore.RunsCompleted;
            for (int i = 0; i < bestScores.Length; i++)
            {
                bestScores[i] = ProgressStore.GetBestScore(i);
            }
        }

        [OneTimeTearDown]
        public void RestoreProgress()
        {
            ProgressStore.UnlockedPowerUps = unlockedPowerUps;
            ProgressStore.RunsCompleted = runsCompleted;
            for (int i = 0; i < bestScores.Length; i++)
            {
                ProgressStore.SetBestScore(i, bestScores[i]);
            }

            ProgressStore.Save();
        }
    }
}
