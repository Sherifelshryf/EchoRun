using System;
using UnityEngine;

namespace EchoRun
{
    /// <summary>A difficulty preset. Difficulty only changes how much of the echo's upcoming route is drawn.</summary>
    [Serializable]
    public class DifficultySetting
    {
        public string name = "EASY";

        [Tooltip("Seconds of the echo's upcoming route drawn ahead of it. At or above echoDelay the whole route is shown.")]
        [Min(0f)] public float routeVisibleSeconds = 5f;

        [Tooltip("One-line explanation shown on the menu.")]
        public string description = "";

        [Tooltip("Multiplies the arena power-up orb interval and the Shield meter cost. Higher = rarer.")]
        [Min(0.1f)] public float powerUpRarity = 1f;

        public DifficultySetting()
        {
        }

        public DifficultySetting(string name, float routeVisibleSeconds, string description, float powerUpRarity)
        {
            this.name = name;
            this.routeVisibleSeconds = routeVisibleSeconds;
            this.description = description;
            this.powerUpRarity = powerUpRarity;
        }
    }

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

        [Tooltip("Largest allowed arena height as a multiple of its width. 2.2 lets 20:9 and 21:9 phones fill the screen.")]
        [Min(0.5f)] public float maxHeightRatio = 2.2f;

        [Min(0.01f)] public float borderThickness = 0.08f;

        [Header("Screen reservations (fraction of screen size, inside the safe area)")]
        [Tooltip("Band at the top of the screen kept free for the HUD.")]
        [Range(0f, 0.4f)] public float topReservedFraction = 0.13f;
        [Tooltip("Top band on a landscape screen (Swarm), where HudLayout draws the bar 1.5x larger in one row.")]
        [Range(0f, 0.4f)] public float landscapeTopReservedFraction = 0.15f;

        [Range(0f, 0.4f)] public float bottomReservedFraction = 0.04f;

        [Range(0f, 0.2f)] public float sideMarginFraction = 0.04f;

        [Header("Player movement")]
        [Tooltip("Radius used for arena clamping and (later) collisions. The orb's visual size matches it.")]
        [Min(0.05f)] public float playerRadius = 0.275f;

        [Tooltip("Top speed in world units per second while steering toward the finger. Normal drags stay under it, so the orb sits on the finger; it only limits jumps to a far-away new touch.")]
        [Min(0.1f)] public float playerMaxSpeed = 40f;

        [Tooltip("0 = the orb stays exactly under the finger (no input lag). Above 0 it eases toward the finger, closing this fraction per second (smoother but laggier).")]
        [Min(0f)] public float playerFollowSharpness = 0f;

        [Header("Joystick (Swarm, and Classic when the Joystick setting is on)")]
        [Tooltip("Speed at full tilt, world units per second.")]
        [Min(0.1f)] public float joystickSpeed = 7f;
        [Tooltip("Thumb travel for full tilt, in millimetres (same size under the thumb on every phone).")]
        [Range(3f, 25f)] public float joystickRadiusMillimetres = 6.5f;
        [Tooltip("Thumb travel as a fraction of the screen's short side when the screen doesn't report its DPI.")]
        [Range(0.03f, 0.3f)] public float joystickRadius = 0.07f;
        [Tooltip("Limits for the stick size, as fractions of the screen's short side.")]
        [Range(0.02f, 0.3f)] public float joystickMinRadius = 0.05f;
        [Range(0.03f, 0.4f)] public float joystickMaxRadius = 0.11f;
        [Tooltip("Full speed is reached at this fraction of the radius, before the rim.")]
        [Range(0.5f, 1f)] public float joystickOuterSaturation = 0.9f;
        [Tooltip("Response curve: 1 = linear, higher = finer control at small tilts (full speed is unchanged).")]
        [Range(1f, 3f)] public float joystickResponseExponent = 1.7f;
        [Tooltip("Smoothing while steering, per second (0 = none). Filters thumb jitter; letting go still stops at once.")]
        [Min(0f)] public float joystickSmoothing = 16f;
        [Tooltip("A new touch within this many radii of where the stick last rested reuses that centre.")]
        [Range(0f, 4f)] public float joystickReuseDistance = 1.5f;
        [Tooltip("The stick's base only slides after the thumb once it is this many radii from the centre (higher = base stays put).")]
        [Range(1f, 6f)] public float joystickFollowSlack = 2.5f;
        [Tooltip("Precision zone: tilt up to this fraction of the radius moves slowly (up to joystickPrecisionSpeed).")]
        [Range(0f, 0.6f)] public float joystickDeadZone = 0.2f;
        [Tooltip("Speed at the edge of the precision zone, as a fraction of joystickSpeed.")]
        [Range(0f, 0.6f)] public float joystickPrecisionSpeed = 0.18f;
        [Tooltip("Tiny still spot at the centre (fraction of the radius) so a resting thumb doesn't drift.")]
        [Range(0f, 0.2f)] public float joystickStillSpot = 0.03f;

