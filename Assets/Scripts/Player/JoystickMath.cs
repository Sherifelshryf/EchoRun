using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Pure virtual-joystick maths (unit tested). Follows common analog-stick practice, adjusted after play-testing:
    /// a tiny still spot at the centre (a resting thumb doesn't drift), a precision zone around it that moves
    /// slowly (linear up to a "creep" speed), then a power response curve up to full output, which is reached
    /// before the rim. Output is continuous everywhere (no jumps).
    /// </summary>
    public static class JoystickMath
    {
        /// <summary>
        /// Maps a thumb offset from the stick centre to a movement fraction: direction times 0..1.
        /// </summary>
        /// <param name="offset">Thumb position minus stick centre (any units).</param>
        /// <param name="radius">Thumb travel for full deflection (same units).</param>
        /// <param name="stillSpot">Fraction of the radius at the centre that produces no movement.</param>
        /// <param name="precisionZone">Fraction of the radius that moves slowly (up to <paramref name="creep"/>).</param>
        /// <param name="creep">Output at the edge of the precision zone (fraction of full speed).</param>
        /// <param name="outerSaturation">Fraction of the radius at which output reaches 1 (e.g. 0.9).</param>
        /// <param name="exponent">Response curve beyond the precision zone: 1 = linear, &gt;1 = gentler at first.</param>
        public static Vector2 Output(Vector2 offset, float radius, float stillSpot, float precisionZone, float creep,
            float outerSaturation, float exponent)
        {
            float length = offset.magnitude;
            if (radius <= 0f || length <= 0f)
            {
                return Vector2.zero;
            }

            float tilt = length / radius;
            float still = Mathf.Clamp(stillSpot, 0f, 0.9f);
            float precise = Mathf.Clamp(precisionZone, still + 0.001f, 0.95f);
            float outer = Mathf.Clamp(outerSaturation, precise + 0.01f, 1f);
            float slow = Mathf.Clamp01(creep);
            if (tilt <= still)
            {
                return Vector2.zero;
            }

            float magnitude;
            if (tilt <= precise)
            {
                magnitude = slow * (tilt - still) / (precise - still);
            }
            else
            {
                float scaled = Mathf.Clamp01((tilt - precise) / (outer - precise));
                magnitude = slow + (1f - slow) * Mathf.Pow(scaled, Mathf.Max(0.1f, exponent));
            }

            return offset / length * magnitude;
        }

        /// <summary>
        /// Floating base: once the thumb is more than <paramref name="followDistance"/> from the centre, the centre
        /// slides after it so it stays exactly that far away.
        /// </summary>
        public static Vector2 FollowThumb(Vector2 centre, Vector2 thumb, float followDistance)
        {
            Vector2 offset = thumb - centre;
            float length = offset.magnitude;
            return length > followDistance && length > 0f ? thumb - offset / length * followDistance : centre;
        }

        /// <summary>
        /// Sticky base: a new press within <paramref name="reuseDistance"/> of where the stick last rested keeps that
        /// centre (the thumb learns where it is); a press elsewhere puts the stick under the thumb.
        /// </summary>
        public static Vector2 PressOrigin(Vector2 press, Vector2 rest, bool hasRest, float reuseDistance)
        {
            return hasRest && (press - rest).magnitude <= reuseDistance ? rest : press;
        }

        /// <summary>
        /// RESPONSE slider to curve exponent: 0.5 keeps the tuned default, 0 makes small tilts gentler (+0.7),
        /// 1 makes the response linear (snappy).
        /// </summary>
        public static float ResponseExponent(float defaultExponent, float response)
        {
            response = Mathf.Clamp01(response);
            return response <= 0.5f
                ? Mathf.Lerp(defaultExponent + 0.7f, defaultExponent, response * 2f)
                : Mathf.Lerp(defaultExponent, 1f, (response - 0.5f) * 2f);
        }

        /// <summary>Frame-rate independent smoothing towards a target (sharpness per second; 0 or less = instant).</summary>
        public static Vector2 Approach(Vector2 current, Vector2 target, float sharpness, float deltaTime)
        {
            if (sharpness <= 0f || deltaTime <= 0f)
            {
                return sharpness <= 0f ? target : current;
            }

            return Vector2.LerpUnclamped(current, target, 1f - Mathf.Exp(-sharpness * deltaTime));
        }

        /// <summary>
        /// Stick radius in pixels: a physical size when the screen reports its DPI (same feel on every phone),
        /// otherwise a fraction of the short side; always kept within sensible fractions of the short side.
        /// </summary>
        public static float RadiusPixels(float dpi, float shortSidePixels, float radiusMillimetres, float fallbackFraction,
            float minFraction, float maxFraction)
        {
            float pixels = dpi > 1f ? radiusMillimetres * dpi / 25.4f : fallbackFraction * shortSidePixels;
            return Mathf.Clamp(pixels, minFraction * shortSidePixels, maxFraction * shortSidePixels);
        }
    }
}
