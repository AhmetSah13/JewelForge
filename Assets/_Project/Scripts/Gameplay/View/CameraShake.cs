using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Shakes its own transform (the camera rig) with smooth noise. Strength adds up as "trauma"
    /// that decays over time; the offset grows with trauma squared, so small hits stay subtle.
    /// </summary>
    public sealed class CameraShake : MonoBehaviour
    {
        [Tooltip("Largest offset, in world units, at full trauma.")]
        [SerializeField, Min(0f)] private float maxOffset = 0.22f;
        [Tooltip("Trauma lost per second.")]
        [SerializeField, Min(0.01f)] private float decay = 2.2f;
        [SerializeField, Min(0.1f)] private float frequency = 22f;

        private float _trauma;
        private float _seed;

        public float Trauma => _trauma;

        private void Awake() => _seed = Random.value * 100f;

        /// <summary>Adds trauma in [0, 1]; values add up and are capped at 1.</summary>
        public void Shake(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));
        }

        private void OnDisable()
        {
            _trauma = 0f;
            transform.localPosition = Vector3.zero;
        }

        private void LateUpdate()
        {
            if (_trauma <= 0f) return;

            _trauma = Mathf.Max(0f, _trauma - decay * Time.deltaTime);
            float magnitude = _trauma * _trauma * maxOffset;
            float t = Time.time * frequency;
            transform.localPosition = new Vector3((Mathf.PerlinNoise(_seed, t) * 2f - 1f) * magnitude,
                (Mathf.PerlinNoise(_seed + 31f, t) * 2f - 1f) * magnitude, 0f);
        }
    }
}