        [Header("Swarm mode")]
        [Tooltip("Warning before a new echo appears at the run's start point (it is harmless meanwhile).")]
        [Min(0.2f)] public float swarmEchoWarnSeconds = 1.5f;
        [Range(1, 60)] public int swarmMaxEchoes = 30;
        public int swarmOrbScore = 1;
        [Tooltip("Each new echo arrives at least this many seconds after the previous one, so a quick orb streak spreads the echoes along your route instead of bunching them on your tail.")]
        [Min(0f)] public float swarmEchoMinGap = 3f;
        [Min(0f)] public float swarmOrbMinDistanceFromPlayer = 4.5f;
        [Min(0f)] public float swarmOrbMinDistanceFromEchoes = 1.6f;
        [Tooltip("Orbs never appear this close to the start point, where every echo emerges.")]
        [Min(0f)] public float swarmOrbMinDistanceFromStart = 2.5f;
        [Tooltip("Recorded history kept for Swarm echoes (each replays the run from its start).")]
        [Min(10f)] public float swarmHistorySeconds = 600f;
        [Tooltip("Near miss: passing within this distance of an echo's hit range without touching it.")]
        [Min(0.05f)] public float swarmNearMissMargin = 0.45f;
        public int swarmNearMissScore = 1;
        [Tooltip("Orbs collected within this many seconds of each other build a combo (x2, x3, ...).")]
        [Min(0.2f)] public float swarmComboWindow = 2.5f;
        [Range(1, 10)] public int swarmMaxCombo = 5;
        [Tooltip("Chance that a rare clear orb (removes your oldest echo) appears after a pickup, once 3+ echoes are out.")]
        [Range(0f, 1f)] public float swarmClearOrbChance = 0.22f;
        [Range(1, 30)] public int swarmClearOrbMinEchoes = 3;

        [Header("Echo")]
        [Tooltip("Seconds between the player's movement and the echo replaying it.")]
        [Min(0.5f)] public float echoDelay = 5f;

        [Tooltip("Minimum seconds between recorded path samples. Keep below one frame (1/60 s) so phones record every frame; playback interpolates between samples.")]
        [Range(0.005f, 0.2f)] public float echoSampleInterval = 0.01f;

        [Tooltip("History kept beyond the delay, in seconds, as a safety margin.")]
        [Min(0f)] public float echoHistoryBufferSeconds = 1f;

        [Tooltip("How long the 'echo incoming' cue shows before the echo appears and becomes dangerous.")]
        [Min(0f)] public float echoCueDuration = 1.5f;

