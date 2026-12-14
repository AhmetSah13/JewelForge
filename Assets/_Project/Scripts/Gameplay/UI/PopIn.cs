using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Scales a panel in with a small overshoot and fades its <see cref="CanvasGroup"/> in each time it
    /// is enabled. Runs on unscaled time so UI motion never depends on the game's time scale.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PopIn : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float duration = 0.32f;
        [SerializeField, Range(0f, 1f)] private float startScale = 0.82f;
        [Tooltip("Seconds to wait after enabling before the panel starts to appear.")]
        [SerializeField, Min(0f)] private float delay;

        private CanvasGroup _group;
        private float _elapsed;

        public bool IsPlaying => _elapsed < delay + duration;

        private void Awake() => _group = GetComponent<CanvasGroup>();

        private void OnEnable()
        {
            _elapsed = 0f;
            Apply(0f);
        }

        private void Update()
        {
            if (!IsPlaying) return;

            _elapsed += Time.unscaledDeltaTime;
            Apply(Mathf.Clamp01((_elapsed - delay) / duration));
        }

        private void Apply(float t)
        {
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(startScale, 1f, Easing.OutBack(t));
            if (_group != null) _group.alpha = Easing.OutCubic(t);
        }
    }
}
