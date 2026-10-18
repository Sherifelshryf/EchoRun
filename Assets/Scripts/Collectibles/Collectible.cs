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

        public CollectibleType Type => type;
        public bool IsActive { get; private set; }
        public float SpawnTime { get; private set; }
        public Vector2 Position => transform.position;

        public void Spawn(Vector2 position, float runTime)
        {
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

        public void Despawn()
        {
            IsActive = false;
            gameObject.SetActive(false);
        }
    }
}
