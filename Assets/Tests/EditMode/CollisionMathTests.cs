using NUnit.Framework;
using UnityEngine;

namespace EchoRun.Tests
{
    public class CollisionMathTests
    {
        [Test]
        public void StaticPointInsideDistanceHits()
        {
            Assert.IsTrue(CollisionMath.SegmentWithin(Vector2.zero, Vector2.zero, new Vector2(0.3f, 0f), 0.5f));
            Assert.IsFalse(CollisionMath.SegmentWithin(Vector2.zero, Vector2.zero, new Vector2(0.6f, 0f), 0.5f));
        }

        [Test]
        public void FastMovementThroughTargetDoesNotTunnel()
        {
            // Both endpoints are far from the target, but the segment passes straight through it.
            Assert.IsTrue(CollisionMath.SegmentWithin(new Vector2(-5f, 0f), new Vector2(5f, 0f), new Vector2(0f, 0.1f), 0.3f));
        }

        [Test]
        public void SegmentPassingBesideTargetMisses()
        {
            Assert.IsFalse(CollisionMath.SegmentWithin(new Vector2(-5f, 1f), new Vector2(5f, 1f), Vector2.zero, 0.5f));
        }

        [Test]
        public void TargetBeyondSegmentEndMisses()
        {
            Assert.IsFalse(CollisionMath.SegmentWithin(Vector2.zero, new Vector2(1f, 0f), new Vector2(2f, 0f), 0.5f));
        }

        [Test]
        public void MovingCirclesCrossingAtTheSameTimeHit()
        {
            // Head-on swap of positions within one frame.
            Assert.IsTrue(CollisionMath.MovingWithin(new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1f, 0f), 0.4f));
        }

        [Test]
        public void PathsCrossingAtDifferentTimesDoNotHit()
        {
            // a passes the origin at the start of the frame, b passes it at the end: never close at the same moment.
            Assert.IsFalse(CollisionMath.MovingWithin(new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(0f, -2f), new Vector2(0f, 0f), 0.4f));
        }

        [Test]
        public void ForgivenessMakesGrazesSafe()
        {
            const float radius = 0.275f;
            const float forgiveness = 0.08f;
            float hitDistance = 2f * radius - forgiveness;
            Vector2 graze = new Vector2(2f * radius - 0.04f, 0f); // circles overlap by 0.04
            Vector2 solid = new Vector2(2f * radius - 0.12f, 0f); // overlap by 0.12
            Assert.IsFalse(CollisionMath.MovingWithin(Vector2.zero, Vector2.zero, graze, graze, hitDistance));
            Assert.IsTrue(CollisionMath.MovingWithin(Vector2.zero, Vector2.zero, solid, solid, hitDistance));
        }
    }
}
