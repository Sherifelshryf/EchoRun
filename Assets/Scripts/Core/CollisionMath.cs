using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Swept circle tests used instead of physics callbacks, so collisions happen at a known point in the
    /// frame and fast movement can't tunnel through small targets.
    /// </summary>
    public static class CollisionMath
    {
        /// <summary>True if a point moving from <paramref name="from"/> to <paramref name="to"/> comes within
        /// <paramref name="distance"/> of the static point <paramref name="center"/>.</summary>
        public static bool SegmentWithin(Vector2 from, Vector2 to, Vector2 center, float distance)
        {
            Vector2 d = to - from;
            float lengthSq = d.sqrMagnitude;
            float u = lengthSq > 1e-12f ? Mathf.Clamp01(Vector2.Dot(center - from, d) / lengthSq) : 0f;
            return (from + d * u - center).sqrMagnitude < distance * distance;
        }

        /// <summary>
        /// True if two points moving linearly over the same time span (a0→a1 and b0→b1) are ever closer than
        /// <paramref name="distance"/> at the same moment. Paths that cross at different times do not count.
        /// </summary>
        public static bool MovingWithin(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1, float distance)
        {
            // Relative motion of a with respect to b: closest approach of a segment to the origin.
            Vector2 start = a0 - b0;
            Vector2 end = a1 - b1;
            return SegmentWithin(start, end, Vector2.zero, distance);
        }
    }
}
