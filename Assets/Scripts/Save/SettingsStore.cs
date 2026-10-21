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

        private const string JoystickSpeedKey = "echorun.settings.joystickspeed";
        private const string JoystickResponseKey = "echorun.settings.joystickresponse";
        private const string FixedStickKey = "echorun.settings.fixedstick";
        private const string FixedPortraitKey = "echorun.settings.fixedstick.portrait";
        private const string FixedLandscapeKey = "echorun.settings.fixedstick.landscape";
        private const string ShowFpsKey = "echorun.settings.showfps";

        public const float MinJoystickSize = 0.5f;
        public const float MaxJoystickSize = 2f;
        public const float MinJoystickSpeed = 0.7f;
        public const float MaxJoystickSpeed = 1.4f;

        /// <summary>Default fixed-stick centres, as fractions of the screen (bottom-centre in portrait, bottom-left in landscape).</summary>
        public static readonly Vector2 DefaultFixedPortrait = new Vector2(0.5f, 0.16f);
        public static readonly Vector2 DefaultFixedLandscape = new Vector2(0.13f, 0.27f);

        public const float DefaultSfxVolume = 0.8f;
        public const float DefaultMusicVolume = 0.6f;

        private static bool loaded;
        private static float sfxVolume;
        private static float musicVolume;
        private static bool vibration;
        private static bool glow;
        private static bool joystick;
        private static float joystickSize;
        private static float joystickSpeed;
        private static float joystickResponse;
        private static bool fixedStick;
        private static Vector2 fixedPortrait;
        private static Vector2 fixedLandscape;
        private static bool showFps;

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

        /// <summary>SPEED slider: multiplies the joystick's top speed (0.7–1.4, 1 = default).</summary>
        public static float JoystickSpeed
        {
            get { Load(); return joystickSpeed; }
            set
            {
                Load();
                joystickSpeed = Mathf.Clamp(value, MinJoystickSpeed, MaxJoystickSpeed);
                PlayerPrefs.SetFloat(JoystickSpeedKey, joystickSpeed);
                Changed?.Invoke();
            }
        }

        /// <summary>RESPONSE slider: 0 = gentle (small tilts stay slow), 1 = snappy (linear); 0.5 = default.</summary>
        public static float JoystickResponse
        {
            get { Load(); return joystickResponse; }
            set
            {
                Load();
                joystickResponse = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(JoystickResponseKey, joystickResponse);
                Changed?.Invoke();
            }
        }

        /// <summary>Fixed stick: always at the position chosen with MOVE instead of appearing where you touch.</summary>
        public static bool FixedStick
        {
            get { Load(); return fixedStick; }
            set { Load(); fixedStick = value; PlayerPrefs.SetInt(FixedStickKey, value ? 1 : 0); Changed?.Invoke(); }
        }

        /// <summary>Fixed-stick centre for an orientation, as a fraction of the screen (0..1 on each axis).</summary>
        public static Vector2 FixedStickPosition(bool landscape)
        {
            Load();
            return landscape ? fixedLandscape : fixedPortrait;
        }

        public static void SetFixedStickPosition(bool landscape, Vector2 normalized)
        {
            Load();
            normalized = new Vector2(Mathf.Clamp01(normalized.x), Mathf.Clamp01(normalized.y));
            if (landscape)
            {
                fixedLandscape = normalized;
            }
            else
            {
                fixedPortrait = normalized;
            }

            string key = landscape ? FixedLandscapeKey : FixedPortraitKey;
            PlayerPrefs.SetFloat(key + ".x", normalized.x);
            PlayerPrefs.SetFloat(key + ".y", normalized.y);
            Changed?.Invoke();
        }

        /// <summary>Frame-rate readout in the corner (for checking performance on a phone).</summary>
        public static bool ShowFps
        {
            get { Load(); return showFps; }
            set { Load(); showFps = value; PlayerPrefs.SetInt(ShowFpsKey, value ? 1 : 0); Changed?.Invoke(); }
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
            joystickSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(JoystickSpeedKey, 1f), MinJoystickSpeed, MaxJoystickSpeed);
            joystickResponse = Mathf.Clamp01(PlayerPrefs.GetFloat(JoystickResponseKey, 0.5f));
            fixedStick = PlayerPrefs.GetInt(FixedStickKey, 0) == 1;
            fixedPortrait = new Vector2(PlayerPrefs.GetFloat(FixedPortraitKey + ".x", DefaultFixedPortrait.x),
                PlayerPrefs.GetFloat(FixedPortraitKey + ".y", DefaultFixedPortrait.y));
            fixedLandscape = new Vector2(PlayerPrefs.GetFloat(FixedLandscapeKey + ".x", DefaultFixedLandscape.x),
                PlayerPrefs.GetFloat(FixedLandscapeKey + ".y", DefaultFixedLandscape.y));
            showFps = PlayerPrefs.GetInt(ShowFpsKey, 0) == 1;
        }
    }
}
