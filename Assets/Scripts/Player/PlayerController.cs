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
        private bool pressOutsideFixedStick;
        private bool steering;
        private Vector2 joystickOrigin;
        private Vector2 joystickTilt;
        private float joystickOutput;
        private Vector2 joystickVelocity;
        private Vector2 joystickRest;
        private bool joystickHasRest;

        public Vector2 Position => transform.position;
        public float Radius => config.playerRadius;

        /// <summary>True while a valid (non-UI) press is steering the orb.</summary>
        public bool IsSteering => steering;

        /// <summary>Whether the pointer was held down at the last tick (steering or not).</summary>
        public bool IsPressHeld => pointerWasPressed;

        /// <summary>
        /// Floating joystick instead of finger-follow: the stick appears where the press began and the orb moves
        /// in its direction, faster with more tilt (Swarm always; Classic when the Joystick setting is on).
        /// </summary>
        public bool UseJoystick { get; set; }

        /// <summary>True while the joystick is steering (for the on-screen stick).</summary>
        public bool JoystickActive => steering && UseJoystick;

        /// <summary>Joystick centre in screen pixels (follows the thumb if it slides past the rim).</summary>
        public Vector2 JoystickOrigin => joystickOrigin;

        /// <summary>Stick deflection, length 0..1.</summary>
        public Vector2 JoystickTilt => joystickTilt;

        /// <summary>True once the stick has a resting place (always for a fixed stick); it is then shown faintly.</summary>
        public bool JoystickHasRest => SettingsStore.FixedStick || joystickHasRest;

        /// <summary>Where the stick rests between touches, in screen pixels.</summary>
        public Vector2 JoystickRestOrigin => SettingsStore.FixedStick ? FixedStickCentre : joystickRest;

        /// <summary>Fixed-stick centre for the current orientation, in screen pixels (chosen with MOVE in Settings).</summary>
        public static Vector2 FixedStickCentre
        {
            get
            {
                Vector2 n = SettingsStore.FixedStickPosition(Screen.width > Screen.height);
                return new Vector2(n.x * Screen.width, n.y * Screen.height);
            }
        }

        /// <summary>A fixed stick only answers touches that start within this many radii of it.</summary>
        public const float FixedStickReach = 3f;

        /// <summary>Movement output 0..1 after dead zone and response curve (1 = full speed; the stick rim lights up).</summary>
        public float JoystickOutput => joystickOutput;

        /// <summary>
        /// Thumb travel for full tilt, in screen pixels (physical size when the screen reports its DPI), scaled by the
        /// STICK SIZE setting.
        /// </summary>
        public float JoystickRadiusPixels
        {
            get
            {
                float size = SettingsStore.JoystickSize;
                return JoystickMath.RadiusPixels(Screen.dpi, Mathf.Min(Screen.width, Screen.height),
                    config.joystickRadiusMillimetres * size, config.joystickRadius * size,
                    config.joystickMinRadius * size, config.joystickMaxRadius * size);
            }
        }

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
            joystickVelocity = Vector2.zero;
            steering = enabled && continueHeldPress && pointerWasPressed && !pressBeganOverUI && !pressOutsideFixedStick;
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
            joystickHasRest = false;
            joystickVelocity = Vector2.zero;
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
                pressOutsideFixedStick = false;
                if (UseJoystick && SettingsStore.FixedStick)
                {
                    joystickOrigin = FixedStickCentre;
                    pressOutsideFixedStick = (screenPosition - joystickOrigin).magnitude > FixedStickReach * JoystickRadiusPixels;
                }
                else
                {
                    joystickOrigin = UseJoystick
                        ? JoystickMath.PressOrigin(screenPosition, joystickRest, joystickHasRest, config.joystickReuseDistance * JoystickRadiusPixels)
                        : screenPosition;
                }
                joystickTilt = Vector2.zero;
                joystickOutput = 0f;
            }

            if (!controlEnabled || !pressed)
            {
                if (steering && UseJoystick)
                {
                    // The stick rests where it was used, so the thumb finds the same centre next time.
                    joystickRest = joystickOrigin;
                    joystickHasRest = true;
                }

                steering = false;
                joystickTilt = Vector2.zero;
                joystickOutput = 0f;
                joystickVelocity = Vector2.zero; // letting go stops at once: no drift or overshoot
                return;
            }

            if (pressBegan)
            {
                steering = !pressBeganOverUI && !pressOutsideFixedStick;
            }

            if (!steering)
            {
                return;
            }

            if (UseJoystick)
            {
                SteerWithJoystick(screenPosition, deltaTime);
                return;
            }

            Vector2 target = gameCamera.ScreenToWorldPoint(screenPosition);
            Vector2 next = MovementMath.Step(Position, target, config.playerMaxSpeed, config.playerFollowSharpness, deltaTime);
            transform.position = arena.Clamp(next, Radius);
        }

        private void SteerWithJoystick(Vector2 screenPosition, float deltaTime)
        {
            float radius = Mathf.Max(1f, JoystickRadiusPixels);

            // Floating base: only a thumb well past the rim drags it along, so it stays put in normal play.
            // A fixed stick never moves.
            if (!SettingsStore.FixedStick)
            {
                joystickOrigin = JoystickMath.FollowThumb(joystickOrigin, screenPosition, radius * Mathf.Max(1f, config.joystickFollowSlack));
            }
            Vector2 offset = screenPosition - joystickOrigin;
            joystickTilt = Vector2.ClampMagnitude(offset / radius, 1f);

            float exponent = JoystickMath.ResponseExponent(config.joystickResponseExponent, SettingsStore.JoystickResponse);
            Vector2 output = JoystickMath.Output(offset, radius, config.joystickStillSpot, config.joystickDeadZone,
                config.joystickPrecisionSpeed, config.joystickOuterSaturation, exponent);
            joystickOutput = output.magnitude;

            // Light smoothing filters thumb jitter so small corrections stay small. SPEED scales the top speed.
            float topSpeed = config.joystickSpeed * SettingsStore.JoystickSpeed;
            joystickVelocity = JoystickMath.Approach(joystickVelocity, output * topSpeed, config.joystickSmoothing, deltaTime);
            if (joystickVelocity.sqrMagnitude < 1e-8f)
            {
                return;
            }

            transform.position = arena.Clamp(Position + joystickVelocity * deltaTime, Radius);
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
