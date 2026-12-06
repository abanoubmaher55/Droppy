
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    public class CharactersTabController : MonoBehaviour
    {
        const string Folder = "Art/characters_tab/";

        public System.Action<int> onTab;
        public System.Action onHome;

        static readonly string[] CardFiles =
        {
            "char_technical",
            "char_chemical",
            "char_collector",
            "char_engineer"
        };

        static readonly string[] PlayFiles =
        {
            "play_technical",
            "play-chemical",
            "play_collecter",
            "play_engineer"
        };

        int _selected = -1;

        RawImage[] _cards;
        Text[] _progressLabels;
        static Sprite _cloudSprite;

        float[] _cardScale = { 1, 1, 1, 1 };
        float[] _cardTarget = { 1, 1, 1, 1 };

        RawImage _playImg;
        Texture2D _chooseTex;
        Texture2D[] _playTex;

        RectTransform _stage;

        // Load textures
        static Texture2D Load(string name)
        {
            Texture2D best = null;

            foreach (var t in Resources.LoadAll<Texture2D>(Folder.TrimEnd('/')))
            {
                if (t == null || t.name != name)
                    continue;

                if (best == null ||
                    UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(t.graphicsFormat))
                {
                    best = t;
                }
            }

            if (best == null)
            {
                Debug.LogWarning("[SaveWaterEG] Missing " + Folder + name);
            }

            return best;
        }

        // Create image
        RawImage Pic(
            Transform parent,
            string name,
            Texture2D tex,
            float xMin,
            float yMin,
            float xMax,
            float yMax,
            bool raycast)
        {
            var rt = UIFactory.Place(
                parent, name,
                xMin, yMin,
                xMax, yMax
            );

            var raw = rt.gameObject.AddComponent<RawImage>();

            raw.texture = tex;
            raw.color = tex != null
                ? Color.white
                : new Color(1, 1, 1, 0.25f);

            raw.raycastTarget = raycast;

            return raw;
        }

        void Start()
        {
            var root = (RectTransform)transform;

            // =====================================
            // FULL SCREEN BACKGROUND
            // =====================================

            _stage = root;

            var bgTex = Load("characters_tab_bg");

            // One background covering the entire screen
            var bg = Pic(
                _stage,
                "BG",
                bgTex,
                0f, 0f,
                1f, 1f,
                false
            );

            if (bgTex == null)
            {
                bg.color = new Color(0.42f, 0.76f, 0.96f);
            }

            // =====================================
            // TOP TABS - CENTERED
            // =====================================

            // No Info / Chat tab buttons on this page: only a back arrow on the top left.
            var backRaw = Pic(
                _stage,
                "Back",
                Load("btn_back"),
                0.012f, 0.8793f,
                0.075f, 0.9913f,
                true
            );

            var backBtn = backRaw.gameObject.AddComponent<Button>();
            backBtn.targetGraphic = backRaw;
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(() =>
            {
                if (onHome != null)
                    onHome();
            });
            backRaw.gameObject.AddComponent<MenuButtonFX>().phase = 0f;

            // =====================================
            // TITLE
            // =====================================

            var titleRt = UIFactory.Place(
                _stage,
                "Title",
                0.25f, 0.73f,
                0.75f, 0.84f
            );

            var title = UIFactory.Label(
                titleRt,
                "t",
                "اختار بطلك!",
                56,
                new Color(1f, 0.78f, 0.12f)
            );

            title.fontStyle = FontStyle.Bold;

            var tol = title.gameObject.AddComponent<Outline>();

            tol.effectColor = new Color(0.55f, 0.28f, 0.02f, 0.9f);
            tol.effectDistance = new Vector2(2, -2);

            // =====================================
            // CHARACTER CARDS
            // =====================================

            _cards = new RawImage[4];

            float[] cx =
            {
                0.185f,
                0.395f,
                0.605f,
                0.815f
            };

            for (int i = 0; i < 4; i++)
            {
                var tex = Load(CardFiles[i]);

                float w = 0.19f;

                var card = Pic(
                    _stage,
                    "Card" + i,
                    tex,
                    cx[i] - w / 2f,
                    0.17f,
                    cx[i] + w / 2f,
                    0.69f,
                    true
                );

                int idx = i;

                var b = card.gameObject.AddComponent<Button>();

                b.transition = Selectable.Transition.None;

                b.onClick.AddListener(() => Select(idx));

                var progRt = UIFactory.Place(card.transform, "Prog", 0.50f, 0.86f, 0.98f, 1.03f);
                var progImg = progRt.gameObject.AddComponent<Image>();
                progImg.sprite = CloudBadgeSprite();
                progImg.type = Image.Type.Simple;
                progImg.preserveAspect = true;
                progImg.color = Color.white;
                progImg.raycastTarget = false;
                var txtRt = UIFactory.Place(progRt, "txt", 0.16f, 0.18f, 0.84f, 0.70f);
                var progTxt = UIFactory.Label(txtRt, "t", "0/" + GameData.MaxLevels, 22, new Color(0.06f, 0.34f, 0.68f));
                progTxt.fontStyle = FontStyle.Bold;
                progTxt.resizeTextForBestFit = true;
                progTxt.resizeTextMinSize = 14;
                progTxt.resizeTextMaxSize = 24;
                progTxt.raycastTarget = false;
                if (_progressLabels == null) _progressLabels = new Text[4];
                _progressLabels[i] = progTxt;

                _cards[i] = card;
            }
            RefreshBadges();

            // =====================================
            // PLAY BUTTON
            // =====================================

            _chooseTex = Load("choose_play");

            _playTex = new Texture2D[4];

            for (int i = 0; i < 4; i++)
            {
                _playTex[i] = Load(PlayFiles[i]);
            }

            _playImg = Pic(
                _stage,
                "Play",
                _chooseTex,
                0.345f, 0.020f,
                0.655f, 0.170f,
                true
            );

            var pb = _playImg.gameObject.AddComponent<Button>();

            pb.transition = Selectable.Transition.None;

            pb.onClick.AddListener(Play);

            _playImg.gameObject.AddComponent<MenuButtonFX>().phase = 1f;
        }

        // =====================================
        // TOP TAB BUTTONS
        // =====================================

        void TopTab(
            string file,
            string name,
            float xMin,
            UnityEngine.Events.UnityAction act,
            bool active)
        {
            var tex = Load(file);

          var raw = Pic(
            _stage,
            name,
            tex,
            xMin,
            0.8695f,
            xMin + 0.15f,
            0.9855f,
            act != null
        );

            if (act != null)
            {
                raw.gameObject.AddComponent<Button>()
                    .onClick.AddListener(act);

                raw.gameObject.AddComponent<MenuButtonFX>().phase = xMin * 5f;
            }
            else
            {
            }
        }

        void Go(int tab)
        {
            if (onTab != null)
                onTab(tab);
        }

        static float CloudSignedDist(float x, float y)
        {
            const float ax = 1.45f;
            float d = Mathf.Sqrt((x - 0.25f) * (x - 0.25f) * ax * ax + (y - 0.44f) * (y - 0.44f)) - 0.20f;
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.46f) * (x - 0.46f) * ax * ax + (y - 0.60f) * (y - 0.60f)) - 0.25f);
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.66f) * (x - 0.66f) * ax * ax + (y - 0.52f) * (y - 0.52f)) - 0.21f);
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.78f) * (x - 0.78f) * ax * ax + (y - 0.39f) * (y - 0.39f)) - 0.16f);
            // Smooth base capsule connecting left & right puffs
            float bx = Mathf.Clamp(x, 0.25f, 0.78f);
            d = Mathf.Min(d, Mathf.Sqrt((x - bx) * (x - bx) * ax * ax + (y - 0.34f) * (y - 0.34f)) - 0.14f);
            return d;
        }

        static Sprite CloudBadgeSprite(int w = 220, int h = 132)
        {
            if (_cloudSprite != null) return _cloudSprite;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];

            Color fillTop = Color.white;
            Color fillBot = new Color(0.88f, 0.95f, 1f, 1f);
            Color rimCol = new Color(0.16f, 0.52f, 0.86f, 1f);
            Color shadowCol = new Color(0.05f, 0.20f, 0.42f, 0.22f);
            float border = 0.022f;
            float aa = 0.008f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float rSum = 0f, gSum = 0f, bSum = 0f, aSum = 0f;
                    for (int sy = 0; sy < 3; sy++)
                    {
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float fx = (x + (sx + 0.5f) / 3f) / w;
                            float fy = (y + (sy + 0.5f) / 3f) / h;
                            float d = CloudSignedDist(fx, fy);
                            float dSh = CloudSignedDist(fx, fy + 0.032f);

                            Color sample = new Color(0, 0, 0, 0);
                            if (d <= 0f)
                            {
                                float t = Mathf.Clamp01((fy - 0.20f) / 0.65f);
                                sample = Color.Lerp(fillBot, fillTop, t);
                            }
                            else if (d <= border)
                            {
                                float t = Mathf.Clamp01((d - (border - aa)) / aa);
                                sample = rimCol;
                                sample.a = 1f - t;
                            }
                            else if (dSh <= border)
                            {
                                float t = Mathf.Clamp01((dSh - (border - aa)) / aa);
                                sample = shadowCol;
                                sample.a *= (1f - t);
                            }

                            rSum += sample.r * sample.a;
                            gSum += sample.g * sample.a;
                            bSum += sample.b * sample.a;
                            aSum += sample.a;
                        }
                    }

                    float a = Mathf.Clamp01(aSum / 9f);
                    if (a > 0.001f)
                    {
                        float inv = 1f / aSum;
                        px[y * w + x] = new Color32(
                            (byte)(Mathf.Clamp01(rSum * inv) * 255f),
                            (byte)(Mathf.Clamp01(gSum * inv) * 255f),
                            (byte)(Mathf.Clamp01(bSum * inv) * 255f),
                            (byte)(a * 255f));
                    }
                    else
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            _cloudSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _cloudSprite.name = "SWG_CloudBadge";
            return _cloudSprite;
        }

        void OnEnable()
        {
            RefreshBadges();
        }

        void RefreshBadges()
        {
            if (_progressLabels == null || GameManager.I == null) return;
            for (int i = 0; i < 4; i++)
            {
                if (_progressLabels[i] == null) continue;
                int done = GameManager.I.GetCompletedLevels(i);
                _progressLabels[i].text = done + "/" + GameData.MaxLevels;
            }
        }

        // =====================================
        // SELECT CHARACTER
        // =====================================

        void Select(int i)
        {
            _selected = i;

            if (GameManager.I != null)
                GameManager.I.SelectCharacter(i);

            for (int k = 0; k < 4; k++)
            {
                bool on = k == i;

                _cardTarget[k] = on ? 1.08f : 0.94f;

                _cards[k].color = on
                    ? Color.white
                    : new Color(0.8f, 0.8f, 0.8f, 1f);

                if (on)
                    _cards[k].transform.SetAsLastSibling();
            }

            _playImg.texture =
                _playTex[i] != null
                ? _playTex[i]
                : _chooseTex;

            _playImg.color = Color.white;

            _playImg.transform.SetAsLastSibling();
        }

        // =====================================
        // ANIMATION
        // =====================================

        void Update()
        {
            if (_cards == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            for (int k = 0; k < 4; k++)
            {
                _cardScale[k] = Mathf.Lerp(
                    _cardScale[k],
                    _cardTarget[k],
                    1f - Mathf.Exp(-14f * dt)
                );

                float bob = (k == _selected)
                    ? 1f + 0.012f * Mathf.Sin(Time.unscaledTime * 4f)
                    : 1f;

                _cards[k].rectTransform.localScale =
                    Vector3.one * (_cardScale[k] * bob);
            }
        }

        // =====================================
        // PLAY GAME
        // =====================================

        void Play()
        {
            if (_selected < 0)
                return;

            // Characters -> Levels (the game starts from a level card)
            Go(3);
        }
    }
}