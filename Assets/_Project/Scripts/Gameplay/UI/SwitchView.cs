using System;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>On/off switch: a track whose knob slides between the two ends. Raises <see cref="Toggled"/> when clicked.</summary>
    public sealed class SwitchView : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image track;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Color onColor = Color.green;
        [SerializeField] private Color offColor = Color.gray;
        [Tooltip("Horizontal knob position (anchored x) when on; off is the negative of it.")]
        [SerializeField] private float knobTravel = 40f;
        [SerializeField, Min(1f)] private float knobSpeed = 10f;

        private float _position;

        public event Action<bool> Toggled;

        public bool IsOn { get; private set; }
        public UnityEngine.UI.Button Button => button;

        private void Awake()
        {
            if (button != null) button.onClick.AddListener(OnClick);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnClick);
        }

        /// <summary>Shows a state without raising <see cref="Toggled"/>; <paramref name="animate"/> slides the knob.</summary>
        public void SetOn(bool on, bool animate)
        {
            IsOn = on;
            if (track != null) track.color = on ? onColor : offColor;
            if (!animate) _position = on ? 1f : 0f;
            ApplyKnob();
        }

        private void Update()
        {
            float target = IsOn ? 1f : 0f;
            if (Mathf.Approximately(_position, target)) return;

            _position = Mathf.MoveTowards(_position, target, knobSpeed * Time.unscaledDeltaTime);
            ApplyKnob();
        }

        private void ApplyKnob()
        {
            if (knob != null) knob.anchoredPosition = new Vector2(Mathf.Lerp(-knobTravel, knobTravel, Easing.InOutCubic(_position)), 0f);
        }

        private void OnClick()
        {
            SetOn(!IsOn, animate: true);
            Toggled?.Invoke(IsOn);
        }
    }
}
