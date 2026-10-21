using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Pure layout math: given a screen size and safe area, decides the arena size and how the
    /// orthographic camera frames it. The arena is always centred on the world origin.
    /// </summary>
    public struct ArenaLayout
    {
        public Vector2 ArenaSize;
        public float OrthographicSize;
        public Vector2 CameraPosition;

        public Rect Bounds => new Rect(-ArenaSize * 0.5f, ArenaSize);

        public static ArenaLayout Compute(float screenWidth, float screenHeight, Rect safeArea, GameConfig config, bool landscape = false)
        {
            return Compute(screenWidth, screenHeight, safeArea, config.arenaWidth,
                config.minHeightRatio, config.maxHeightRatio,
                config.topReservedFraction, config.bottomReservedFraction, config.sideMarginFraction, landscape,
                config.landscapeTopReservedFraction);
        }

        /// <param name="arenaWidth">The arena's short side: its width in portrait, its height when <paramref name="landscape"/>.</param>
        /// <param name="landscape">Swarm: the arena lies on its side (fixed height, width adapts to the screen).</param>
        /// <param name="landscapeTopReservedFraction">Top band used when the screen itself is landscape (the HUD bar is
        /// larger there); negative keeps <paramref name="topReservedFraction"/>.</param>
        public static ArenaLayout Compute(float screenWidth, float screenHeight, Rect safeArea,
            float arenaWidth, float minHeightRatio, float maxHeightRatio,
            float topReservedFraction, float bottomReservedFraction, float sideMarginFraction, bool landscape = false,
            float landscapeTopReservedFraction = -1f)
        {
            screenWidth = Mathf.Max(1f, screenWidth);
            screenHeight = Mathf.Max(1f, screenHeight);
            if (landscapeTopReservedFraction >= 0f && screenWidth > screenHeight)
            {
                topReservedFraction = landscapeTopReservedFraction;
            }

            if (maxHeightRatio < minHeightRatio)
            {
                float swap = maxHeightRatio;
                maxHeightRatio = minHeightRatio;
                minHeightRatio = swap;
            }

            // Usable region in viewport space (0..1).
            float left = safeArea.xMin / screenWidth + sideMarginFraction;
            float right = safeArea.xMax / screenWidth - sideMarginFraction;
            float bottom = safeArea.yMin / screenHeight + bottomReservedFraction;
            float top = safeArea.yMax / screenHeight - topReservedFraction;
            if (right - left < 0.1f) { left = 0.05f; right = 0.95f; }
            if (top - bottom < 0.1f) { bottom = 0.05f; top = 0.95f; }

            float usableWidthPx = (right - left) * screenWidth;
            float usableHeightPx = (top - bottom) * screenHeight;

            float width;
            float height;
            if (landscape)
            {
                height = Mathf.Max(0.01f, arenaWidth);
                width = Mathf.Clamp(height * usableWidthPx / usableHeightPx, height * minHeightRatio, height * maxHeightRatio);
            }
            else
            {
                width = Mathf.Max(0.01f, arenaWidth);
                height = Mathf.Clamp(width * usableHeightPx / usableWidthPx, width * minHeightRatio, width * maxHeightRatio);
            }

            // World units per pixel so the whole arena fits inside the usable region.
            float unitsPerPixel = Mathf.Max(width / usableWidthPx, height / usableHeightPx);

            // Shift the camera so the arena centre (origin) lands on the centre of the usable region.
            float offsetX = ((left + right) * 0.5f - 0.5f) * screenWidth * unitsPerPixel;
            float offsetY = ((bottom + top) * 0.5f - 0.5f) * screenHeight * unitsPerPixel;

            return new ArenaLayout
            {
                ArenaSize = new Vector2(width, height),
                OrthographicSize = screenHeight * unitsPerPixel * 0.5f,
                CameraPosition = new Vector2(-offsetX, -offsetY),
            };
        }
    }
}
