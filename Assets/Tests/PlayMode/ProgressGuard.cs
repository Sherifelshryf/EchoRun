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
        private float sfxVolume;
        private float musicVolume;
        private bool vibration;
        private bool glow;
        private bool joystick;
        private float joystickSize;
        private int swarmBest;
        private int mode;

        [OneTimeSetUp]
        public void SaveProgress()
        {
            unlockedPowerUps = ProgressStore.UnlockedPowerUps;
            runsCompleted = ProgressStore.RunsCompleted;
            for (int i = 0; i < bestScores.Length; i++)
            {
                bestScores[i] = ProgressStore.GetBestScore(i);
            }

            sfxVolume = SettingsStore.SfxVolume;
            musicVolume = SettingsStore.MusicVolume;
            vibration = SettingsStore.Vibration;
            glow = SettingsStore.Glow;
            joystick = SettingsStore.Joystick;
            joystickSize = SettingsStore.JoystickSize;
            swarmBest = ProgressStore.SwarmBestScore;
            mode = ProgressStore.SelectedMode;

            // Tests assume Classic with finger-follow steering, whatever the developer last played.
            ProgressStore.SelectedMode = (int)GameMode.Classic;
            SettingsStore.Joystick = false;
            SettingsStore.JoystickSize = 1f;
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

            SettingsStore.SfxVolume = sfxVolume;
            SettingsStore.MusicVolume = musicVolume;
            SettingsStore.Vibration = vibration;
            SettingsStore.Glow = glow;
            SettingsStore.Joystick = joystick;
            SettingsStore.JoystickSize = joystickSize;
            ProgressStore.SwarmBestScore = swarmBest;
            ProgressStore.SelectedMode = mode;

            ProgressStore.Save();
        }
    }
}
