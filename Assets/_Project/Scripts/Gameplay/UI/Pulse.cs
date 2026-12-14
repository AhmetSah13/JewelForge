using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Slowly pulses a <see cref="CanvasGroup"/>'s alpha and scale, to mark something as "play this next".</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class Pulse : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float period = 1.6f;
        [SerializeField, Range(0f, 1f)] private float minAlpha = 0.45f;
        [SerializeField, Range(0f, 0.3f)] private float scaleAmount = 0.04f;

        private CanvasGroup _group;

        private void Awake() => _group = GetComponent<CanvasGroup>();

        private void Update()
        {
            float wave = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / period);
            _group.alpha = Mathf.Lerp(minAlpha, 1f, wave);
            transform.localScale = Vector3.one * (1f + scaleAmount * wave);
        }
    }
}
