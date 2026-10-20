using NUnit.Framework;
using UnityEngine;

namespace EchoRun.Tests
{
    public class MovementMathTests
    {
        private const float MaxSpeed = 14f;
        private const float Sharpness = 18f;

        private static Vector2 Simulate(Vector2 start, Vector2 target, float duration, float dt)
        {
            Vector2 p = start;
            int steps = Mathf.RoundToInt(duration / dt);
            for (int i = 0; i < steps; i++)
            {
                p = MovementMath.Step(p, target, MaxSpeed, Sharpness, dt);
            }

            return p;
        }

        [Test]
        public void NeverExceedsMaxSpeed()
        {
            const float dt = 1f / 60f;
            Vector2 next = MovementMath.Step(Vector2.zero, new Vector2(100f, 0f), MaxSpeed, Sharpness, dt);
            Assert.LessOrEqual(next.magnitude, MaxSpeed * dt + 1e-5f);
        }

        [Test]
        public void NeverOvershootsTarget()
        {
            Vector2 target = new Vector2(0.3f, -0.2f);
            Vector2 p = Vector2.zero;
            for (int i = 0; i < 200; i++)
            {
                Vector2 next = MovementMath.Step(p, target, MaxSpeed, Sharpness, 0.1f);
                Assert.LessOrEqual((target - next).magnitude, (target - p).magnitude + 1e-6f);
                p = next;
            }

            Assert.AreEqual(0f, (target - p).magnitude, 1e-3f);
        }

        [Test]
        public void ZeroOrNegativeDeltaDoesNotMove()
        {
            Vector2 p = new Vector2(1f, 2f);
            Assert.AreEqual(p, MovementMath.Step(p, Vector2.zero, MaxSpeed, Sharpness, 0f));
            Assert.AreEqual(p, MovementMath.Step(p, Vector2.zero, MaxSpeed, Sharpness, -0.1f));
        }

        [TestCase(1f / 30f)]
        [TestCase(1f / 60f)]
        [TestCase(1f / 120f)]
        public void ZeroSharpnessReachesANearbyTargetInOneFrame(float dt)
        {
            // A normal drag (finger moving under the speed cap) keeps the orb exactly under the finger.
            Vector2 target = new Vector2(30f * dt, -10f * dt);
            Assert.AreEqual(target, MovementMath.Step(Vector2.zero, target, 40f, 0f, dt));
        }

        [Test]
        public void ZeroSharpnessStillRespectsTheSpeedCap()
        {
            const float dt = 1f / 60f;
            Vector2 next = MovementMath.Step(Vector2.zero, new Vector2(10f, 0f), 40f, 0f, dt);
            Assert.AreEqual(40f * dt, next.magnitude, 1e-4f);
        }

        [TestCase(5f)]
        [TestCase(0.5f)]
        public void ResultIsFrameRateIndependent(float distance)
        {
            Vector2 target = new Vector2(distance, distance * 0.5f);
            // Durations are whole frame counts at both rates (multiples of 1/6 s), so both runs cover the same time.
            foreach (float duration in new[] { 1f / 6f, 2f / 6f, 3f / 6f })
            {
                Vector2 at30 = Simulate(Vector2.zero, target, duration, 1f / 30f);
                Vector2 at144 = Simulate(Vector2.zero, target, duration, 1f / 144f);
                // Small differences remain where the speed cap hands over to easing.
                Assert.AreEqual(0f, (at30 - at144).magnitude, 0.05f, $"duration {duration}");
            }
        }
    }
}
