using UnityEngine;
using UnityEngine.EventSystems;

namespace JewelForge.Gameplay
{
    /// <summary>Shrinks a button slightly while it is pressed, so taps feel physical.</summary>
    public sealed class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField, Range(0.5f, 1f)] private float pressedScale = 0.93f;
        [SerializeField, Min(1f)] private float speed = 18f;

        private float _target = 1f;
        private float _current = 1f;

        public void OnPointerDown(PointerEventData eventData) => _target = pressedScale;
        public void OnPointerUp(PointerEventData eventData) => _target = 1f;
        public void OnPointerExit(PointerEventData eventData) => _target = 1f;

        private void OnDisable()
        {
            _target = 1f;
            _current = 1f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            if (Mathf.Approximately(_current, _target)) return;

            _current = Mathf.MoveTowards(_current, _target, speed * Time.unscaledDeltaTime * (1f - pressedScale) * 4f);
            transform.localScale = Vector3.one * _current;
        }
    }
}
