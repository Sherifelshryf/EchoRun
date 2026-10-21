using NUnit.Framework;
using UnityEngine;

namespace EchoRun.Tests
{
    public class JoystickMathTests
    {
        private const float Radius = 100f;
        private const float Still = 0.03f;
        private const float Dead = 0.2f;
        private const float Creep = 0.18f;
        private const float Outer = 0.9f;
        private const float Exponent = 1.7f;

        private static float Magnitude(float tilt)
        {
            return JoystickMath.Output(new Vector2(tilt * Radius, 0f), Radius, Still, Dead, Creep, Outer, Exponent).magnitude;
        }

        [Test]
        public void OnlyTheTinyCentreSpotIsStill()
        {
            Assert.AreEqual(0f, Magnitude(0f));
            Assert.AreEqual(0f, Magnitude(Still * 0.9f));
            Assert.Greater(Magnitude(Still + 0.02f), 0f, "just outside the still spot already moves");
        }

        [Test]
        public void TheMiddleZoneMovesSlowlyAndJoinsTheCurveWithoutAJump()
        {
            float halfway = Magnitude((Still + Dead) * 0.5f);
            Assert.Greater(halfway, 0f);
            Assert.Less(halfway, Creep, "slow in the precision zone");
            Assert.AreEqual(Creep, Magnitude(Dead), 1e-4f, "reaches the creep speed at its edge");
            Assert.AreEqual(Creep, Magnitude(Dead + 0.001f), 0.01f, "no jump into the curve");
            Assert.Less(Magnitude(Still + 0.001f), 0.01f, "no jump out of the still spot");
        }

        [Test]
        public void FullOutputBeforeTheRimAndBeyond()
        {
            Assert.AreEqual(1f, Magnitude(Outer), 1e-5f);
            Assert.AreEqual(1f, Magnitude(1f), 1e-5f);
            Assert.AreEqual(1f, Magnitude(3f), 1e-5f, "past the rim stays at full output");
        }

        [Test]
        public void CurveGivesFineControlAndRisesMonotonically()
        {
            float previous = 0f;
            for (float tilt = Dead; tilt <= 1f; tilt += 0.02f)
            {
                float m = Magnitude(tilt);
                Assert.GreaterOrEqual(m, previous - 1e-6f);
                previous = m;
            }

            // Halfway through the live range the response is below linear (finer control).
            float half = Dead + (Outer - Dead) * 0.5f;
            Assert.Less(Magnitude(half), 0.5f);
        }

        [Test]
        public void DirectionIsPreserved()
        {
            Vector2 output = JoystickMath.Output(new Vector2(-30f, 40f), Radius, Still, Dead, Creep, Outer, Exponent);
            Assert.AreEqual(new Vector2(-0.6f, 0.8f).normalized.x, output.normalized.x, 1e-5f);
            Assert.AreEqual(new Vector2(-0.6f, 0.8f).normalized.y, output.normalized.y, 1e-5f);
        }

        [Test]
        public void BaseFollowsOnlyAThumbFarPastTheRim()
        {
            Vector2 centre = Vector2.zero;
            Assert.AreEqual(centre, JoystickMath.FollowThumb(centre, new Vector2(150f, 0f), 160f));
            Assert.AreEqual(new Vector2(40f, 0f), JoystickMath.FollowThumb(centre, new Vector2(200f, 0f), 160f));
        }

        [Test]
        public void PressNearTheRestingStickReusesItsCentre()
        {
            var rest = new Vector2(300f, 300f);
            Assert.AreEqual(rest, JoystickMath.PressOrigin(new Vector2(380f, 330f), rest, true, 150f), "near: same centre");
            Assert.AreEqual(new Vector2(700f, 300f), JoystickMath.PressOrigin(new Vector2(700f, 300f), rest, true, 150f), "far: new centre");
            Assert.AreEqual(new Vector2(380f, 330f), JoystickMath.PressOrigin(new Vector2(380f, 330f), rest, false, 150f), "first press");
        }

        [Test]
        public void SmoothingIsFrameRateIndependent()
        {
            Vector2 at30 = Vector2.zero;
            Vector2 at120 = Vector2.zero;
            var target = new Vector2(5f, 0f);
            for (int i = 0; i < 3; i++)
            {
                at30 = JoystickMath.Approach(at30, target, 16f, 1f / 30f);
            }

            for (int i = 0; i < 12; i++)
            {
                at120 = JoystickMath.Approach(at120, target, 16f, 1f / 120f);
            }

            Assert.AreEqual(at30.x, at120.x, 1e-4f);
            Assert.AreEqual(target, JoystickMath.Approach(Vector2.zero, target, 0f, 0.016f), "0 = no smoothing");
        }

        [Test]
        public void ResponseSliderMapsAroundTheDefaultCurve()
        {
            Assert.AreEqual(1.7f, JoystickMath.ResponseExponent(1.7f, 0.5f), 1e-5f, "middle = tuned default");
            Assert.AreEqual(2.4f, JoystickMath.ResponseExponent(1.7f, 0f), 1e-5f, "gentle");
            Assert.AreEqual(1f, JoystickMath.ResponseExponent(1.7f, 1f), 1e-5f, "snappy = linear");
        }

        [TestCase(420f, 1080f)]
        [TestCase(160f, 720f)]
        [TestCase(0f, 1080f)]
        public void RadiusIsPhysicalWhenDpiIsKnownAndAlwaysSensible(float dpi, float shortSide)
        {
            float r = JoystickMath.RadiusPixels(dpi, shortSide, 6.5f, 0.07f, 0.05f, 0.11f);
            Assert.GreaterOrEqual(r, 0.05f * shortSide - 1e-3f);
            Assert.LessOrEqual(r, 0.11f * shortSide + 1e-3f);
            if (dpi == 420f)
            {
                Assert.AreEqual(6.5f * 420f / 25.4f, r, 1e-3f, "6.5 mm on a 420 dpi phone");
            }
        }
    }
}
