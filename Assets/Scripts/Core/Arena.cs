using System;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Owns the playable rectangle: its size, its visuals and how the camera frames it.
    /// Re-lays itself out when the camera's pixel size or the safe area changes.
    /// </summary>
    public class Arena : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer floor;
        [Tooltip("Tiled grid overlay on the floor (SpriteRenderer in Tiled draw mode, 1 world unit per cell).")]
        [SerializeField] private SpriteRenderer grid;
        [Tooltip("Top, bottom, left, right.")]
        [SerializeField] private SpriteRenderer[] borders = new SpriteRenderer[4];
        [Tooltip("9-sliced glow frame around the border (SpriteRenderer in Sliced draw mode).")]
        [SerializeField] private SpriteRenderer borderGlow;
        [Tooltip("Distance from the border line to the outer edge of the glow sprite. Must match the sprite's slice size (half of it).")]
        [SerializeField] private float glowReach = 0.3f;
        [SerializeField] private Color gridColor = new Color(0.35f, 0.55f, 1f, 0.045f);

        private GameConfig config;
        private Camera gameCamera;
        private int lastPixelWidth;
        private int lastPixelHeight;
        private Rect lastSafeArea;
        private bool landscape;
        private Color borderColor;

        /// <summary>Playable area in world space, centred on the origin.</summary>
        public Rect Bounds { get; private set; }

        /// <summary>Where the layout puts the camera; screen shake offsets from here.</summary>
        public Vector2 CameraBasePosition { get; private set; }

        /// <summary>Swarm lays the arena on its side (fixed height, width adapts). Changing it re-lays out at once.</summary>
        public bool Landscape
        {
            get => landscape;
            set
            {
                if (landscape == value)
                {
                    return;
                }

                landscape = value;
                if (config != null)
                {
                    RefreshLayout(true);
                }
            }
        }

        /// <summary>Base grid colour (before ArenaAmbience modulates it).</summary>
        public Color GridColor => gridColor;

        /// <summary>Raised after the arena size changes (for example on rotation or resize).</summary>
        public event Action<Rect> LayoutChanged;

        public void Initialize(GameConfig gameConfig, Camera cam)
        {
            config = gameConfig;
            gameCamera = cam;
            ApplyColors(config);
            RefreshLayout(true);
        }

        private void Update()
        {
            if (config != null)
            {
                RefreshLayout(false);
            }
        }

        /// <summary>Clamps a world position so a circle of the given radius stays inside the arena.</summary>
        public Vector2 Clamp(Vector2 position, float radius)
        {
            Rect b = Bounds;
            float rx = Mathf.Min(radius, b.width * 0.5f);
            float ry = Mathf.Min(radius, b.height * 0.5f);
            return new Vector2(
                Mathf.Clamp(position.x, b.xMin + rx, b.xMax - rx),
                Mathf.Clamp(position.y, b.yMin + ry, b.yMax - ry));
        }

        public void ApplyColors(GameConfig gameConfig)
        {
            ApplyTheme(gameConfig.arenaBorderColor, gameConfig.arenaFloorColor, gridColor);
        }

        /// <summary>Arena colour theme (cosmetic): border line and glow, floor, and the grid's base colour.</summary>
        public void ApplyTheme(Color border, Color floorColor, Color gridBase)
        {
            borderColor = border;
            floor.color = floorColor;
            gridColor = gridBase;
            grid.color = gridColor;
            Color glowColor = border;
            glowColor.a *= 0.55f;
            borderGlow.color = glowColor;
            for (int i = 0; i < 4; i++)
            {
                borders[i].color = border;
            }
        }

        /// <summary>Current theme border colour (the reactive background tints toward it).</summary>
        public Color BorderColor => borderColor;

        /// <summary>Cosmetic: the reactive background tints the grid and brightens the border glow.</summary>
        public void SetMood(Color grid, float borderGlowAlpha)
        {
            this.grid.color = grid;
            Color glowColor = borderColor;
            glowColor.a *= borderGlowAlpha;
            borderGlow.color = glowColor;
        }

        /// <summary>Positions the arena visuals and frames the camera. Also used by the editor scene builder.</summary>
        public void Apply(ArenaLayout layout, Camera cam, float borderThickness)
        {
            Vector2 size = layout.ArenaSize;
            Bounds = layout.Bounds;

            SetRect(floor.transform, Vector2.zero, size);
            grid.transform.localPosition = Vector3.zero;
            grid.transform.localScale = Vector3.one;
            grid.size = size;
            PlaceFrame(borders, size, borderThickness, borderThickness * 0.5f);
            borderGlow.transform.localPosition = Vector3.zero;
            borderGlow.transform.localScale = Vector3.one;
            borderGlow.size = size + Vector2.one * (2f * (borderThickness * 0.5f + glowReach));

            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = layout.OrthographicSize;
                Vector3 p = cam.transform.position;
                cam.transform.position = new Vector3(layout.CameraPosition.x, layout.CameraPosition.y, p.z);
            }

            CameraBasePosition = layout.CameraPosition;
        }

        // Four strips of the given thickness centred on a line `offset` outside the arena edge.
        private static void PlaceFrame(SpriteRenderer[] strips, Vector2 size, float thickness, float offset)
        {
            float x = size.x * 0.5f + offset;
            float y = size.y * 0.5f + offset;
            SetRect(strips[0].transform, new Vector2(0f, y), new Vector2(2f * x + thickness, thickness));
            SetRect(strips[1].transform, new Vector2(0f, -y), new Vector2(2f * x + thickness, thickness));
            SetRect(strips[2].transform, new Vector2(-x, 0f), new Vector2(thickness, 2f * y - thickness));
            SetRect(strips[3].transform, new Vector2(x, 0f), new Vector2(thickness, 2f * y - thickness));
        }

        private void RefreshLayout(bool force)
        {
            // Use the camera's pixel size (equal to the screen unless it renders into a texture).
            int w = gameCamera.pixelWidth;
            int h = gameCamera.pixelHeight;
            Rect safe = gameCamera.targetTexture == null ? Screen.safeArea : new Rect(0f, 0f, w, h);
            if (!force && w == lastPixelWidth && h == lastPixelHeight && safe == lastSafeArea)
            {
                return;
            }

            lastPixelWidth = w;
            lastPixelHeight = h;
            lastSafeArea = safe;

            Apply(ArenaLayout.Compute(w, h, safe, config, landscape), gameCamera, config.borderThickness);
            LayoutChanged?.Invoke(Bounds);
        }

        // The arena sprites use a 1x1-unit white sprite, so scale equals world size.
        private static void SetRect(Transform target, Vector2 center, Vector2 size)
        {
            target.localPosition = new Vector3(center.x, center.y, 0f);
            target.localScale = new Vector3(size.x, size.y, 1f);
        }
    }
}