        [Header("Difficulty")]
        [Tooltip("Ordered easiest first. The menu shows one button per entry.")]
        public DifficultySetting[] difficulties =
        {
            new DifficultySetting("EASY", 5f, "Your whole route is shown", 1f),
            new DifficultySetting("NORMAL", 2.5f, "Route shown 2.5 s ahead of the echo, fewer power-ups", 1.4f),
            new DifficultySetting("HARD", 1f, "Route shown 1 s ahead of the echo, rare power-ups", 1.8f),
        };

        [Header("Echo route line")]
        [Min(0.01f)] public float routeWidth = 0.32f;
        [Range(0f, 1f)] public float routeAlpha = 0.7f;
        [Tooltip("On harder difficulties the route fades out over this many seconds instead of ending abruptly.")]
        [Min(0.01f)] public float routeFadeSeconds = 0.7f;

        [Header("Power-ups")]
        public PowerUpDefinition[] powerUps =
        {
            new PowerUpDefinition(PowerUpType.Shield, "SHIELD", "Fill the energy meter to earn a shield that absorbs one echo hit.", 0f, new Color(0.85f, 1f, 1f, 1f)),
            new PowerUpDefinition(PowerUpType.EchoFreeze, "ECHO FREEZE", "Your echo stops, then hurries along your route to catch up.", 2.5f, new Color(0.55f, 0.85f, 1f, 1f)),
            new PowerUpDefinition(PowerUpType.GhostEcho, "GHOST ECHO", "Your echo turns harmless for a few seconds.", 3f, new Color(0.9f, 0.88f, 1f, 1f)),
            new PowerUpDefinition(PowerUpType.Magnet, "MAGNET", "Nearby energy drifts toward you.", 5f, new Color(1f, 0.58f, 0.25f, 1f)),
            new PowerUpDefinition(PowerUpType.ScoreDouble, "SCORE x2", "All points count double.", 6f, new Color(1f, 0.4f, 0.45f, 1f)),
            new PowerUpDefinition(PowerUpType.EchoAlly, "ECHO ALLY", "Your echo collects energy for you.", 5f, new Color(0.45f, 1f, 0.6f, 1f)),
            new PowerUpDefinition(PowerUpType.SlowTime, "SLOW TIME", "Everything, including your echo, slows down.", 3f, new Color(0.35f, 0.6f, 1f, 1f)),
        };

        [Tooltip("One power-up unlocks per completed run, in this order. The first run has none.")]
        public PowerUpType[] powerUpUnlockOrder =
        {
            PowerUpType.Shield, PowerUpType.EchoFreeze, PowerUpType.GhostEcho, PowerUpType.Magnet,
            PowerUpType.ScoreDouble, PowerUpType.EchoAlly, PowerUpType.SlowTime,
        };

        [Tooltip("Energy cells needed to earn a Shield on Easy (multiplied by the difficulty's power-up rarity).")]
        [Min(1)] public int shieldMeterCells = 8;
        [Tooltip("Seconds between arena power-up orbs on Easy (multiplied by the difficulty's power-up rarity).")]
        [Min(1f)] public float powerUpOrbInterval = 12f;
        [Min(1f)] public float powerUpOrbLifetime = 7f;
        [Min(0.05f)] public float powerUpOrbRadius = 0.28f;
        [Tooltip("Seconds of invulnerability after the shield absorbs a hit.")]
        [Min(0f)] public float shieldGraceSeconds = 1.2f;
        [Tooltip("Speed multiplier the echo uses to catch up after Echo Freeze.")]
        [Min(1.05f)] public float freezeCatchUpRate = 1.5f;
        [Tooltip("The echo never falls further behind than echoDelay plus this many seconds.")]
        [Min(0f)] public float maxEchoExtraLag = 4f;
        [Min(0f)] public float magnetRadius = 3.5f;
        [Min(0f)] public float magnetSpeed = 7f;
        [Range(0.1f, 1f)] public float slowTimeScale = 0.5f;

        [Header("Pause")]
        [Tooltip("Countdown after Resume before play continues, so the player can get their finger back in place.")]
        [Min(0f)] public float resumeCountdownSeconds = 3f;

