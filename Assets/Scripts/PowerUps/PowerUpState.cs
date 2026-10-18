using System;

namespace EchoRun
{
    /// <summary>
    /// Power-up rules for one run, independent of Unity objects so they can be unit tested:
    /// one timed power-up at a time (a new one replaces it), a separate Shield with at most one charge,
    /// a charge meter filled by energy cells that grants the Shield, and unlock gating.
    /// </summary>
    public class PowerUpState
    {
        private readonly GameConfig config;
        private PowerUpType active;

        public PowerUpState(GameConfig gameConfig)
        {
            config = gameConfig;
        }

        public bool HasActive { get; private set; }
        public PowerUpType Active => active;
        public float Remaining { get; private set; }
        public float Duration { get; private set; }
        public bool HasShield { get; private set; }

        /// <summary>Seconds of invulnerability left after the shield absorbed a hit.</summary>
        public float GraceRemaining { get; private set; }

        public int MeterCells { get; private set; }
        public int MeterTarget { get; private set; } = 1;

        /// <summary>How many entries of GameConfig.powerUpUnlockOrder are available this run.</summary>
        public int UnlockedCount { get; set; }

        public event Action<PowerUpType> Activated;
        public event Action<PowerUpType> Ended;
        public event Action ShieldGained;
        public event Action ShieldUsed;

        public bool IsActive(PowerUpType type)
        {
            return HasActive && active == type;
        }

        public bool EchoFrozen => IsActive(PowerUpType.EchoFreeze);
        public bool EchoHarmless => IsActive(PowerUpType.GhostEcho) || GraceRemaining > 0f;
        public int ScoreMultiplier => IsActive(PowerUpType.ScoreDouble) ? 2 : 1;

        public bool IsUnlocked(PowerUpType type)
        {
            PowerUpType[] order = config.powerUpUnlockOrder;
            if (order == null)
            {
                return false;
            }

            for (int i = 0; i < order.Length && i < UnlockedCount; i++)
            {
                if (order[i] == type)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Clears everything for a new run. Ending an active power-up raises <see cref="Ended"/>.</summary>
        public void ResetForRun(int meterTarget)
        {
            EndActive();
            HasShield = false;
            GraceRemaining = 0f;
            MeterCells = 0;
            MeterTarget = Math.Max(1, meterTarget);
        }

        public void Grant(PowerUpType type)
        {
            if (type == PowerUpType.Shield)
            {
                if (!HasShield)
                {
                    HasShield = true;
                    ShieldGained?.Invoke();
                }

                return;
            }

            // One timed power-up at a time: a new one replaces the current one.
            EndActive();
            active = type;
            HasActive = true;
            Duration = config.GetPowerUp(type).duration;
            Remaining = Duration;
            Activated?.Invoke(type);
        }

        public void EndActive()
        {
            if (!HasActive)
            {
                return;
            }

            PowerUpType ended = active;
            HasActive = false;
            Remaining = 0f;
            Ended?.Invoke(ended);
        }

        /// <param name="realDeltaTime">Unscaled seconds: durations are real time even during Slow Time.</param>
        public void Tick(float realDeltaTime)
        {
            if (GraceRemaining > 0f)
            {
                GraceRemaining = Math.Max(0f, GraceRemaining - realDeltaTime);
            }

            if (HasActive)
            {
                Remaining -= realDeltaTime;
                if (Remaining <= 0f)
                {
                    EndActive();
                }
            }
        }

        /// <summary>
        /// Called when the echo touches the player. True if the hit is absorbed (by an existing grace period or by
        /// consuming the shield, which starts a grace period so the player can get clear).
        /// </summary>
        public bool TryAbsorbHit()
        {
            if (GraceRemaining > 0f)
            {
                return true;
            }

            if (!HasShield)
            {
                return false;
            }

            HasShield = false;
            GraceRemaining = config.shieldGraceSeconds;
            ShieldUsed?.Invoke();
            return true;
        }

        /// <summary>One energy cell toward the Shield. Paused while a shield is held or before it is unlocked.</summary>
        public void AddMeterCell()
        {
            if (HasShield || !IsUnlocked(PowerUpType.Shield))
            {
                return;
            }

            MeterCells++;
            if (MeterCells >= MeterTarget)
            {
                MeterCells = 0;
                Grant(PowerUpType.Shield);
            }
        }

        /// <summary>Random unlocked timed power-up other than the active one. False if none is available.</summary>
        public bool TryPickTimed(Random rng, out PowerUpType type)
        {
            type = PowerUpType.EchoFreeze;
            PowerUpType[] order = config.powerUpUnlockOrder;
            if (order == null)
            {
                return false;
            }

            int candidates = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                // Pass 0 counts candidates; pass 1 picks the chosen one without allocating a list.
                int pick = pass == 1 ? rng.Next(candidates) : -1;
                int seen = 0;
                for (int i = 0; i < order.Length && i < UnlockedCount; i++)
                {
                    PowerUpType t = order[i];
                    if (t == PowerUpType.Shield || IsActive(t))
                    {
                        continue;
                    }

                    if (pass == 1 && seen == pick)
                    {
                        type = t;
                        return true;
                    }

                    seen++;
                }

                candidates = seen;
                if (candidates == 0)
                {
                    return false;
                }
            }

            return false;
        }
    }
}
