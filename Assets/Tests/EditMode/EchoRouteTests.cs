using NUnit.Framework;

namespace EchoRun.Tests
{
    public class EchoRouteTests
    {
        private const float Delay = 5f;

        [Test]
        public void EasyShowsEverythingFromRunStartBeforeTheEchoAppears()
        {
            Assert.IsTrue(EchoRoute.VisibleWindow(2f, 2f - Delay, 5f, 0f, out float start, out float end));
            Assert.AreEqual(0f, start, 1e-5f);
            Assert.AreEqual(2f, end, 1e-5f);
        }

        [Test]
        public void EasyShowsFromTheEchoToNowOnceActive()
        {
            Assert.IsTrue(EchoRoute.VisibleWindow(9f, 9f - Delay, 5f, 3f, out float start, out float end));
            Assert.AreEqual(4f, start, 1e-5f);
            Assert.AreEqual(9f, end, 1e-5f);
        }

        [Test]
        public void HardShowsNothingUntilTheRouteNearTheEchoExists()
        {
            Assert.IsFalse(EchoRoute.VisibleWindow(2f, 2f - Delay, 1f, 0f, out _, out _));
            Assert.IsTrue(EchoRoute.VisibleWindow(4.5f, 4.5f - Delay, 1f, 0f, out float start, out float end));
            Assert.AreEqual(0f, start, 1e-5f);
            Assert.AreEqual(0.5f, end, 1e-5f);
        }

        [TestCase(1f)]
        [TestCase(2.5f)]
        public void HarderModesShowOnlyTheirWindowAheadOfTheEcho(float visible)
        {
            Assert.IsTrue(EchoRoute.VisibleWindow(20f, 20f - Delay, visible, 10f, out float start, out float end));
            Assert.AreEqual(15f, start, 1e-5f);
            Assert.AreEqual(15f + visible, end, 1e-5f);
        }

        [Test]
        public void FrozenEchoKeepsMoreRouteAhead()
        {
            // Echo 2 s further behind than usual (after a freeze): Easy (unlimited) still reaches the player,
            // Hard still shows 1 s ahead of the echo.
            Assert.IsTrue(EchoRoute.VisibleWindow(20f, 13f, float.PositiveInfinity, 0f, out float start, out float end));
            Assert.AreEqual(13f, start, 1e-5f);
            Assert.AreEqual(20f, end, 1e-5f);
            Assert.IsTrue(EchoRoute.VisibleWindow(20f, 13f, 1f, 0f, out _, out float hardEnd));
            Assert.AreEqual(14f, hardEnd, 1e-5f);
        }

        [Test]
        public void WindowNeverStartsBeforeTheOldestSample()
        {
            Assert.IsTrue(EchoRoute.VisibleWindow(20f, 20f - Delay, 5f, 16f, out float start, out _));
            Assert.AreEqual(16f, start, 1e-5f);
        }
    }
}