        [Header("Echo collision")]
        [Tooltip("How much the player and echo circles may overlap before it counts as a hit (world units). Makes grazes forgiving.")]
        [Min(0f)] public float echoHitForgiveness = 0.08f;

        [Header("Energy cells (player collects)")]
        public int energyCellScore = 10;
        [Min(0.05f)] public float energyCellRadius = 0.22f;
        [Range(0, 10)] public int maxEnergyCells = 3;
        [Tooltip("Seconds between energy cell spawns while below the maximum.")]
        [Min(0.1f)] public float energyCellSpawnInterval = 1.5f;
        [Min(0f)] public float cellMinDistanceFromPlayer = 1.8f;
        [Min(0f)] public float cellMinDistanceFromEcho = 1.5f;

        [Header("Resonance sparks (echo collects)")]
        public int resonanceSparkScore = 25;
        [Min(0.05f)] public float resonanceSparkRadius = 0.2f;
        [Range(0, 5)] public int maxResonanceSparks = 2;
        [Min(0.1f)] public float resonanceSparkSpawnInterval = 3f;
        [Tooltip("A spark is placed on a path point the player left at least this many seconds ago.")]
        [Min(0f)] public float sparkMinPathAge = 1f;
        [Tooltip("The echo reaches a new spark no sooner than this many seconds after it appears.")]
        [Min(0f)] public float sparkMinLeadTime = 1.5f;
        [Min(0f)] public float sparkMinDistanceFromPlayer = 1.2f;
        [Min(0f)] public float sparkMinDistanceFromEcho = 1.2f;

        [Header("Pickup placement")]
        [Tooltip("Extra gap between a pickup's edge and the arena wall.")]
        [Min(0f)] public float pickupWallMargin = 0.35f;
        [Min(0f)] public float minDistanceBetweenPickups = 1f;

        [Header("Palette")]
        public Color backgroundColor = new Color(0.027f, 0.035f, 0.075f, 1f);
        public Color arenaFloorColor = new Color(0.047f, 0.066f, 0.13f, 1f);
        public Color arenaBorderColor = new Color(0.18f, 0.9f, 0.84f, 0.75f);
        public Color playerColor = new Color(0.25f, 0.96f, 1f, 1f);
        public Color echoColor = new Color(0.72f, 0.3f, 1f, 0.6f);
        public Color energyCellColor = new Color(1f, 0.82f, 0.3f, 1f);
        public Color resonanceSparkColor = new Color(1f, 0.38f, 0.84f, 1f);

        [Header("Echo power-up looks")]
        [Tooltip("Ghost Echo: a pale, passive colour so it reads as harmless (no violet, no glow).")]
        public Color echoGhostColor = new Color(0.86f, 0.9f, 0.95f, 1f);
        [Tooltip("Echo Freeze: icy core and glow (the violet ring stays: still dangerous).")]
        public Color echoFrozenColor = new Color(0.78f, 0.93f, 1f, 1f);
        [Tooltip("Ghost Echo flashes back to its dangerous colour this many seconds before it ends.")]
        [Min(0f)] public float ghostEndWarningSeconds = 0.75f;

        public PowerUpDefinition GetPowerUp(PowerUpType type)
        {
            if (powerUps != null)
            {
                foreach (PowerUpDefinition definition in powerUps)
                {
                    if (definition.type == type)
                    {
                        return definition;
                    }
                }
            }

            return new PowerUpDefinition(type, type.ToString().ToUpperInvariant(), "", 3f, Color.white);
        }

        public DifficultySetting GetDifficulty(int index)
        {
            if (difficulties == null || difficulties.Length == 0)
            {
                return new DifficultySetting("EASY", echoDelay, "", 1f);
            }

            return difficulties[Mathf.Clamp(index, 0, difficulties.Length - 1)];
        }
    }
}
