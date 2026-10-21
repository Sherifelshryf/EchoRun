namespace EchoRun
{
    /// <summary>
    /// Reuses the strings for numbers and clock times shown in the HUD, so ticking scores and timers don't make
    /// garbage (each value's string is built once, the first time it is shown).
    /// </summary>
    public static class TextCache
    {
        private const int MaxNumber = 10000;
        private const int MaxSeconds = 6000;
        private static readonly string[] Numbers = new string[MaxNumber];
        private static readonly string[] Clocks = new string[MaxSeconds];

        public static string Number(int value)
        {
            if (value < 0 || value >= MaxNumber)
            {
                return value.ToString();
            }

            return Numbers[value] ?? (Numbers[value] = value.ToString());
        }

        /// <summary>"m:ss".</summary>
        public static string Clock(int seconds)
        {
            if (seconds < 0 || seconds >= MaxSeconds)
            {
                return string.Format("{0}:{1:00}", seconds / 60, seconds % 60);
            }

            return Clocks[seconds] ?? (Clocks[seconds] = string.Format("{0}:{1:00}", seconds / 60, seconds % 60));
        }
    }
}
