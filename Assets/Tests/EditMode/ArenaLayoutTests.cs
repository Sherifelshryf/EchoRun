using NUnit.Framework;
using UnityEngine;

namespace EchoRun.Tests
{
    public class ArenaLayoutTests
    {
        private const float Width = 8f;
        private const float MinRatio = 1.2f;
        private const float MaxRatio = 1.8f;
        private const float Top = 0.1f;
        private const float Bottom = 0.04f;
        private const float Side = 0.04f;

        private static ArenaLayout Compute(float w, float h)
        {
            return ArenaLayout.Compute(w, h, new Rect(0f, 0f, w, h), Width, MinRatio, MaxRatio, Top, Bottom, Side);
        }

        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        [TestCase(1200f, 1920f)]
        [TestCase(1920f, 1080f)]
        public void ArenaKeepsWidthAndClampsHeight(float w, float h)
        {
            ArenaLayout layout = Compute(w, h);
            Assert.AreEqual(Width, layout.ArenaSize.x, 1e-4f);
            Assert.GreaterOrEqual(layout.ArenaSize.y, Width * MinRatio - 1e-4f);
            Assert.LessOrEqual(layout.ArenaSize.y, Width * MaxRatio + 1e-4f);
        }

        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        [TestCase(1200f, 1920f)]
        [TestCase(1920f, 1080f)]
        public void ArenaFitsInsideUsableViewport(float w, float h)
        {
            ArenaLayout layout = Compute(w, h);
            float viewHeight = layout.OrthographicSize * 2f;
            float viewWidth = viewHeight * w / h;
            Rect b = layout.Bounds;

            // Arena edges converted to viewport fractions (0..1).
            float left = (b.xMin - layout.CameraPosition.x) / viewWidth + 0.5f;
            float right = (b.xMax - layout.CameraPosition.x) / viewWidth + 0.5f;
            float bottom = (b.yMin - layout.CameraPosition.y) / viewHeight + 0.5f;
            float top = (b.yMax - layout.CameraPosition.y) / viewHeight + 0.5f;

            const float eps = 1e-4f;
            Assert.GreaterOrEqual(left, Side - eps);
            Assert.LessOrEqual(right, 1f - Side + eps);
            Assert.GreaterOrEqual(bottom, Bottom - eps);
            Assert.LessOrEqual(top, 1f - Top + eps);
        }

        [Test]
        public void SafeAreaInsetPushesArenaBelowNotch()
        {
            const float w = 1080f, h = 2400f, notch = 120f;
            ArenaLayout layout = ArenaLayout.Compute(w, h, new Rect(0f, 0f, w, h - notch), Width, MinRatio, MaxRatio, Top, Bottom, Side);
            float viewHeight = layout.OrthographicSize * 2f;
            float topFraction = (layout.Bounds.yMax - layout.CameraPosition.y) / viewHeight + 0.5f;
            Assert.LessOrEqual(topFraction, (h - notch) / h - Top + 1e-4f);
        }

        [TestCase(1920f, 1080f)]
        [TestCase(2400f, 1080f)]
        [TestCase(3200f, 1440f)]
        public void LandscapeArenaKeepsHeightAndFitsTheScreen(float w, float h)
        {
            ArenaLayout layout = ArenaLayout.Compute(w, h, new Rect(0f, 0f, w, h), Width, MinRatio, MaxRatio, Top, Bottom, Side, true);
            Assert.AreEqual(Width, layout.ArenaSize.y, 1e-4f, "short side is the height");
            Assert.Greater(layout.ArenaSize.x, layout.ArenaSize.y, "wider than tall");
            Assert.LessOrEqual(layout.ArenaSize.x, Width * MaxRatio + 1e-4f);

            float viewHeight = layout.OrthographicSize * 2f;
            float viewWidth = viewHeight * w / h;
            Rect b = layout.Bounds;
            Assert.GreaterOrEqual((b.xMin - layout.CameraPosition.x) / viewWidth + 0.5f, Side - 1e-4f);
            Assert.LessOrEqual((b.xMax - layout.CameraPosition.x) / viewWidth + 0.5f, 1f - Side + 1e-4f);
            Assert.LessOrEqual((b.yMax - layout.CameraPosition.y) / viewHeight + 0.5f, 1f - Top + 1e-4f);
            Assert.AreEqual(0f, b.center.x, 1e-5f);
        }

        [Test]
        public void BoundsAreCentredOnOrigin()
        {
            Rect b = Compute(1080f, 1920f).Bounds;
            Assert.AreEqual(0f, b.center.x, 1e-5f);
            Assert.AreEqual(0f, b.center.y, 1e-5f);
        }
    }
}
