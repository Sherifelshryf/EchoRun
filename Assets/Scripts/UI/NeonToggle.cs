using System;
using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// Neon on/off switch: a rounded track that fills with the accent colour and a glowing knob that slides
    /// across. Tapping flips it. Animates on unscaled time (works while paused).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class NeonToggle : MonoBehaviour
    {
        [SerializeField] private Image track;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Text stateLabel;
        [SerializeField] private Color accent = Color.cyan;
        [SerializeField] private float knobTravel = 44f;

        private bool value;
        private float position;
        private Button button;

        public bool Value => value;

        public event Action<bool> Changed;

        /// <summary>Sets the value without raising Changed (used when loading settings).</summary>
        public void SetWithoutNotify(bool on)
        {
            value = on;
            position = on ? 1f : 0f;
            Apply();
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(Flip);
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(Flip);
            }
        }

        private void Flip()
        {
            value = !value;
            Changed?.Invoke(value);
        }

        private void Update()
        {
            float target = value ? 1f : 0f;
            if (!Mathf.Approximately(position, target))
            {
                position = Mathf.MoveTowards(position, target, Time.unscaledDeltaTime * 7f);
                Apply();
            }
        }

        private void Apply()
        {
            Color c = accent;
            c.a = Mathf.Lerp(0.14f, 0.9f, position);
            track.color = c;
            knob.anchoredPosition = new Vector2(Mathf.Lerp(-knobTravel, knobTravel, position), 0f);
            stateLabel.text = value ? "ON" : "OFF";
            stateLabel.color = value ? accent : new Color(0.62f, 0.68f, 0.82f, 1f);
        }
    }
}
