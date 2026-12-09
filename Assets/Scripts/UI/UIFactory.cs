using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace SaveWaterEG
{
    // Quick pop-in animation (scale 0.9 -> 1 + fade) each time the object is enabled.
    public class PopIn : MonoBehaviour
    {
        float _t;
        void OnEnable() { _t = 0f; }
        void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / 0.28f);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            transform.localScale = Vector3.one * (0.9f + 0.1f * e);
            var cg = GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = e;
            if (k >= 1f) { transform.localScale = Vector3.one; if (cg != null) cg.alpha = 1f; enabled = false; }
        }
    }

    // Gentle continuous scale pulse (for map markers and highlights).
    public class UIPulse : MonoBehaviour
    {
        public float amp = 0.08f;
        public float speed = 3f;
        Vector3 _base;
        void Start() { _base = transform.localScale; }
        void Update() { transform.localScale = _base * (1f + Mathf.Sin(Time.time * speed) * amp); }
    }

    // Small helpers to build uGUI screens from code (no prefabs needed).
    public static class UIFactory
    {
        static Font _font;
        public static Font GetFont()
        {
            if (_font == null)
            {
                // 1) Arabic font bundled by the setup script (Assets/Resources/Fonts/arabic)
                _font = Resources.Load<Font>("Fonts/chat_arabic");
                if (_font == null) _font = Resources.Load<Font>("Fonts/arabic");
                if (_font == null)
                {
                    // 2) OS Arabic-capable font
                    try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Noto Naskh Arabic", "Tahoma" }, 16); } catch { }
                }
                if (_font == null)
                {
                    try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                }
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return _font;
        }

        public static Sprite _white;
        public static Sprite WhiteSprite()
        {
            if (_white == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16];
                for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px); tex.Apply();
                _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
                _white.name = "SWG_White";
            }
            return _white;
        }

        public static RectTransform Root(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        // ---- rounded rectangle sprites (9-sliced, so the corner radius survives any size) ----

        static readonly System.Collections.Generic.Dictionary<int, Sprite> _roundCache = new System.Collections.Generic.Dictionary<int, Sprite>();
        static readonly System.Collections.Generic.Dictionary<int, Sprite> _roundBorderCache = new System.Collections.Generic.Dictionary<int, Sprite>();

        public static Sprite RoundedSprite(int radius = 24, int size = 96)
        {
            Sprite cached;
            if (_roundCache.TryGetValue(radius, out cached) && cached != null) return cached;
            var tex = BuildRoundTex(radius, size, 0);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            sp.name = "SWG_Round" + radius;
            _roundCache[radius] = sp;
            return sp;
        }

        public static Sprite RoundedBorderSprite(int radius = 24, int stroke = 3, int size = 96)
        {
            int key = radius * 100 + stroke;
            Sprite cached;
            if (_roundBorderCache.TryGetValue(key, out cached) && cached != null) return cached;
            var tex = BuildRoundTex(radius, size, stroke);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            sp.name = "SWG_RoundBorder" + radius + "_" + stroke;
            _roundBorderCache[key] = sp;
            return sp;
        }

        static float RoundCoverage(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float cx = Mathf.Clamp(x, x0 + r, x1 - r);
            float cy = Mathf.Clamp(y, y0 + r, y1 - r);
            float dx = x - cx, dy = y - cy;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01(r + 0.5f - d);
        }

        static Texture2D BuildRoundTex(int radius, int size, int stroke)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float outer = RoundCoverage(fx, fy, 0.5f, 0.5f, size - 0.5f, size - 0.5f, radius);
                    float a = outer;
                    if (stroke > 0)
                    {
                        float inner = RoundCoverage(fx, fy, 0.5f + stroke, 0.5f + stroke,
                            size - 0.5f - stroke, size - 0.5f - stroke, Mathf.Max(1f, radius - stroke));
                        a = Mathf.Clamp01(outer - inner);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        // ---- glossy game buttons, stars and simple icons (all drawn in code) ----

        static readonly System.Collections.Generic.Dictionary<int, Sprite> _glossCache = new System.Collections.Generic.Dictionary<int, Sprite>();
        static Sprite _starSprite;
        static Sprite _glossyStarSprite;
        static Sprite _puffyStarMaskSprite;
        static Sprite _dropSprite;
        static readonly System.Collections.Generic.Dictionary<int, Sprite> _iconCache = new System.Collections.Generic.Dictionary<int, Sprite>();

        static Color Lighten(Color c, float k) { return new Color(Mathf.Lerp(c.r, 1f, k), Mathf.Lerp(c.g, 1f, k), Mathf.Lerp(c.b, 1f, k), c.a); }
        static Color Darken(Color c, float k) { return new Color(c.r * (1f - k), c.g * (1f - k), c.b * (1f - k), c.a); }

        // Rounded button face: thick darker rim, smooth vertical gradient and one thin highlight band
        // that follows the rounded top edge. No ellipse blob, no radial glow, no circles inside.
        public static Sprite GlossyButtonSprite(Color baseColor, int w = 256, int h = 160)
        {
            int key = (Mathf.RoundToInt(baseColor.r * 255) << 16) | (Mathf.RoundToInt(baseColor.g * 255) << 8) | Mathf.RoundToInt(baseColor.b * 255);
            Sprite cached;
            if (_glossCache.TryGetValue(key, out cached) && cached != null) return cached;

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            float r = h * 0.30f;
            float e1 = Mathf.Max(2f, h * 0.045f);   // dark outer edge
            float e2 = Mathf.Max(2f, h * 0.058f);   // light inner bevel
            Color edge = Darken(baseColor, 0.34f);
            Color bevel = Lighten(baseColor, 0.66f);
            Color top = Lighten(baseColor, 0.30f);
            Color bot = Darken(baseColor, 0.03f);
            Color hi = Lighten(baseColor, 0.92f);

            for (int y = 0; y < h; y++)
            {
                float fy = y + 0.5f;
                float ty = 1f - fy / h;                       // 1 at the top
                Color face = Color.Lerp(bot, top, Mathf.Pow(ty, 0.80f));
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f;
                    float outer = RoundCoverage(fx, fy, 0.5f, 0.5f, w - 0.5f, h - 0.5f, r);
                    float c1 = RoundCoverage(fx, fy, 0.5f + e1, 0.5f + e1, w - 0.5f - e1, h - 0.5f - e1, Mathf.Max(1f, r - e1));
                    float c2 = RoundCoverage(fx, fy, 0.5f + e1 + e2, 0.5f + e1 + e2, w - 0.5f - e1 - e2, h - 0.5f - e1 - e2, Mathf.Max(1f, r - e1 - e2));
                    Color c;
                    if (outer - c1 > 0.02f)
                    {
                        c = Color.Lerp(edge, Darken(edge, 0.22f), Mathf.Clamp01(1f - ty));
                    }
                    else if (c1 - c2 > 0.02f)
                    {
                        c = Color.Lerp(bevel, Lighten(bevel, 0.40f), Mathf.Clamp01((ty - 0.35f) * 1.7f));
                    }
                    else
                    {
                        c = face;
                        float sh = Mathf.Clamp01(1f - Mathf.Abs(fy - h * 0.26f) / (h * 0.26f));
                        sh = Mathf.Pow(sh, 2.0f) * 0.45f;
                        c = Color.Lerp(c, hi, sh);
                    }
                    px[y * w + x] = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(Mathf.Clamp01(outer) * 255));
                }
            }
            tex.SetPixels32(px); tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "SWG_Gloss" + key;
            _glossCache[key] = sp;
            return sp;
        }

        // White teardrop (water drop) shape; tint it with Image.color.
        public static Sprite DropSprite(int size = 128)
        {
            if (_dropSprite != null) return _dropSprite;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float n = size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float a = 0f;
                    for (int sy = 0; sy < 3; sy++)
                    {
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float fx = (x + (sx + 0.5f) / 3f) / n;
                            float fy = (y + (sy + 0.5f) / 3f) / n;   // 0 bottom, 1 top
                            float dx = fx - 0.5f;
                            bool inside = false;
                            // round belly
                            float bx = dx, by = fy - 0.36f;
                            if (bx * bx + by * by <= 0.30f * 0.30f) inside = true;
                            // pointed top
                            if (!inside && fy > 0.36f && fy < 0.97f)
                            {
                                float hw = 0.30f * (0.97f - fy) / (0.97f - 0.36f);
                                if (Mathf.Abs(dx) <= hw) inside = true;
                            }
                            if (inside) a += 1f / 9f;
                        }
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            }
            tex.SetPixels32(px); tex.Apply();
            _dropSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _dropSprite.name = "SWG_Drop";
            return _dropSprite;
        }

        public static Sprite StarSprite(int size = 128)
        {
            if (_starSprite != null) return _starSprite;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float cx = size * 0.5f, cy = size * 0.5f;
            float R = size * 0.47f, r = R * 0.44f;
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float ang = -Mathf.PI / 2f + i * Mathf.PI / 5f;
                float rad = (i % 2 == 0) ? R : r;
                pts[i] = new Vector2(cx + Mathf.Cos(ang) * rad, cy + Mathf.Sin(ang) * rad);
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = 0f;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (InsidePolygon(new Vector2(x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f), pts)) a += 1f / 9f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            _starSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _starSprite.name = "SWG_Star";
            return _starSprite;
        }

        // Puffy rounded cartoon star matching the star_0..5 badge art (pointing UP).
        public static Sprite GlossyStarSprite(int size = 128)
        {
            if (_glossyStarSprite != null) return _glossyStarSprite;
            _glossyStarSprite = BuildPuffyStar(size, true);
            _glossyStarSprite.name = "SWG_GlossyStar";
            return _glossyStarSprite;
        }

        // Solid white mask of the exact same puffy rounded star (for carved sockets).
        public static Sprite PuffyStarMaskSprite(int size = 128)
        {
            if (_puffyStarMaskSprite != null) return _puffyStarMaskSprite;
            _puffyStarMaskSprite = BuildPuffyStar(size, false);
            _puffyStarMaskSprite.name = "SWG_PuffyStarMask";
            return _puffyStarMaskSprite;
        }

        static Sprite BuildPuffyStar(int size, bool fullColor)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];

            // Upright 5-point star in normalized 0..1 space (y=1 is top)
            var pts = new Vector2[10];
            float R = 0.35f, r = 0.21f;
            for (int i = 0; i < 10; i++)
            {
                float ang = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float rad = (i % 2 == 0) ? R : r;
                pts[i] = new Vector2(0.50f + Mathf.Cos(ang) * rad, 0.485f + Mathf.Sin(ang) * rad);
            }

            const float roundR = 0.048f;
            const float rimW = 0.048f;
            const float aa = 0.012f;
            Color outlineCol = new Color(0.34f, 0.16f, 0.04f, 1f);
            Color goldTop = new Color(1.00f, 0.94f, 0.22f, 1f);
            Color goldMid = new Color(1.00f, 0.80f, 0.08f, 1f);
            Color goldBot = new Color(0.95f, 0.58f, 0.03f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = (x + 0.5f) / size;
                    float fy = (y + 0.5f) / size;
                    float sd = PolySignedDist(new Vector2(fx, fy), pts) - roundR;

                    if (!fullColor)
                    {
                        float a = Mathf.Clamp01((-sd + rimW + aa * 0.5f) / aa);
                        px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                        continue;
                    }

                    float outerA = Mathf.Clamp01((rimW - sd + aa * 0.5f) / aa);
                    if (outerA <= 0.001f)
                    {
                        px[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Smooth inner transition between gold fill and brown outline
                    float innerK = Mathf.Clamp01((-sd + aa * 0.5f) / aa);
                    float ty = Mathf.Clamp01((fy - 0.16f) / 0.68f);
                    Color fill = ty > 0.45f
                        ? Color.Lerp(goldMid, goldTop, (ty - 0.45f) / 0.55f)
                        : Color.Lerp(goldBot, goldMid, ty / 0.45f);

                    // Subtle inner orange rim shading for 3D puffiness
                    float puff = Mathf.Clamp01(-sd / 0.06f);
                    fill = Color.Lerp(goldBot, fill, puff);

                    // Glossy white highlights on top tip and upper-left lobe
                    float h1 = GlossBlob(fx, fy, 0.48f, 0.72f, 0.032f, 0.070f, -0.35f);
                    float h2 = GlossBlob(fx, fy, 0.30f, 0.57f, 0.065f, 0.026f, -0.15f);
                    float shine = Mathf.Clamp01(Mathf.Max(h1, h2)) * 0.88f * puff;
                    fill = Color.Lerp(fill, Color.white, shine);

                    Color c = Color.Lerp(outlineCol, fill, innerK);
                    px[y * size + x] = new Color32(
                        (byte)(Mathf.Clamp01(c.r) * 255f),
                        (byte)(Mathf.Clamp01(c.g) * 255f),
                        (byte)(Mathf.Clamp01(c.b) * 255f),
                        (byte)(Mathf.Clamp01(outerA) * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static float GlossBlob(float x, float y, float cx, float cy, float rx, float ry, float ang)
        {
            float dx = x - cx, dy = y - cy;
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            float u = (dx * ca - dy * sa) / rx;
            float v = (dx * sa + dy * ca) / ry;
            float d = Mathf.Sqrt(u * u + v * v);
            return Mathf.Clamp01((1f - d) / 0.25f);
        }

        static float PolySignedDist(Vector2 p, Vector2[] poly)
        {
            float d2 = float.MaxValue;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 e = poly[j] - poly[i];
                Vector2 w = p - poly[i];
                float proj = Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-7f, Vector2.Dot(e, e)));
                Vector2 b = w - e * proj;
                d2 = Mathf.Min(d2, Vector2.Dot(b, b));
            }
            float d = Mathf.Sqrt(d2);
            return InsidePolygon(p, poly) ? -d : d;
        }

        static bool InsidePolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                    inside = !inside;
            }
            return inside;
        }

        // 0 = play triangle, 1 = menu bars, 2 = replay ring with arrow
        public static Sprite IconSprite(int kind, int size = 96)
        {
            Sprite cached;
            if (_iconCache.TryGetValue(kind, out cached) && cached != null) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float s = size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = 0f;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float fx = x + (sx + 0.5f) / 3f, fy = y + (sy + 0.5f) / 3f;
                            bool hit = false;
                            if (kind == 0)
                            {
                                var tri = new[] {
                                    new Vector2(s * 0.30f, s * 0.18f),
                                    new Vector2(s * 0.82f, s * 0.50f),
                                    new Vector2(s * 0.30f, s * 0.82f) };
                                hit = InsidePolygon(new Vector2(fx, fy), tri);
                            }
                            else if (kind == 1)
                            {
                                float barH = s * 0.10f;
                                for (int b = 0; b < 3; b++)
                                {
                                    float cy = s * (0.28f + b * 0.22f);
                                    if (fy > cy - barH / 2f && fy < cy + barH / 2f && fx > s * 0.22f && fx < s * 0.78f) hit = true;
                                }
                            }
                            else
                            {
                                float dx = fx - s * 0.5f, dy = fy - s * 0.5f;
                                float d = Mathf.Sqrt(dx * dx + dy * dy);
                                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                                bool ring = d > s * 0.26f && d < s * 0.38f;
                                bool gap = ang > -80f && ang < 10f;    // opening for the arrow head
                                if (ring && !gap) hit = true;
                                var head = new[] {
                                    new Vector2(s * 0.62f, s * 0.50f),
                                    new Vector2(s * 0.88f, s * 0.66f),
                                    new Vector2(s * 0.66f, s * 0.78f) };
                                if (InsidePolygon(new Vector2(fx, fy), head)) hit = true;
                            }
                            if (hit) a += 1f / 9f;
                        }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "SWG_Icon" + kind;
            _iconCache[kind] = sp;
            return sp;
        }

        public static RectTransform Panel(Transform parent, string name, Color color)
        {
            var rt = Root(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = WhiteSprite();
            img.color = color;
            img.type = Image.Type.Sliced;
            return rt;
        }

        public static RectTransform Sub(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        public static Text Label(Transform parent, string name, string content, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var rt = Sub(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = GetFont();
            t.text = ArabicText.Fix(content);
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            return t;
        }

        public static Button MakeButton(Transform parent, string name, string label, int fontSize, Color bg, Color fg, UnityAction onClick)
        {
            var rt = Sub(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = RoundedSprite(26); img.color = bg; img.type = Image.Type.Sliced;
            var btn = rt.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = bg * 1.1f;
            colors.pressedColor = bg * 0.85f;
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            if (!string.IsNullOrEmpty(label))
                Label(rt, "Txt", label, fontSize, fg);
            return btn;
        }

        // Positions a child with explicit normalized anchor rect inside its parent.
        public static RectTransform Place(Transform parent, string name, float xMin, float yMin, float xMax, float yMax)
        {
            return Sub(parent, name, new Vector2(xMin, yMin), new Vector2(xMax, yMax), Vector2.zero, Vector2.zero);
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool preserveAspect = true)
        {
            var rt = Sub(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color;
            img.preserveAspect = preserveAspect;
            return img;
        }

        // Adds a quick pop-in (scale + fade) that plays when the object is enabled.
        public static void AddPopIn(GameObject go)
        {
            if (go.GetComponent<CanvasGroup>() == null) go.AddComponent<CanvasGroup>();
            if (go.GetComponent<PopIn>() == null) go.AddComponent<PopIn>();
        }

        public static void AddPulse(GameObject go, float amp = 0.08f, float speed = 3f)
        {
            var p = go.AddComponent<UIPulse>();
            p.amp = amp; p.speed = speed;
        }

        // Creates a camera with an AudioListener if the scene has none.
        // (UI scenes use overlay canvases, but sounds and world rendering need this.)
        public static Camera EnsureCamera(Color? background = null)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
                cam.transform.position = new Vector3(0, 0, -10);
            }
            if (go_hasListener(cam) == false) cam.gameObject.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background ?? new Color(0.35f, 0.72f, 0.95f);
            return cam;
        }

        static bool go_hasListener(Camera cam) { return cam.GetComponent<AudioListener>() != null; }

        public static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }
        }

        public static Canvas EnsureCanvas(string name, int sortOrder = 0)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortOrder;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            return c;
        }

        // Invisible-but-clickable overlay button (for transparent buttons over artwork).
        public static Button GhostButton(Transform parent, string name, float xMin, float yMin, float xMax, float yMax, UnityAction onClick)
        {
            var rt = Place(parent, name, xMin, yMin, xMax, yMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = WhiteSprite();
            img.color = new Color(1, 1, 1, 0.001f); // ~invisible, still raycastable
            var btn = rt.gameObject.AddComponent<Button>();
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        // Wrap long Arabic-ish text roughly by characters (simple word wrap for chat bubbles).
        public static string Wrap(string s, int maxChars)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxChars) return s;
            var words = s.Split(' ');
            var sb = new System.Text.StringBuilder();
            int line = 0;
            foreach (var w in words)
            {
                if (line + w.Length > maxChars && line > 0) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line += 1; }
                sb.Append(w); line += w.Length;
            }
            return sb.ToString();
        }
    }
}
