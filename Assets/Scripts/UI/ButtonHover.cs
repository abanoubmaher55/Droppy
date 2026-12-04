using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Pops the button out while the pointer is over it and settles back on exit.
    // Also deepens the soft shadow that sits under the button.
    public class ButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
                               IPointerDownHandler, IPointerUpHandler
    {
        public float hoverScale = 1.10f;
        public float pressScale = 0.94f;   // relative to the hover scale while the finger is down
        public float speed = 12f;
        public Graphic shadow;          // optional shadow image behind the button
        public float shadowHoverAlpha = 0.5f;

        Vector3 _base = Vector3.one;
        float _cur = 1f;
        float _target = 1f;
        float _shadowBase = -1f;

        void Awake()
        {
            _base = transform.localScale;
            if (shadow != null) _shadowBase = shadow.color.a;
        }

        bool _down;

        public void OnPointerEnter(PointerEventData eventData) { _down = false; _target = hoverScale; }
        public void OnPointerExit(PointerEventData eventData) { _down = false; _target = 1f; }
        public void OnPointerDown(PointerEventData eventData) { _down = true; _target = hoverScale * pressScale; }
        public void OnPointerUp(PointerEventData eventData) { _down = false; _target = hoverScale; }

        void OnDisable()
        {
            _cur = 1f; _target = 1f; _down = false;
            transform.localScale = _base;
            if (shadow != null && _shadowBase >= 0f) SetShadow(_shadowBase);
        }

        void Update()
        {
            // safety net: if the pointer left without an exit event (touch release, canvas rebuild)
            // settle back to normal size so a button never stays grown.
            if (_target > 1.001f && EventSystem.current != null && !EventSystem.current.IsPointerOverGameObject())
            {
                _down = false;
                _target = 1f;
            }
            if (Mathf.Abs(_cur - _target) < 0.001f) return;
            _cur = Mathf.Lerp(_cur, _target, Time.unscaledDeltaTime * speed);
            transform.localScale = _base * _cur;
            if (shadow != null && _shadowBase >= 0f)
            {
                float k = Mathf.Clamp01((_cur - 1f) / Mathf.Max(0.01f, hoverScale - 1f));
                SetShadow(Mathf.Lerp(_shadowBase, shadowHoverAlpha, k));
            }
        }

        void SetShadow(float a)
        {
            var c = shadow.color; c.a = a; shadow.color = c;
        }
    }
}
