using System;
using UnityEngine;

namespace EchoRun
{
    public enum PowerUpType
    {
        /// <summary>Passive: absorbs one echo hit. Earned from the charge meter.</summary>
        Shield,

        /// <summary>The echo stops, then catches up along the route.</summary>
        EchoFreeze,

        /// <summary>The echo is harmless.</summary>
        GhostEcho,

        /// <summary>The echo also collects energy cells.</summary>
        EchoAlly,

        /// <summary>Nearby energy cells drift toward the player.</summary>
        Magnet,

        /// <summary>All points count double.</summary>
        ScoreDouble,

        /// <summary>Everything runs slower.</summary>
        SlowTime,

        /// <summary>Swarm only: a rare orb that removes your oldest echo. Never offered in Classic.</summary>
        ClearEcho,
    }

    [Serializable]
    public class PowerUpDefinition
    {
        public PowerUpType type;
        [Tooltip("Shown on orbs, popups and the HUD.")]
        public string displayName = "";
        [Tooltip("One line shown when the power-up is unlocked.")]
        public string description = "";
        [Tooltip("Seconds of real time the effect lasts (ignored for Shield).")]
        [Min(0f)] public float duration = 3f;
        public Color color = Color.white;

        public PowerUpDefinition()
        {
        }

        public PowerUpDefinition(PowerUpType type, string displayName, string description, float duration, Color color)
        {
            this.type = type;
            this.displayName = displayName;
            this.description = description;
            this.duration = duration;
            this.color = color;
        }
    }
}
