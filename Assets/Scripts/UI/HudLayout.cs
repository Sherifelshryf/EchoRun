using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// The in-run HUD bar. Portrait keeps the scene builder's two-row layout. On a landscape screen (Swarm) the
    /// portrait-sized canvas would shrink everything to about 56%, so the bar is drawn 1.5x larger as one slim row:
    /// score and echo count (or shield meter) on the left, the pause button in the middle, combo (or active power-up)
    /// and time on the right. GameConfig.landscapeTopReservedFraction keeps the arena clear of the taller bar.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class HudLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform score;
        [SerializeField] private RectTransform time;
        [SerializeField] private RectTransform pauseButton;
        [Tooltip("Shield meter and Swarm echo count (they share the left slot).")]
        [SerializeField] private RectTransform[] leftItems;
        [Tooltip("Active power-up and Swarm combo (they share the right slot).")]
        [SerializeField] private RectTransform[] rightItems;
        [Tooltip("Sits just under the bar, outside the HUD (the FPS readout).")]
        [SerializeField] private RectTransform belowBar;
        [SerializeField] [Min(1f)] private float landscapeScale = 1.5f;
        [Tooltip("Bar height in landscape before scaling (portrait keeps the built height).")]
        [SerializeField] [Min(60f)] private float landscapeHeight = 160f;
        [SerializeField] private Vector2 landscapePauseSize = new Vector2(136f, 124f);

        private struct Placement
        {
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public Vector2 OffsetMin;
            public Vector2 OffsetMax;

            public static Placement Of(RectTransform rect)
            {
                return new Placement { AnchorMin = rect.anchorMin, AnchorMax = rect.anchorMax, OffsetMin = rect.offsetMin, OffsetMax = rect.offsetMax };
            }

            public void ApplyTo(RectTransform rect)
            {
                rect.anchorMin = AnchorMin;
                rect.anchorMax = AnchorMax;
                rect.offsetMin = OffsetMin;
                rect.offsetMax = OffsetMax;
            }
        }

        private RectTransform hud;
        private RectTransform parent;
        private Vector2 builtHudSize;
        private Placement builtScore;
        private Placement builtTime;
        private Placement builtPause;
        private Placement[] builtLeft;
        private Placement[] builtRight;
        private Vector2 builtBelow;
        private Vector2 lastParentSize = new Vector2(-1f, -1f);
        private bool captured;

        /// <summary>True while the single-row landscape layout is applied.</summary>
        public bool IsLandscape { get; private set; }

        /// <summary>Visible height of the bar in canvas units (after scaling).</summary>
        public float VisibleHeight => IsLandscape ? landscapeHeight * landscapeScale : builtHudSize.y;

        private void Awake()
        {
            Capture();
        }

        private void OnEnable()
        {
            Refresh(true);
        }

        private void LateUpdate()
        {
            Refresh(false);
        }

        private void Capture()
        {
            if (captured)
            {
                return;
            }

            captured = true;
            hud = (RectTransform)transform;
            parent = hud.parent as RectTransform;
            builtHudSize = hud.sizeDelta;
            builtScore = Placement.Of(score);
            builtTime = Placement.Of(time);
            builtPause = Placement.Of(pauseButton);
            builtLeft = new Placement[leftItems.Length];
            for (int i = 0; i < leftItems.Length; i++)
            {
                builtLeft[i] = Placement.Of(leftItems[i]);
            }

            builtRight = new Placement[rightItems.Length];
            for (int i = 0; i < rightItems.Length; i++)
            {
                builtRight[i] = Placement.Of(rightItems[i]);
            }

            builtBelow = belowBar.anchoredPosition;
        }

        private void Refresh(bool force)
        {
            Capture();
            if (parent == null)
            {
                return;
            }

            Vector2 size = parent.rect.size;
            if (!force && size == lastParentSize)
            {
                return;
            }

            lastParentSize = size;
            bool landscape = size.x > size.y;
            IsLandscape = landscape;
            float k = landscape ? landscapeScale : 1f;
            hud.localScale = new Vector3(k, k, 1f);
            // Full width after scaling: the stretched rect is (parent width + sizeDelta.x) wide before it.
            hud.sizeDelta = new Vector2(builtHudSize.x + size.x / k - size.x, landscape ? landscapeHeight : builtHudSize.y);

            if (!landscape)
            {
                builtScore.ApplyTo(score);
                builtTime.ApplyTo(time);
                builtPause.ApplyTo(pauseButton);
                for (int i = 0; i < leftItems.Length; i++)
                {
                    builtLeft[i].ApplyTo(leftItems[i]);
                }

                for (int i = 0; i < rightItems.Length; i++)
                {
                    builtRight[i].ApplyTo(rightItems[i]);
                }

                belowBar.anchoredPosition = builtBelow;
                return;
            }

            // One row, in fractions of the bar (score, time and the side items are children of the bar).
            Place(score, 0f, 0f, 0.16f, 1f, 34f, 0f);
            Place(time, 0.84f, 0f, 1f, 1f, 0f, -34f);
            for (int i = 0; i < leftItems.Length; i++)
            {
                Place(leftItems[i], 0.16f, 0.2f, 0.42f, 0.8f, 0f, 0f);
            }

            for (int i = 0; i < rightItems.Length; i++)
            {
                Place(rightItems[i], 0.58f, 0.2f, 0.84f, 0.8f, 0f, 0f);
            }

            pauseButton.anchorMin = new Vector2(0.5f, 0.5f);
            pauseButton.anchorMax = new Vector2(0.5f, 0.5f);
            pauseButton.sizeDelta = landscapePauseSize;
            pauseButton.anchoredPosition = Vector2.zero;
            belowBar.anchoredPosition = new Vector2(builtBelow.x, -(landscapeHeight * landscapeScale + 8f));
        }

        private static void Place(RectTransform rect, float xMin, float yMin, float xMax, float yMax, float left, float right)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(right, 0f);
        }
    }
}
