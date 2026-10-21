using UnityEngine;

namespace EchoRun
{
    /// <summary>How a <see cref="LandscapeScale"/> part keeps covering its parent once scaled.</summary>
    public enum LandscapeFit
    {
        /// <summary>Plain scale about the pivot (compact panels centred on screen).</summary>
        None,

        /// <summary>Shrinks the rect so the scaled part is exactly as wide as its parent (full-width bars).</summary>
        Width,

        /// <summary>Shrinks the rect so the scaled part exactly covers its parent (layers placed from screen points).</summary>
        Both,
    }

    /// <summary>
    /// Scales a UI part up on landscape screens (Swarm). The canvas is laid out for portrait (1080 x 1920, Expand), so on
    /// a landscape phone the whole UI would otherwise shrink to about 56% of its portrait size. Portrait is untouched.
    /// Reacts to rotation (the parent's size) and when enabled; costs one size comparison per frame otherwise.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class LandscapeScale : MonoBehaviour
    {
        [SerializeField] [Min(0.1f)] private float landscapeScale = 1.4f;
        [SerializeField] private LandscapeFit fit;
        [Tooltip("Shift in landscape (canvas units), e.g. to keep a tall panel clear of the HUD bar.")]
        [SerializeField] private Vector2 landscapeOffset;

        private RectTransform rect;
        private RectTransform parent;
        private Vector2 builtSize;
        private Vector2 builtPosition;
        private Vector2 lastParentSize = new Vector2(-1f, -1f);

        /// <summary>True when the parent is wider than tall (the part is scaled).</summary>
        public bool IsLandscape { get; private set; }

        /// <summary>The scale applied now (1 in portrait). Scripts that animate this part's scale multiply by it.</summary>
        public float CurrentScale { get; private set; } = 1f;

        private void Awake()
        {
            rect = (RectTransform)transform;
            parent = rect.parent as RectTransform;
            builtSize = rect.sizeDelta;
            builtPosition = rect.anchoredPosition;
        }

        private void OnEnable()
        {
            Refresh(true);
        }

        private void LateUpdate()
        {
            Refresh(false);
        }

        private void Refresh(bool force)
        {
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
            IsLandscape = size.x > size.y;
            float k = IsLandscape ? landscapeScale : 1f;
            CurrentScale = k;
            rect.localScale = new Vector3(k, k, 1f);

            // A stretched rect is (parent size + sizeDelta) wide; scaled by k it covers the parent when
            // sizeDelta = parent / k - parent.
            Vector2 delta = builtSize;
            if (fit != LandscapeFit.None)
            {
                delta.x = builtSize.x + size.x / k - size.x;
            }

            if (fit == LandscapeFit.Both)
            {
                delta.y = builtSize.y + size.y / k - size.y;
            }

            rect.sizeDelta = delta;
            rect.anchoredPosition = IsLandscape ? builtPosition + landscapeOffset : builtPosition;
        }
    }
}
