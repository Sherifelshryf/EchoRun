using System;
using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Owns the playable rectangle: its size, its visuals and how the camera frames it.
    /// Re-lays itself out when the screen size or safe area changes.
    /// </summary>
    public class Arena : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer floor;
        [SerializeField] private SpriteRenderer borderTop;
        [SerializeField] private SpriteRenderer borderBottom;
        [SerializeField] private SpriteRenderer borderLeft;
        [SerializeField] private SpriteRenderer borderRight;

        private GameConfig config;
        private Camera gameCamera;
        private int lastScreenWidth;
        private int lastScreenHeight;
        private Rect lastSafeArea;

        /// <summary>Playable area in world space, centred on the origin.</summary>
        public Rect Bounds { get; private set; }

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
            floor.color = gameConfig.arenaFloorColor;
            borderTop.color = gameConfig.arenaBorderColor;
            borderBottom.color = gameConfig.arenaBorderColor;
            borderLeft.color = gameConfig.arenaBorderColor;
            borderRight.color = gameConfig.arenaBorderColor;
        }

        /// <summary>Positions the arena visuals and frames the camera. Also used by the editor scene builder.</summary>
        public void Apply(ArenaLayout layout, Camera cam, float borderThickness)
        {
            Vector2 size = layout.ArenaSize;
            float t = borderThickness;
            Bounds = layout.Bounds;

            SetRect(floor.transform, Vector2.zero, size);
            SetRect(borderTop.transform, new Vector2(0f, (size.y + t) * 0.5f), new Vector2(size.x + 2f * t, t));
            SetRect(borderBottom.transform, new Vector2(0f, -(size.y + t) * 0.5f), new Vector2(size.x + 2f * t, t));
            SetRect(borderLeft.transform, new Vector2(-(size.x + t) * 0.5f, 0f), new Vector2(t, size.y));
            SetRect(borderRight.transform, new Vector2((size.x + t) * 0.5f, 0f), new Vector2(t, size.y));

            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = layout.OrthographicSize;
                Vector3 p = cam.transform.position;
                cam.transform.position = new Vector3(layout.CameraPosition.x, layout.CameraPosition.y, p.z);
            }
        }

        private void RefreshLayout(bool force)
        {
            int w = Screen.width;
            int h = Screen.height;
            Rect safe = Screen.safeArea;
            if (!force && w == lastScreenWidth && h == lastScreenHeight && safe == lastSafeArea)
            {
                return;
            }

            lastScreenWidth = w;
            lastScreenHeight = h;
            lastSafeArea = safe;

            Apply(ArenaLayout.Compute(w, h, safe, config), gameCamera, config.borderThickness);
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
