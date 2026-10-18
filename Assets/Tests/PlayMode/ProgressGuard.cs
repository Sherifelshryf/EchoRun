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

        [OneTimeSetUp]
        public void SaveProgress()
        {
            unlockedPowerUps = ProgressStore.UnlockedPowerUps;
            runsCompleted = ProgressStore.RunsCompleted;
        }

        [OneTimeTearDown]
        public void RestoreProgress()
        {
            ProgressStore.UnlockedPowerUps = unlockedPowerUps;
            ProgressStore.RunsCompleted = runsCompleted;
            ProgressStore.Save();
        }
    }
}
