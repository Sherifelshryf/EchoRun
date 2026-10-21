using System;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Player settings in PlayerPrefs: effect and music volume, vibration and glow. Values are cached after the
    /// first read, so hot paths (haptics, audio) can read them every call. Changed fires on every set.
    /// </summary>
    public static class SettingsStore
    {
        private const string SfxKey = "echorun.settings.sfx";
        private const string MusicKey = "echorun.settings.music";
        private const string VibrationKey = "echorun.settings.vibration";
        private const string GlowKey = "echorun.settings.glow";
        private const string JoystickKey = "echorun.settings.joystick";
        private const string JoystickSizeKey = "echorun.settings.joysticksize";

        public const float MinJoystickSize = 0.5f;
        public const float MaxJoystickSize = 2f;

        public const float DefaultSfxVolume = 0.8f;
        public const float DefaultMusicVolume = 0.6f;

        private static bool loaded;
        private static float sfxVolume;
        private static float musicVolume;
        private static bool vibration;
        private static bool glow;
        private static bool joystick;
        private static float joystickSize;

        public static event Action Changed;

        public static float SfxVolume
        {
            get { Load(); return sfxVolume; }
            set { Load(); sfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, sfxVolume); Changed?.Invoke(); }
        }

        public static float MusicVolume
        {
            get { Load(); return musicVolume; }
            set { Load(); musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, musicVolume); Changed?.Invoke(); }
        }

        public static bool Vibration
        {
            get { Load(); return vibration; }
            set { Load(); vibration = value; PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0); Changed?.Invoke(); }
        }

        /// <summary>Bloom/vignette post-processing (off saves battery on weak phones).</summary>
        public static bool Glow
        {
            get { Load(); return glow; }
            set { Load(); glow = value; PlayerPrefs.SetInt(GlowKey, value ? 1 : 0); Changed?.Invoke(); }
        }

        /// <summary>Classic steering: floating joystick instead of finger-follow (Swarm always uses the joystick).</summary>
        public static bool Joystick
        {
            get { Load(); return joystick; }
            set { Load(); joystick = value; PlayerPrefs.SetInt(JoystickKey, value ? 1 : 0); Changed?.Invoke(); }
        }

        /// <summary>Joystick size multiplier (0.5–2, 1 = default), from the STICK SIZE slider.</summary>
        public static float JoystickSize
        {
            get { Load(); return joystickSize; }
            set
            {
                Load();
                joystickSize = Mathf.Clamp(value, MinJoystickSize, MaxJoystickSize);
                PlayerPrefs.SetFloat(JoystickSizeKey, joystickSize);
                Changed?.Invoke();
            }
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        /// <summary>Forgets the cache so the next read comes from PlayerPrefs (for tests that restore prefs).</summary>
        public static void Reload()
        {
            loaded = false;
            Changed?.Invoke();
        }

        private static void Load()
        {
            if (loaded)
            {
                return;
            }

            loaded = true;
            sfxVolume = PlayerPrefs.GetFloat(SfxKey, DefaultSfxVolume);
            musicVolume = PlayerPrefs.GetFloat(MusicKey, DefaultMusicVolume);
            vibration = PlayerPrefs.GetInt(VibrationKey, 1) == 1;
            glow = PlayerPrefs.GetInt(GlowKey, 1) == 1;
            joystick = PlayerPrefs.GetInt(JoystickKey, 0) == 1;
            joystickSize = Mathf.Clamp(PlayerPrefs.GetFloat(JoystickSizeKey, 1f), MinJoystickSize, MaxJoystickSize);
        }
    }
}
