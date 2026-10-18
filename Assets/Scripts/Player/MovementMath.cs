using UnityEngine;

namespace EchoRun
{
    /// <summary>Frame-rate independent "steer toward a target" step used by the player.</summary>
    public static class MovementMath
    {
        /// <summary>
        /// Moves exponentially toward <paramref name="target"/> (fraction closed per second set by
        /// <paramref name="sharpness"/>), never faster than <paramref name="maxSpeed"/> and never past the target.
        /// </summary>
        public static Vector2 Step(Vector2 position, Vector2 target, float maxSpeed, float sharpness, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return position;
            }

            Vector2 step = (target - position) * (1f - Mathf.Exp(-sharpness * deltaTime));
            float maxStep = maxSpeed * deltaTime;
            float sqrLength = step.sqrMagnitude;
            if (sqrLength > maxStep * maxStep)
            {
                step *= maxStep / Mathf.Sqrt(sqrLength);
            }

            return position + step;
        }
    }
}
