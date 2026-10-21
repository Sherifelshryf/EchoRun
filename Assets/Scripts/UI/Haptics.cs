using UnityEngine;

namespace EchoRun
{
    public enum HapticKind
    {
        Light,
        Medium,
        Heavy,
    }

    /// <summary>
    /// Short phone vibrations for game events. Android uses the system Vibrator with one-shot pulses (the
    /// Handheld.Vibrate fallback is ~0.5 s, too long for pickups, so it is only used for Heavy on failure).
    /// Everywhere else this does nothing. Never throws: haptics are optional.
    /// </summary>
    public static class Haptics
    {
        /// <summary>Master switch (a settings toggle comes with the Phase 5 settings panel).</summary>
        public static bool Enabled { get; set; } = true;

        // Light pulses closer together than this are dropped, so a burst of pickups doesn't buzz continuously.
        private const float MinLightInterval = 0.06f;
        private static float lastLightTime = -1f;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool initialized;
        private static AndroidJavaObject vibrator;
        private static AndroidJavaClass vibrationEffect;
        private static int sdkInt;
#endif

        public static void Play(HapticKind kind)
        {
            if (!Enabled)
            {
                return;
            }

            if (kind == HapticKind.Light)
            {
                float now = Time.unscaledTime;
                if (now - lastLightTime < MinLightInterval)
                {
                    return;
                }

                lastLightTime = now;
            }

            switch (kind)
            {
                case HapticKind.Light:
                    Vibrate(18, 70);
                    break;
                case HapticKind.Medium:
                    Vibrate(40, 160);
                    break;
                default:
                    Vibrate(110, 255);
                    break;
            }
        }

        private static void Vibrate(long milliseconds, int amplitude)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!initialized)
                {
                    initialized = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    {
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }

                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    {
                        sdkInt = version.GetStatic<int>("SDK_INT");
                    }

                    if (sdkInt >= 26)
                    {
                        vibrationEffect = new AndroidJavaClass("android.os.VibrationEffect");
                    }
                }

                if (vibrator == null)
                {
                    return;
                }

                if (vibrationEffect != null)
                {
                    using (AndroidJavaObject effect = vibrationEffect.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude))
                    {
                        vibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    vibrator.Call("vibrate", milliseconds);
                }
            }
            catch (System.Exception)
            {
                vibrator = null;
                if (amplitude >= 255)
                {
                    Handheld.Vibrate();
                }
            }
#else
            // Keeps a reference to Handheld.Vibrate in every build so Unity adds the Android VIBRATE permission.
            if (milliseconds < 0)
            {
                Handheld.Vibrate();
            }
#endif
        }
    }
}
