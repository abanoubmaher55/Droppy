using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Visible circular floating joystick (bottom-left). Works with touch and mouse.
    // PlayerController3D reads JoystickUI.Direction (normalized 2D stick vector).
    public class JoystickUI : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public static Vector2 Direction { get; private set; }

        RectTransform _knob;
        RectTransform _rt;
        float _radius = 90f;

        static Sprite _circleFill;
        static Sprite _circleRing;

        static Sprite CircleFillSprite(int size = 128)
        {
            if (_circleFill != null) return _circleFill;
            _circleFill = BuildCircleSprite(size, 0f, "SWG_JoyFill");
            return _circleFill;
        }

        static Sprite CircleRingSprite(int size = 128)
        {
            if (_circleRing != null) return _circleRing;
            _circleRing = BuildCircleSprite(size, 4f, "SWG_JoyRing");
            return _circleRing;
        }

        static Sprite BuildCircleSprite(int size, float stroke, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float c = size * 0.5f;
            float rOuter = c - 1.5f;
            float rInner = rOuter - stroke;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - c;
                    float dy = (y + 0.5f) - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(rOuter + 0.5f - d);
                    if (stroke > 0f)
                    {
                        float inner = Mathf.Clamp01(rInner + 0.5f - d);
                        a = Mathf.Clamp01(a - inner);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            return sp;
        }

        public static JoystickUI Create(Transform canvasRoot)
        {
            var slotRt = UIFactory.Place(canvasRoot, "JoystickSlot", 0.03f, 0.04f, 0.19f, 0.30f);
            var baseRt = UIFactory.Root(slotRt, "Joystick");
            var fitter = baseRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;

            var bg = UIFactory.Img(baseRt, "bg", CircleFillSprite(),
                new Color(1f, 1f, 1f, 0.26f), true);
            bg.raycastTarget = true;

            var ring = UIFactory.Img(baseRt, "ring", CircleRingSprite(),
                new Color(1f, 1f, 1f, 0.65f), true);
            ring.raycastTarget = false;

            var knobRt = UIFactory.Place(baseRt, "Knob", 0.28f, 0.28f, 0.72f, 0.72f);
            var knob = UIFactory.Img(knobRt, "k", CircleFillSprite(),
                new Color(0.1f, 0.5f, 0.95f, 0.90f), true);
            knob.raycastTarget = false;

            var joy = baseRt.gameObject.AddComponent<JoystickUI>();
            joy._rt = baseRt;
            joy._knob = knobRt;
            Direction = Vector2.zero;
            return joy;
        }

        void OnDisable()
        {
            Direction = Vector2.zero;
        }

        public void OnPointerDown(PointerEventData e) { OnDrag(e); }

        public void OnDrag(PointerEventData e)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rt, e.position, e.pressEventCamera, out local);
            float w = _rt.rect.width;
            _radius = Mathf.Max(40f, w * 0.5f);
            Vector2 d = new Vector2(local.x / _radius, local.y / _radius);
            if (d.magnitude > 1f) d.Normalize();
            Direction = d;
            _knob.anchorMin = new Vector2(0.5f + d.x * 0.28f, 0.5f + d.y * 0.28f) - Vector2.one * 0.22f;
            _knob.anchorMax = new Vector2(0.5f + d.x * 0.28f, 0.5f + d.y * 0.28f) + Vector2.one * 0.22f;
            _knob.offsetMin = Vector2.zero; _knob.offsetMax = Vector2.zero;
        }

        public void OnPointerUp(PointerEventData e)
        {
            Direction = Vector2.zero;
            _knob.anchorMin = Vector2.one * 0.28f;
            _knob.anchorMax = Vector2.one * 0.72f;
            _knob.offsetMin = Vector2.zero; _knob.offsetMax = Vector2.zero;
        }
    }
}
