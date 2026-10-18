using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Fixed-capacity ring buffer of timestamped world positions. Sampling is time-based (a minimum
    /// interval between samples), and lookups interpolate linearly between the two samples around
    /// the requested time, so playback is independent of frame rate. Memory never grows.
    /// </summary>
    public class EchoRecorder
    {
        private readonly float[] times;
        private readonly Vector2[] positions;
        private readonly float minInterval;
        private int start;
        private int count;

        public EchoRecorder(int capacity, float minSampleInterval)
        {
            capacity = Mathf.Max(2, capacity);
            times = new float[capacity];
            positions = new Vector2[capacity];
            minInterval = Mathf.Max(0f, minSampleInterval);
        }

        /// <summary>Capacity that always covers <paramref name="delay"/> plus <paramref name="bufferSeconds"/> of history.</summary>
        public static int CapacityFor(float delay, float bufferSeconds, float sampleInterval)
        {
            return Mathf.CeilToInt((Mathf.Max(0f, delay) + Mathf.Max(0f, bufferSeconds)) / Mathf.Max(0.001f, sampleInterval)) + 2;
        }

        public int Count => count;
        public int Capacity => times.Length;
        public float OldestTime => count > 0 ? times[start] : 0f;
        public float NewestTime => count > 0 ? times[Index(count - 1)] : 0f;

        /// <summary>Time of the sample at a logical index (0 = oldest).</summary>
        public float TimeAt(int index)
        {
            return times[Index(index)];
        }

        /// <summary>Position of the sample at a logical index (0 = oldest).</summary>
        public Vector2 PositionAt(int index)
        {
            return positions[Index(index)];
        }

        /// <summary>First logical index whose time is strictly after <paramref name="time"/>; Count if none.</summary>
        public int FirstIndexAfter(float time)
        {
            int lo = 0;
            int hi = count;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (times[Index(mid)] <= time)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            return lo;
        }

        public void Clear()
        {
            start = 0;
            count = 0;
        }

        /// <summary>
        /// Adds a sample unless it is too soon after (or not after) the newest one.
        /// When full, the oldest sample is overwritten.
        /// </summary>
        public bool Record(float time, Vector2 position)
        {
            if (count > 0)
            {
                float newest = NewestTime;
                if (time <= newest || time - newest < minInterval)
                {
                    return false;
                }
            }

            if (count < times.Length)
            {
                int i = Index(count);
                times[i] = time;
                positions[i] = position;
                count++;
            }
            else
            {
                times[start] = time;
                positions[start] = position;
                start = start + 1 == times.Length ? 0 : start + 1;
            }

            return true;
        }

        /// <summary>
        /// Position at <paramref name="time"/>, interpolated between neighbouring samples.
        /// Times outside the recorded range clamp to the oldest/newest sample. False only when empty.
        /// </summary>
        public bool TrySample(float time, out Vector2 position)
        {
            if (count == 0)
            {
                position = default;
                return false;
            }

            if (time <= times[start])
            {
                position = positions[start];
                return true;
            }

            int newestIndex = Index(count - 1);
            if (time >= times[newestIndex])
            {
                position = positions[newestIndex];
                return true;
            }

            // Invariant: time(lo) <= time < time(hi), over logical indices.
            int lo = 0;
            int hi = count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (times[Index(mid)] <= time)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            int a = Index(lo);
            int b = Index(hi);
            float u = (time - times[a]) / (times[b] - times[a]);
            position = Vector2.LerpUnclamped(positions[a], positions[b], u);
            return true;
        }

        private int Index(int logical)
        {
            int i = start + logical;
            return i >= times.Length ? i - times.Length : i;
        }
    }
}
