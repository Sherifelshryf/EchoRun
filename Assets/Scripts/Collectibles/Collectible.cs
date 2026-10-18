using UnityEngine;

namespace EchoRun
{
    public enum CollectibleType
    {
        /// <summary>Collected by the player only.</summary>
        EnergyCell,

        /// <summary>Collected by the active echo only.</summary>
        ResonanceSpark,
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

        private Vector3 bodyBaseScale;
        private bool hasBaseScale;

        public CollectibleType Type => type;
        public bool IsActive { get; private set; }
        public float SpawnTime { get; private set; }
        public Vector2 Position => transform.position;

        public void Spawn(Vector2 position, float runTime)
        {
            if (!hasBaseScale && body != null)
            {
                bodyBaseScale = body.localScale;
                hasBaseScale = true;
            }

            if (body != null)
            {
                body.localScale = Vector3.zero; // Animate() pops it in
            }

            transform.position = new Vector3(position.x, position.y, 0f);
            SpawnTime = runTime;
            IsActive = true;
            gameObject.SetActive(true);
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

        /// <summary>Spin, pulse and pop-in. Purely cosmetic; collision uses the root position only.</summary>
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
        }

        public void Despawn()
        {
            IsActive = false;
            gameObject.SetActive(false);
        }
    }
}
