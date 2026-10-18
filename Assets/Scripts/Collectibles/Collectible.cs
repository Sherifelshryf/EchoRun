using UnityEngine;

namespace EchoRun
{
    public enum CollectibleType
    {
        /// <summary>Collected by the player (and by the echo during Echo Ally).</summary>
        EnergyCell,

        /// <summary>Collected by the active echo only.</summary>
        ResonanceSpark,

        /// <summary>Arena power-up orb, collected by the player only. Its effect is in <see cref="Collectible.PowerUp"/>.</summary>
        PowerUp,
    }

    /// <summary>
    /// A pooled pickup. Holds its type and collected state; who may collect it, its radius and its value
    /// are decided by <see cref="CollectibleSpawner"/>.
    /// </summary>
    public class Collectible : MonoBehaviour
    {
        [SerializeField] private CollectibleType type;

        [Header("Idle animation (visual only)")]
        [SerializeField] private Transform body;
        [SerializeField] private float spinDegreesPerSecond = 40f;
        [SerializeField] private float pulseAmount = 0.06f;
        [SerializeField] private float pulseRate = 1.5f;
        [Tooltip("Seconds of the 'pop in' when the pickup appears.")]
        [SerializeField] private float appearDuration = 0.25f;
        [Tooltip("Seconds before expiry when an expiring pickup starts blinking.")]
        [SerializeField] private float blinkSeconds = 1.5f;

        private Vector3 bodyBaseScale;
        private bool hasBaseScale;
        private SpriteRenderer[] renderers;

        public CollectibleType Type => type;
        public bool IsActive { get; private set; }
        public float SpawnTime { get; private set; }

        /// <summary>Run time at which the pickup disappears by itself; infinity if it never does.</summary>
        public float ExpiresAt { get; private set; } = float.PositiveInfinity;

        /// <summary>The effect of a power-up orb (meaningless for other types).</summary>
        public PowerUpType PowerUp { get; private set; }

        public Vector2 Position => transform.position;

        public void Spawn(Vector2 position, float runTime)
        {
            Spawn(position, runTime, float.PositiveInfinity, default);
        }

        public void Spawn(Vector2 position, float runTime, float expiresAt, PowerUpType powerUp)
        {
            if (!hasBaseScale && body != null)
            {
                bodyBaseScale = body.localScale;
                hasBaseScale = true;
                renderers = body.GetComponentsInChildren<SpriteRenderer>(true);
            }

            if (body != null)
            {
                body.localScale = Vector3.zero; // Animate() pops it in
            }

            transform.position = new Vector3(position.x, position.y, 0f);
            SpawnTime = runTime;
            ExpiresAt = expiresAt;
            PowerUp = powerUp;
            IsActive = true;
            gameObject.SetActive(true);
            SetVisible(true);
        }

        /// <summary>Recolours the shape (full colour) and its glow (faint). Used for power-up orbs.</summary>
        public void SetTint(Color color)
        {
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                Color c = color;
                c.a = i == 0 ? color.a : color.a * 0.45f;
                renderers[i].color = c;
            }
        }

        /// <summary>Moves the pickup toward a point (used by Magnet).</summary>
        public void MoveTowards(Vector2 target, float maxDistance)
        {
            Vector2 p = Vector2.MoveTowards(Position, target, maxDistance);
            transform.position = new Vector3(p.x, p.y, 0f);
        }

        /// <summary>Deactivates the pickup. Returns false if it was already inactive, so it can only pay out once.</summary>
        public bool TryCollect()
        {
            if (!IsActive)
            {
                return false;
            }

            Despawn();
            return true;
        }

        /// <summary>Spin, pulse, pop-in and expiry blink. Purely cosmetic; collision uses the root position only.</summary>
        public void Animate(float runTime)
        {
            if (body == null || !hasBaseScale)
            {
                return;
            }

            float age = runTime - SpawnTime;
            float appear = appearDuration > 0f ? Mathf.Clamp01(age / appearDuration) : 1f;
            // Ease-out-back: overshoots slightly, then settles.
            float pop = 1f + 2.2f * Mathf.Pow(appear - 1f, 3f) + 1.2f * Mathf.Pow(appear - 1f, 2f);
            float pulse = 1f + pulseAmount * Mathf.Sin(age * pulseRate * 2f * Mathf.PI);
            body.localScale = bodyBaseScale * (pop * pulse);
            body.localRotation = Quaternion.Euler(0f, 0f, age * spinDegreesPerSecond);

            float remaining = ExpiresAt - runTime;
            SetVisible(remaining > blinkSeconds || Mathf.Repeat(remaining * 5f, 1f) > 0.35f);
        }

        public void Despawn()
        {
            IsActive = false;
            gameObject.SetActive(false);
        }

        private void SetVisible(bool visible)
        {
            if (renderers == null)
            {
                return;
            }

            foreach (SpriteRenderer r in renderers)
            {
                r.enabled = visible;
            }
        }
    }
}
