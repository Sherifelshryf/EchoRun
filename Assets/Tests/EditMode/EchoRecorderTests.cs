using NUnit.Framework;
using UnityEngine;

namespace EchoRun.Tests
{
    public class EchoRecorderTests
    {
        private const float Delay = 5f;
        private const float Buffer = 1f;
        private const float Interval = 0.02f;

        private static EchoRecorder NewRecorder()
        {
            return new EchoRecorder(EchoRecorder.CapacityFor(Delay, Buffer, Interval), Interval);
        }

        /// <summary>A smooth, curving test path.</summary>
        private static Vector2 Path(float t)
        {
            return new Vector2(3f * Mathf.Sin(t * 1.3f), 4f * Mathf.Cos(t * 0.7f));
        }

        [Test]
        public void EmptyRecorderHasNoSample()
        {
            Assert.IsFalse(NewRecorder().TrySample(1f, out _));
        }

        [Test]
        public void InterpolatesBetweenSamplesByTimestamp()
        {
            var r = new EchoRecorder(8, 0f);
            r.Record(0f, new Vector2(0f, 0f));
            r.Record(1f, new Vector2(10f, 0f));
            r.Record(3f, new Vector2(10f, 20f)); // uneven spacing

            Assert.IsTrue(r.TrySample(0.25f, out Vector2 a));
            Assert.AreEqual(2.5f, a.x, 1e-5f);
            Assert.IsTrue(r.TrySample(2f, out Vector2 b));
            Assert.AreEqual(new Vector2(10f, 10f).x, b.x, 1e-5f);
            Assert.AreEqual(10f, b.y, 1e-5f);
        }

        [Test]
        public void TimesOutsideRangeClampToEnds()
        {
            var r = new EchoRecorder(8, 0f);
            r.Record(1f, new Vector2(1f, 1f));
            r.Record(2f, new Vector2(2f, 2f));
            r.TrySample(-5f, out Vector2 before);
            r.TrySample(50f, out Vector2 after);
            Assert.AreEqual(new Vector2(1f, 1f), before);
            Assert.AreEqual(new Vector2(2f, 2f), after);
        }

        [Test]
        public void RejectsNonIncreasingAndTooFrequentSamples()
        {
            var r = new EchoRecorder(8, 0.1f);
            Assert.IsTrue(r.Record(1f, Vector2.zero));
            Assert.IsFalse(r.Record(1f, Vector2.one), "same timestamp");
            Assert.IsFalse(r.Record(0.5f, Vector2.one), "earlier timestamp");
            Assert.IsFalse(r.Record(1.05f, Vector2.one), "closer than the interval");
            Assert.IsTrue(r.Record(1.1f, Vector2.one));
            Assert.AreEqual(2, r.Count);
        }

        [Test]
        public void HistoryStaysBoundedOverLongRun()
        {
            EchoRecorder r = NewRecorder();
            int capacity = r.Capacity;
            float t = 0f;
            for (int i = 0; i < 200000; i++) // about 55 minutes at 60 fps
            {
                t += 1f / 60f;
                r.Record(t, Path(t));
            }

            Assert.AreEqual(capacity, r.Capacity);
            Assert.LessOrEqual(r.Count, capacity);
            // Still covers the full delay: playback time is inside the recorded range, not clamped.
            Assert.Less(r.OldestTime, t - Delay);
        }

        [TestCase(1f / 20f)]
        [TestCase(1f / 30f)]
        [TestCase(1f / 60f)]
        [TestCase(1f / 144f)]
        public void PlaybackMatchesPathAtVaryingFrameRates(float frameTime)
        {
            EchoRecorder r = NewRecorder();
            float t = 0f;
            r.Record(0f, Path(0f));
            float maxError = 0f;
            int frame = 0;
            while (t < 20f)
            {
                // Jitter the frame time (+/-30%) deterministically to mimic an uneven frame rate.
                float jitter = 1f + 0.3f * Mathf.Sin(frame++ * 2.39996f);
                t += frameTime * jitter;
                r.Record(t, Path(t));
                if (t >= Delay)
                {
                    Assert.IsTrue(r.TrySample(t - Delay, out Vector2 echo));
                    maxError = Mathf.Max(maxError, (echo - Path(t - Delay)).magnitude);
                }
            }

            // Linear interpolation of a smooth path between samples at most ~0.065 s apart.
            Assert.Less(maxError, 0.02f);
        }

        [Test]
        public void ClearRemovesAllHistoryForANewRun()
        {
            EchoRecorder r = NewRecorder();
            for (int i = 1; i <= 500; i++)
            {
                r.Record(i * 0.02f, new Vector2(100f, 100f));
            }

            r.Clear();
            Assert.AreEqual(0, r.Count);
            Assert.IsFalse(r.TrySample(1f, out _));

            // A new run restarts its clock at 0; old (later) timestamps must not block or leak in.
            Assert.IsTrue(r.Record(0f, Vector2.zero));
            Assert.IsTrue(r.TrySample(5f, out Vector2 p));
            Assert.AreEqual(Vector2.zero, p);
        }
    }
}
