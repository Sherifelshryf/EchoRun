using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoRun.Tests
{
    /// <summary>
    /// Sound events, the adaptive music mix and the settings panel. Batch mode has no audio output, so the tests
    /// check AudioManager's own bookkeeping (what played, layer volumes, filter) rather than the speakers.
    /// </summary>
    public class AudioAndSettingsTests
    {
        private GameManager game;
        private AudioManager sound;
        private float savedSfx;
        private float savedMusic;
        private bool savedVibration;
        private bool savedGlow;
        private float savedStickSize;
        private float savedStickSpeed;
        private float savedStickResponse;
        private bool savedFixedStick;
        private Vector2 savedFixedPortrait;
        private bool savedShowFps;

        // These tests change settings; later tests (and screenshots) must see the developer's settings again.
        [SetUp]
        public void SaveSettings()
        {
            savedSfx = SettingsStore.SfxVolume;
            savedMusic = SettingsStore.MusicVolume;
            savedVibration = SettingsStore.Vibration;
            savedGlow = SettingsStore.Glow;
            savedStickSize = SettingsStore.JoystickSize;
            savedStickSpeed = SettingsStore.JoystickSpeed;
            savedStickResponse = SettingsStore.JoystickResponse;
            savedFixedStick = SettingsStore.FixedStick;
            savedFixedPortrait = SettingsStore.FixedStickPosition(false);
            savedShowFps = SettingsStore.ShowFps;
        }

        [TearDown]
        public void RestoreSettings()
        {
            SettingsStore.SfxVolume = savedSfx;
            SettingsStore.MusicVolume = savedMusic;
            SettingsStore.Vibration = savedVibration;
            SettingsStore.Glow = savedGlow;
            SettingsStore.JoystickSize = savedStickSize;
            SettingsStore.JoystickSpeed = savedStickSpeed;
            SettingsStore.JoystickResponse = savedStickResponse;
            SettingsStore.FixedStick = savedFixedStick;
            SettingsStore.SetFixedStickPosition(false, savedFixedPortrait);
            SettingsStore.ShowFps = savedShowFps;
            SettingsStore.Save();
        }

        private IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
            Assert.IsTrue(game != null && game.enabled);
            game.PowerUpsEnabled = false;
            sound = game.Sound;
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

        private static Button ButtonAt(string path)
        {
            GameObject go = GameObject.Find(path);
            Assert.IsTrue(go != null && go.activeInHierarchy, path + " should be visible");
            return go.GetComponent<Button>();
        }

        private static bool IsShown(string path)
        {
            GameObject go = GameObject.Find(path);
            return go != null && go.activeInHierarchy;
        }

        private void CollectCellAtPlayer()
        {
            Collectible cell = game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position, game.ElapsedTime);
            if (cell == null)
            {
                game.Collectibles.EnergyCells[0].Despawn();
                game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position, game.ElapsedTime);
            }
        }

        [UnityTest]
        public IEnumerator GameEventsPlayTheirSounds()
        {
            yield return LoadGame();
            game.EchoCollisionEnabled = false;
            game.StartRun();

            // Energy cells: consecutive pickups rise in pitch.
            CollectCellAtPlayer();
            yield return WaitUntilOrFail(() => sound.TimesPlayed(Sfx.Cell) == 1, 1f, "the cell sound");
            float firstPitch = sound.LastSfxPitch;
            CollectCellAtPlayer();
            yield return WaitUntilOrFail(() => sound.TimesPlayed(Sfx.Cell) == 2, 1f, "the second cell sound");
            Assert.Greater(sound.LastSfxPitch, firstPitch * 1.03f, "combo raises the pitch");

            // 3-2-1 ticks rising in pitch, then the whoosh when the echo appears.
            yield return WaitUntilOrFail(() => game.Echo.Phase == EchoPhase.Active, game.Config.echoDelay + 2f, "the echo");
            yield return null;
            Assert.AreEqual(3, sound.TimesPlayed(Sfx.Tick), "one tick per countdown second");
            Assert.AreEqual(1, sound.TimesPlayed(Sfx.EchoArrive));

            // Power-up voices.
            game.PowerUps.UnlockedCount = game.Config.powerUpUnlockOrder.Length;
            game.PowerUps.Grant(PowerUpType.EchoFreeze);
            game.PowerUps.Grant(PowerUpType.GhostEcho);
            game.PowerUps.Grant(PowerUpType.Shield);
            Assert.AreEqual(1, sound.TimesPlayed(Sfx.Freeze));
            Assert.AreEqual(1, sound.TimesPlayed(Sfx.Ghost));
            Assert.AreEqual(1, sound.TimesPlayed(Sfx.ShieldGain));

            // Death, then the new-best sting as the panel appears (passing an earlier best mid-run plays one too).
            int stings = sound.TimesPlayed(Sfx.NewBest);
            game.EndRun();
            Assert.AreEqual(1, sound.TimesPlayed(Sfx.Death));
            if (game.IsNewBest)
            {
                yield return WaitUntilOrFail(() => sound.TimesPlayed(Sfx.NewBest) == stings + 1, 2f, "the new best sting");
            }

            // Buttons tap.
            int taps = sound.TimesPlayed(Sfx.Tap);
            var press = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            yield return WaitUntilOrFail(() => IsShown("RestartButton"), 2f, "the game over panel");
            GameObject.Find("RestartButton").GetComponent<NeonButtonFx>().OnPointerDown(press);
            Assert.AreEqual(taps + 1, sound.TimesPlayed(Sfx.Tap));
        }

        [UnityTest]
        public IEnumerator MusicAddsLayersWithTimeAndMufflesWhilePaused()
        {
            yield return LoadGame();
            SettingsStore.MusicVolume = SettingsStore.DefaultMusicVolume;
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.Greater(sound.LayerVolume(MusicLayer.Pad), 0.05f, "menu: pad playing");
            Assert.AreEqual(0f, sound.LayerVolume(MusicLayer.Drums), "menu: no drums");

            game.EchoCollisionEnabled = false;
            game.StartRun();
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.Greater(sound.LayerVolume(MusicLayer.Bass), 0.05f, "run: bass comes in");
            Assert.AreEqual(0f, sound.LayerVolume(MusicLayer.Drums), 1e-4f, "no drums yet");

            yield return WaitUntilOrFail(() => game.ElapsedTime > 9f, 12f, "the run to build up");
            Assert.Greater(sound.LayerVolume(MusicLayer.Drums), 0f, "drums join as the run goes on");
            Assert.AreEqual(0f, sound.LayerVolume(MusicLayer.Arp), 1e-4f, "arp only later");

            game.Pause();
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Less(sound.MusicCutoff, 1500f, "paused music is muffled");
            Assert.AreEqual(1f, sound.MusicPitch, 1e-3f, "pause doesn't bend pitch");

            game.Resume();
            yield return WaitUntilOrFail(() => game.State == RunState.Playing, 4f, "play to continue");
            Assert.AreEqual(1, sound.TimesPlayed(Sfx.Go));
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Greater(sound.MusicCutoff, 15000f, "unmuffled after resuming");

            // Music volume 0 silences every layer.
            SettingsStore.MusicVolume = 0f;
            yield return new WaitForSecondsRealtime(1.6f);
            foreach (MusicLayer layer in Enum.GetValues(typeof(MusicLayer)))
            {
                Assert.AreEqual(0f, sound.LayerVolume(layer), 1e-4f, layer + " silent at music volume 0");
            }
        }

        [UnityTest]
        public IEnumerator SettingsPanelChangesAndRemembersSettings()
        {
            yield return LoadGame();
            SettingsStore.SfxVolume = 0.8f;
            SettingsStore.Vibration = true;
            SettingsStore.Glow = true;

            // From the menu: the gear opens settings over the menu, DONE brings the menu back.
            ButtonAt("UI/SafeArea/MenuPanel/SettingsButton").onClick.Invoke();
            Assert.IsTrue(IsShown("UI/SafeArea/SettingsPanel"));
            Assert.IsFalse(IsShown("UI/SafeArea/MenuPanel"), "menu hidden behind settings");

            Slider sfx = GameObject.Find("SOUNDSlider").GetComponent<Slider>();
            Assert.AreEqual(0.8f, sfx.value, 1e-4f, "slider shows the stored value");
            sfx.value = 0.25f;
            Assert.AreEqual(0.25f, SettingsStore.SfxVolume, 1e-4f);

            ButtonAt("VIBRATIONToggle").onClick.Invoke();
            Assert.IsFalse(SettingsStore.Vibration);
            Assert.IsFalse(Haptics.Enabled, "vibration off silences haptics");

            ButtonAt("GLOWToggle").onClick.Invoke();
            Assert.IsFalse(SettingsStore.Glow);
            Assert.IsFalse(game.GameCamera.GetUniversalAdditionalCameraData().renderPostProcessing, "glow off disables post-processing");

            // SHOW FPS puts a frame-rate readout in the corner.
            ButtonAt("SHOW FPSToggle").onClick.Invoke();
            Assert.IsTrue(SettingsStore.ShowFps);
            yield return null;
            Assert.IsTrue(IsShown("UI/SafeArea/FpsText"));

            // CONTROLS tab.
            ButtonAt("UI/SafeArea/SettingsPanel/Tab CONTROLS").onClick.Invoke();
            Assert.IsFalse(IsShown("UI/SafeArea/SettingsPanel/GeneralTab"));
            Assert.IsTrue(IsShown("UI/SafeArea/SettingsPanel/ControlsTab"));

            // SPEED and RESPONSE.
            GameObject.Find("SPEEDSlider").GetComponent<Slider>().value = 1.2f;
            Assert.AreEqual(1.2f, SettingsStore.JoystickSpeed, 1e-4f);
            StringAssert.Contains("120%", GameObject.Find("Card SPEED/Value").GetComponent<Text>().text);
            GameObject.Find("RESPONSESlider").GetComponent<Slider>().value = 1f;
            Assert.AreEqual(1f, SettingsStore.JoystickResponse, 1e-4f);
            Assert.AreEqual("SNAPPY", GameObject.Find("Card RESPONSE/Value").GetComponent<Text>().text);

            // STICK SIZE scales the joystick and shows a percentage.
            SettingsStore.JoystickSize = 1f;
            float normalRadius = game.Player.JoystickRadiusPixels;
            Slider stickSize = GameObject.Find("STICK SIZESlider").GetComponent<Slider>();
            stickSize.value = 1.5f;
            Assert.AreEqual(1.5f, SettingsStore.JoystickSize, 1e-4f);
            Assert.AreEqual(normalRadius * 1.5f, game.Player.JoystickRadiusPixels, 0.5f, "the stick grows with the setting");
            StringAssert.Contains("150%", GameObject.Find("Card STICK SIZE/Value").GetComponent<Text>().text);
            stickSize.value = 0.1f;
            Assert.AreEqual(SettingsStore.MinJoystickSize, SettingsStore.JoystickSize, 1e-4f, "clamped to the minimum");

            ButtonAt("UI/SafeArea/SettingsPanel/DoneButton").onClick.Invoke();
            Assert.IsFalse(IsShown("UI/SafeArea/SettingsPanel"));
            Assert.IsTrue(IsShown("UI/SafeArea/MenuPanel"));

            // From the pause menu; a state change (resume) closes settings.
            game.StartRun();
            game.Pause();
            yield return null;
            ButtonAt("UI/SafeArea/PausePanel/SettingsButton").onClick.Invoke();
            Assert.IsTrue(IsShown("UI/SafeArea/SettingsPanel"));
            Assert.IsFalse(IsShown("UI/SafeArea/PausePanel"));
            game.Resume();
            Assert.IsFalse(IsShown("UI/SafeArea/SettingsPanel"), "resuming closes settings");

            // The JOYSTICK switch is Classic-only: hidden in Swarm, which always uses the stick.
            game.ReturnToMenu();
            ButtonAt("UI/SafeArea/MenuPanel/SettingsButton").onClick.Invoke();
            Assert.IsTrue(IsShown("UI/SafeArea/SettingsPanel/ControlsTab/Card JOYSTICK"));
            ButtonAt("UI/SafeArea/SettingsPanel/DoneButton").onClick.Invoke();
            game.SetGameMode(GameMode.Swarm);
            ButtonAt("UI/SafeArea/MenuPanel/SettingsButton").onClick.Invoke();
            Assert.IsFalse(IsShown("UI/SafeArea/SettingsPanel/ControlsTab/Card JOYSTICK"));
            Assert.IsTrue(IsShown("UI/SafeArea/SettingsPanel/ControlsTab/Card FIXED STICK"));
            ButtonAt("UI/SafeArea/SettingsPanel/DoneButton").onClick.Invoke();
            game.SetGameMode(GameMode.Classic);

            // Remembered after reloading the scene.
            yield return LoadGame();
            Slider reloaded = null;
            foreach (Slider slider in Object.FindObjectsByType<Slider>(FindObjectsInactive.Include))
            {
                if (slider.name == "SOUNDSlider")
                {
                    reloaded = slider;
                }
            }

            Assert.IsNotNull(reloaded);
            Assert.AreEqual(0.25f, reloaded.value, 1e-4f, "sound volume remembered");
            Assert.IsFalse(game.GameCamera.GetUniversalAdditionalCameraData().renderPostProcessing, "glow setting applied on load");
        }
    }
}
