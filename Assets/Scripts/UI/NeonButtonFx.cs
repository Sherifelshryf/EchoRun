using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// Neon outline button look: a dark tinted fill, a glowing outline and glowing label. Pressing pops the
    /// button down and fills it in; "selected" (difficulty) keeps it filled with a dark label. Primary buttons
    /// breathe gently. Runs on unscaled time so it works while the game is paused.
    /// </summary>
    public class NeonButtonFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private Image fill;
        [SerializeField] private Image glow;
        [SerializeField] private Image outline;
        [SerializeField] private Text label;
        [SerializeField] private Color accent = Color.cyan;
        [SerializeField] private Color selectedLabelColor = Color.black;
        [SerializeField] private bool breathe;

        private const float IdleFill = 0.1f;
        private const float PressedFill = 0.45f;
        private const float SelectedFill = 0.92f;

        private bool pressed;
        private bool selected;
        private float fillAmount = IdleFill;
        private float scale = 1f;

        public bool Selected => selected;

        /// <summary>Raised when any neon button is pressed (AudioManager plays the tap sound).</summary>
        public static event System.Action Pressed;

        public void SetSelected(bool value)
        {
            selected = value;
            label.color = selected ? selectedLabelColor : accent;
        }

        private void OnEnable()
        {
            pressed = false;
            scale = 1f;
            transform.localScale = Vector3.one;
            fillAmount = selected ? SelectedFill : IdleFill;
            Apply(0f);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
            Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pressed = false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float targetFill = selected ? SelectedFill : pressed ? PressedFill : IdleFill;
            fillAmount = Mathf.MoveTowards(fillAmount, targetFill, dt * 4f);
            scale = Mathf.MoveTowards(scale, pressed ? 0.93f : 1f, dt * 1.6f);
            transform.localScale = new Vector3(scale, scale, 1f);
            Apply(Time.unscaledTime);
        }

        private void Apply(float time)
        {
            Color c = accent;
            c.a = fillAmount;
            fill.color = c;

            float glowAlpha = selected || pressed ? 0.85f : 0.5f;
            if (breathe && !pressed)
            {
                glowAlpha += 0.25f * (0.5f + 0.5f * Mathf.Sin(time * 2.4f));
            }

            c.a = glowAlpha;
            glow.color = c;
            c.a = 1f;
            outline.color = c;
        }
    }
}
