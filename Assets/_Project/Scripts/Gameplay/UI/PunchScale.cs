using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Briefly enlarges a UI element and lets it spring back, to acknowledge a changed value.</summary>
    public sealed class PunchScale : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float duration = 0.28f;

        private float _amount;
        private float _elapsed = float.MaxValue;

        public void Play(float amount = 0.18f)
        {
            _amount = amount;
            _elapsed = 0f;
        }

        private void OnDisable()
        {
            _elapsed = float.MaxValue;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            if (_elapsed >= duration) return;

            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / duration);
            // A quick rise and a damped fall: sin over half a period, fading out.
            float factor = 1f + _amount * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 2.2f)) * (1f - t);
            transform.localScale = Vector3.one * factor;
        }
    }
}
