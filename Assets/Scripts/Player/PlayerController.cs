using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace EchoRun
{
    /// <summary>
    /// Drag-to-steer movement: while a press is held, the orb moves toward the pointer (touch or mouse),
    /// clamped to the arena. Presses that begin over UI never steer.
    /// Ticked by GameManager every frame so movement, echo recording and playback run in a fixed order.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [Tooltip("Optional cosmetic motion trail; cleared when the player is repositioned.")]
        [SerializeField] private TrailRenderer trail;

        [Tooltip("Ring shown while the player holds a Phase Shield.")]
        [SerializeField] private SpriteRenderer shieldRing;

        [Tooltip("The orb sprite; blinks during the grace period after the shield breaks.")]
        [SerializeField] private SpriteRenderer body;

        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private PointerEventData uiPointerData;
        private EventSystem uiPointerEventSystem;

        private GameConfig config;
        private Arena arena;
        private Camera gameCamera;
        private bool controlEnabled;
        private bool pointerWasPressed;
        private bool pressBeganOverUI;
        private bool steering;

        public Vector2 Position => transform.position;
        public float Radius => config.playerRadius;

        /// <summary>True while a valid (non-UI) press is steering the orb.</summary>
        public bool IsSteering => steering;

        /// <summary>Whether the pointer was held down at the last tick (steering or not).</summary>
        public bool IsPressHeld => pointerWasPressed;

        public void Initialize(GameConfig gameConfig, Arena gameArena, Camera cam)
        {
            config = gameConfig;
            arena = gameArena;
            gameCamera = cam;
            arena.LayoutChanged += OnArenaLayoutChanged;
        }

        private void OnDestroy()
        {
            if (arena != null)
            {
                arena.LayoutChanged -= OnArenaLayoutChanged;
            }
        }

        /// <summary>
        /// Enables or disables steering. Normally a press in progress doesn't steer until it is released and pressed
        /// again. With <paramref name="continueHeldPress"/>, a press already held that didn't begin over UI steers
        /// at once (used when the resume countdown ends with the finger resting on the arena).
        /// </summary>
        public void SetControlEnabled(bool enabled, bool continueHeldPress = false)
        {
            controlEnabled = enabled;
            steering = enabled && continueHeldPress && pointerWasPressed && !pressBeganOverUI;
        }

        /// <summary>Shows the shield ring, and blinks the orb while invulnerable after the shield broke.</summary>
        public void SetShieldVisual(bool hasShield, bool inGrace)
        {
            shieldRing.enabled = hasShield;
            body.enabled = !inGrace || Mathf.Repeat(Time.unscaledTime * 8f, 1f) > 0.4f;
        }

        public void ResetTo(Vector2 position)
        {
            steering = false;
            transform.position = arena.Clamp(position, Radius);
            if (trail != null)
            {
                trail.Clear();
            }
        }

        public void Tick(float deltaTime)
        {
            // Track press edges ourselves (even while disabled) so a press that was already held
            // when control became enabled - such as the tap on PLAY - never starts steering.
            Pointer pointer = Pointer.current;
            bool pressed = pointer != null && pointer.press.isPressed;
            bool pressBegan = pressed && !pointerWasPressed;
            pointerWasPressed = pressed;

            // Remember where every press began, even while disabled (a press during the resume countdown counts).
            Vector2 screenPosition = pressed ? pointer.position.ReadValue() : Vector2.zero;
            if (pressBegan)
            {
                pressBeganOverUI = IsOverUI(screenPosition);
            }

            if (!controlEnabled || !pressed)
            {
                steering = false;
                return;
            }

            if (pressBegan)
            {
                steering = !pressBeganOverUI;
            }

            if (!steering)
            {
                return;
            }

            Vector2 target = gameCamera.ScreenToWorldPoint(screenPosition);
            Vector2 next = MovementMath.Step(Position, target, config.playerMaxSpeed, config.playerFollowSharpness, deltaTime);
            transform.position = arena.Clamp(next, Radius);
        }

        private bool IsOverUI(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            if (uiPointerData == null || uiPointerEventSystem != eventSystem)
            {
                uiPointerData = new PointerEventData(eventSystem);
                uiPointerEventSystem = eventSystem;
            }

            uiPointerData.Reset();
            uiPointerData.position = screenPosition;
            uiHits.Clear();
            eventSystem.RaycastAll(uiPointerData, uiHits);
            return uiHits.Count > 0;
        }

        private void OnArenaLayoutChanged(Rect bounds)
        {
            transform.position = arena.Clamp(Position, Radius);
        }
    }
}
