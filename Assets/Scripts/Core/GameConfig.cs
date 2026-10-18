using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Single home for gameplay tuning values. Lives at Assets/Settings/GameConfig.asset.
    /// The scene builder creates this asset once and never overwrites it, so tune here.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Echo Run/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Arena (world units)")]
        [Tooltip("Playable arena width. Height adapts to the screen aspect ratio.")]
        [Min(1f)] public float arenaWidth = 8f;

        [Tooltip("Smallest allowed arena height as a multiple of its width.")]
        [Min(0.5f)] public float minHeightRatio = 1.2f;

        [Tooltip("Largest allowed arena height as a multiple of its width. Keeps the arena compact on very tall phones.")]
        [Min(0.5f)] public float maxHeightRatio = 1.8f;

        [Min(0.01f)] public float borderThickness = 0.08f;

        [Header("Screen reservations (fraction of screen size, inside the safe area)")]
        [Tooltip("Band at the top of the screen kept free for the HUD.")]
        [Range(0f, 0.4f)] public float topReservedFraction = 0.1f;

        [Range(0f, 0.4f)] public float bottomReservedFraction = 0.04f;

        [Range(0f, 0.2f)] public float sideMarginFraction = 0.04f;

        [Header("Player movement")]
        [Tooltip("Radius used for arena clamping and (later) collisions. The orb's visual size matches it.")]
        [Min(0.05f)] public float playerRadius = 0.275f;

        [Tooltip("Top speed in world units per second while steering toward the finger.")]
        [Min(0.1f)] public float playerMaxSpeed = 14f;

        [Tooltip("How quickly the orb closes the gap to the finger when near it (per second). Higher feels snappier.")]
        [Min(0.1f)] public float playerFollowSharpness = 18f;

        [Header("Palette")]
        public Color backgroundColor = new Color(0.027f, 0.035f, 0.075f, 1f);
        public Color arenaFloorColor = new Color(0.047f, 0.066f, 0.13f, 1f);
        public Color arenaBorderColor = new Color(0.18f, 0.9f, 0.84f, 0.75f);
        public Color playerColor = new Color(0.25f, 0.96f, 1f, 1f);
        public Color echoColor = new Color(0.72f, 0.3f, 1f, 0.6f);
    }
}
