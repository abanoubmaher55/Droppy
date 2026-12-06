using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Levels tab (full screen). 5 level cards (lock / play / completed), a progress bar
    // that follows how many levels are done, top tabs and a back arrow.
    // Art goes flat in Assets/Resources/Art/levels_tab/ (same file names as your Levels_tab folder):
    //   levelN_completed, levelN_current_play, levelN_current_opened, levelN_play, levelN_lock  (N = 1..5; level 1 has no lock)
    //   Progress_0%, Progress_20%, ... Progress_100%
    //   btn_info, btn_chat, btn_levels, btn_chars, btn_back  (also found in Art/characters_tab)
    // Background: levels_bg (else characters_tab_bg is used, else plain sky).
    public class LevelsTabController : MonoBehaviour
    {
        const string Folder = "Art/levels_tab/";
        const string AltFolder = "Art/characters_tab/";
        public const int LevelCount = 5;

        // set by MainMenuController (same as the Characters tab)
        public System.Action<int> onTab;   // 0 info, 1 chat, 2 chars, 3 levels
        public System.Action onHome;
        public System.Action onBack;   // back arrow: goes to the Characters tab

        RectTransform _stage;
        RawImage[] _cards;
        LevelCardFX[] _fx = new LevelCardFX[LevelCount];
        RawImage _bar;
        float[] _scale = { 1, 1, 1, 1, 1 };
        float[] _target = { 1, 1, 1, 1, 1 };
        Text[] _starTxt;
        RawImage _droppy;         // optional: shown only if droppy exists
        // Index of every texture under Resources/Art/levels_tab (any subfolder), plus a few fallback folders.
        // Names are matched case-insensitively and without extension, so level1_play works whether it sits in
        // levels_tab/, levels_tab/levels/, "Progress bar/" etc.
        static System.Collections.Generic.Dictionary<string, Texture2D> _index;
        static void BuildIndex()
        {
            if (_index != null) return;
            _index = new System.Collections.Generic.Dictionary<string, Texture2D>(System.StringComparer.OrdinalIgnoreCase);
            string[] roots = { "Art/levels_tab", "Levels_tab", "levels_tab", "Art/Levels_tab", "Art/levels", "Art/characters_tab", "Art/main_menu", "Art" };
            foreach (var r in roots)
                foreach (var t in Resources.LoadAll<Texture2D>(r))
                    if (t != null && !_index.ContainsKey(t.name)) _index[t.name] = t; // first (most specific) root wins
            Debug.Log("[SaveWaterEG] Levels tab art indexed: " + _index.Count + " textures");
        }
        static Texture2D LoadOpt(string name)
        {
            BuildIndex();
            Texture2D t;
            return _index.TryGetValue(name, out t) ? t : null;
        }
        // ---- progress comes from GameManager's per-character database ----
        public static int StarsOf(int level)
        {
            var gm = GameManager.I;
            if (gm == null || gm.selectedCharacter < 0) return 0;
            return gm.GetStars(gm.selectedCharacter, level);
        }
        // levels finished in a row from level 1 (a level counts as finished when it has >= 1 star)
        public static int Done
        {
            get { int d = 0; while (d < LevelCount && StarsOf(d + 1) > 0) d++; return d; }
        }

        static Texture2D Load(string name)
        {
            var t = LoadOpt(name);
            if (t == null) Debug.LogWarning("[SaveWaterEG] Levels tab: texture '" + name + "' not found under Assets/Resources/Art (any subfolder).");
            return t;
        }

        RawImage Pic(Transform parent, string name, Texture2D tex, float xMin, float yMin, float xMax, float yMax, bool raycast)
        {
            var rt = UIFactory.Place(parent, name, xMin, yMin, xMax, yMax);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.color = tex != null ? Color.white : new Color(1, 1, 1, 0.25f);
            raw.raycastTarget = raycast;
            return raw;
        }

        void Start()
        {
            var root = (RectTransform)transform;
            UIFactory.Panel(root, "Sky", new Color(0.35f, 0.72f, 0.95f)).GetComponent<Image>().raycastTarget = false;

            _stage = UIFactory.Root(root, "Stage");
            var fitter = _stage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;

            var bgTex = LoadOpt("levels_bg");
            if (bgTex == null) bgTex = LoadOpt("characters_tab_bg");
            // background: ONE image stretched over the whole screen (no blur, no border, no crop):
            // title and banner always visible. Slight stretch if the window is not 16:9.
            var bgRt = UIFactory.Root(root, "BGFill");
            bgRt.SetSiblingIndex(1); // above the Sky, below the stage
            var bgRaw = bgRt.gameObject.AddComponent<RawImage>();
            bgRaw.raycastTarget = false;
            bgRaw.texture = bgTex;
            if (bgTex == null) bgRaw.color = new Color(0.42f, 0.76f, 0.96f);

            // top row, like the mock-up: back arrow (left), tabs, star counter (right)
            // no tab buttons here: only the back arrow (Levels -> Characters)

            // back arrow sits on the screen itself (not in the 16:9 stage) so it is flush with the far left edge
            var backRt = UIFactory.Sub(root, "Back", new Vector2(0f, 0.855f), new Vector2(0f, 0.985f), Vector2.zero, Vector2.zero);
            backRt.pivot = new Vector2(0f, 0.5f);
            backRt.anchoredPosition = new Vector2(8f, 0f);
            var backFit = backRt.gameObject.AddComponent<AspectRatioFitter>();
            backFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            backFit.aspectRatio = 1f;
            var back = backRt.gameObject.AddComponent<RawImage>();
            back.texture = Load("btn_back");
            back.color = back.texture != null ? Color.white : new Color(1, 1, 1, 0);
            back.raycastTarget = true;
            back.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (onBack != null) onBack(); else if (onHome != null) onHome(); });
            back.gameObject.AddComponent<MenuButtonFX>().phase = 0.5f;

            // star counter (drawn in code until you have art): "done/5"
            var wood = new Color(0.80f, 0.45f, 0.14f);
            var scRt = UIFactory.Place(_stage, "StarCounter", 0.825f, 0.875f, 0.975f, 0.965f);
            UIFactory.Panel(scRt, "bg", wood);
            _drawnCounter = scRt;
            var scTitle = UIFactory.Place(scRt, "txtHolder", 0.30f, 0, 1f, 1f);
            _counter = UIFactory.Label(scTitle, "t", "0/5", 44, Color.white);
            _counter.fontStyle = FontStyle.Bold;
            // his counter art (star_0..star_5, 400x171 ratio) covers the drawn one when present
            _counterImg = Pic(_stage, "StarCounterImg", LoadOpt("star_0"), 0.815f, 0.86f, 0.975f, 0.974f, false);
            _counterImg.gameObject.SetActive(_counterImg.texture != null);

            // progress bar (image is 2986x1280, content is centred)
            _bar = Pic(_stage, "Progress", null, 0.245f, 0.51f, 0.755f, 0.90f, false);

            // cards: level 1 on the LEFT (like the mock-up), a bit smaller going right
            _cards = new RawImage[LevelCount];
            for (int i = 0; i < LevelCount; i++)
            {
                float hf = CardH(i), wf = hf * 0.7675f * 9f / 16f;
                var card = Pic(_stage, "Level" + (i + 1), null, CardX(i) - wf / 2f, 0.29f, CardX(i) + wf / 2f, 0.29f + hf, true);
                int lv = i + 1;
                var b = card.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => Press(lv));
                int ci = i;
                var et = card.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                AddEv(et, UnityEngine.EventSystems.EventTriggerType.PointerEnter, () => Hover(ci));  // PC hover
                AddEv(et, UnityEngine.EventSystems.EventTriggerType.PointerDown, () => Hover(ci));   // mobile touch
                AddEv(et, UnityEngine.EventSystems.EventTriggerType.PointerExit, () => { if (_hover == ci) _hover = -1; });
                AddEv(et, UnityEngine.EventSystems.EventTriggerType.PointerUp, () => { if (_hover == ci) _hover = -1; });
                _fx[i] = card.gameObject.AddComponent<LevelCardFX>();
                _cards[i] = card;
            }

            // stars earned under each finished level (1..3, from GameManager.stars)
            _starTxt = new Text[LevelCount];
            for (int i = 0; i < LevelCount; i++)
            {
                var sr = UIFactory.Place(_stage, "StarsTxt" + i, CardX(i) - 0.07f, 0.2f, CardX(i) + 0.07f, 0.285f);
                _starTxt[i] = UIFactory.Label(sr, "t", "", 34, new Color(1f, 0.8f, 0.1f));
                _starTxt[i].raycastTarget = false;
            }

            // Droppy on the left (Art/levels_tab/droppy or Art/main_menu/droppy), skipped if missing
            var dt = LoadOpt("droppy");
            if (dt != null) { _droppy = Pic(_stage, "Droppy", dt, 0.013f, 0.15f, 0.207f, 0.61f, false); _droppy.rectTransform.pivot = new Vector2(0.5f, 0f); var hop = _droppy.gameObject.AddComponent<DroppyHopFX>(); hop.stage = _stage; }

            // The banner "دروبي مستنيك في المرحلة الجاية" is already part of levels_bg, so nothing is drawn here.

            Refresh();
        }

        static float CardX(int i) { return 0.28f + i * 0.154f; }
        static float CardH(int i) { return 0.36f * (1f - 0.04f * i); }
        Text _counter;
        RawImage _counterImg;
        RectTransform _drawnCounter;
        RawImage[] _glow;
        RawImage[][] _spark;
        float[] _glowAmt = new float[LevelCount];
        int _hover = -1;
        Vector2 _droppyBase;
        static Texture2D _glowTex, _sparkTex;

        // soft round glow, drawn in code
        static Texture2D MakeGlow()
        {
            if (_glowTex != null) return _glowTex;
            int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d); a = a * a;
                t.SetPixel(x, y, new Color(1f, 0.93f, 0.45f, a));
            }
            t.Apply(); t.wrapMode = TextureWrapMode.Clamp; return _glowTex = t;
        }
        // 4-point sparkle, drawn in code (used when star_full art is missing)
        static Texture2D MakeSpark()
        {
            if (_sparkTex != null) return _sparkTex;
            int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs(x - n / 2f) / (n / 2f), dy = Mathf.Abs(y - n / 2f) / (n / 2f);
                float a = Mathf.Clamp01(1f - (Mathf.Sqrt(dx) + Mathf.Sqrt(dy)));
                t.SetPixel(x, y, new Color(1f, 0.95f, 0.55f, Mathf.Clamp01(a * 2f)));
            }
            t.Apply(); t.wrapMode = TextureWrapMode.Clamp; return _sparkTex = t;
        }
        static bool Unlocked(int n) { return n <= Done + 1; }

        void Hover(int i)
        {
            if (i >= 0 && !Unlocked(i + 1)) i = -1; // locked islands never light up
            _hover = i;
        }

        void OnEnable()
        {
            _hover = -1;
            if (_cards != null) Refresh();
        }

        void TopTab(string file, string name, float xMin, UnityEngine.Events.UnityAction act, bool active)
        {
            var raw = Pic(_stage, name, Load(file), xMin, 0.878f, xMin + 0.14f, 0.968f, act != null);
            if (act != null)
            {
                raw.gameObject.AddComponent<Button>().onClick.AddListener(act);
                raw.gameObject.AddComponent<MenuButtonFX>().phase = xMin * 5f;
            }
            else raw.rectTransform.localScale = Vector3.one * 1.08f; // current tab
        }

        static void AddEv(UnityEngine.EventSystems.EventTrigger et, UnityEngine.EventSystems.EventTriggerType type, UnityEngine.Events.UnityAction act)
        {
            var e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => act());
            et.triggers.Add(e);
        }

        void Go(int tab) { if (onTab != null) onTab(tab); }

        // state of level n (1..5): completed / play (the current one) / lock
        static string StateOf(int n)
        {
            int done = Done;
            if (n <= done) return "completed";
            if (n == done + 1) return "play";
            return "lock";
        }

        public void Refresh()
        {
            if (_cards == null || _bar == null) return;
            for (int q = 0; q < LevelCount; q++) _artName[q] = null;
            int done = Done;
            if (_counter != null) _counter.text = done + "/" + LevelCount;
            if (_counterImg != null)
            {
                var ct = LoadOpt("star_" + done);
                if (ct != null && _drawnCounter != null)
                {
                    _counterImg.texture = ct;
                    _counterImg.gameObject.SetActive(true);
                    _drawnCounter.gameObject.SetActive(false);
                }
                else if (_drawnCounter != null)
                {
                    _counterImg.gameObject.SetActive(false);
                    _drawnCounter.gameObject.SetActive(true);
                }
            }
            for (int i = 0; i < LevelCount; i++)
            {
                if (_cards[i] != null) ApplyArt(i, Done < LevelCount ? Done : -1);
                
            }
            if (_starTxt != null)
                for (int i = 0; i < LevelCount; i++)
                {
                    int got = Mathf.Clamp(StarsOf(i + 1), 0, 3);
                    if (_starTxt[i] != null) _starTxt[i].text = got > 0 ? new string('\u2B50', got) : "";
                }
            _bar.texture = Load("Progress_" + (done * 20) + "%");
            _bar.color = _bar.texture != null ? Color.white : new Color(1, 1, 1, 0);
        }

        string[] _artName = new string[LevelCount];
        // art per card: lock / completed / current_play / current_opened / play (hovered)
        void ApplyArt(int k, int cur)
        {
            bool otherHover = _hover >= 0 && _hover != cur && Unlocked(_hover + 1);
            string st;
            if (!Unlocked(k + 1)) st = "lock";
            else if (k == cur) st = otherHover ? "current_opened" : "current_play"; // current: dims (label stays) while another card is hovered
            else if (k == _hover) st = "play";                                      // hovered unlocked level (finished or not)
            else st = "completed";
            string nm = "level" + (k + 1) + "_" + st;
            if (_artName[k] == nm) return;
            _artName[k] = nm;
            var tex = Load(nm);
            _cards[k].texture = tex;
            _cards[k].color = tex != null ? Color.white : new Color(1, 1, 1, 0);
        }

        void Press(int n)
        {
            string st = StateOf(n);
            if (st == "lock") { _scale[n - 1] = 0.9f; return; } // small shake-back, nothing else
            var gm = GameManager.I;
            if (gm == null) return;
            // no hero picked yet: send him to the Characters tab first
            if (gm.selectedCharacter < 0) { Go(2); return; }
            gm.currentLevel = n; // GameplayController reads this
            GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity");
        }

        void Update()
        {
            if (_cards == null || _glow == null || _spark == null || _stage == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Time.unscaledTime;
            int cur = Done < LevelCount ? Done : -1; // current level index (0-based), none when all done
            for (int k = 0; k < LevelCount; k++)
            {
                int active = (_hover >= 0 && Unlocked(_hover + 1)) ? _hover : cur; // glow follows the hover, else the current level
                bool lit = (k == active);
                if (_cards[k] == null || _glow[k] == null || _spark[k] == null) continue;
                ApplyArt(k, cur);
                _target[k] = lit ? 1.08f : 1f;
                if (_fx[k] != null) _fx[k].target = _target[k]; // pulse itself runs in LevelCardFX.LateUpdate

                _glowAmt[k] = Mathf.Lerp(_glowAmt[k], lit ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
                float pulse = 0.75f + 0.25f * Mathf.Sin(t * 3f + k);
                _glow[k].color = new Color(1, 1, 1, _glowAmt[k] * pulse);
                for (int j = 0; j < 7; j++)
                {
                    var sp = _spark[k][j]; if (sp == null) continue;
                    float ph = j * 0.9f + k;
                    float tw = Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(t * 3f + ph * 2f));
                    sp.color = new Color(1, 1, 1, _glowAmt[k] * tw);
                    // sparkles drift around the island in a ring
                    float ang = ph + t * 0.6f * (j % 2 == 0 ? 1 : -1);
                    float hf = CardH(k), wf = hf * 0.7675f * 9f / 16f;
                    float px = CardX(k) + Mathf.Cos(ang) * wf * 0.62f;
                    float py = 0.29f + hf * 0.55f + Mathf.Sin(ang) * hf * 0.55f;
                    float sz = (0.012f + 0.01f * tw);
                    sp.rectTransform.anchorMin = new Vector2(px - sz, py - sz * 1.78f);
                    sp.rectTransform.anchorMax = new Vector2(px + sz, py + sz * 1.78f);
                    sp.rectTransform.offsetMin = Vector2.zero; sp.rectTransform.offsetMax = Vector2.zero;
                    sp.rectTransform.localRotation = Quaternion.Euler(0, 0, t * 40f + j * 30f);
                }
            }
        }
    }

    // Grow/shrink pulse for one level card. Own LateUpdate (runs after every other script's Update, so nothing
    // can overwrite it), unscaled time (works even if Time.timeScale is 0). "target" is set by the tab (1.08 when lit).
    public class LevelCardFX : MonoBehaviour
    {
        public float target = 1f;
        public float phase = 0f;
        float _s = 1f;
        RectTransform _rt;
        void Awake() { _rt = (RectTransform)transform; }
        void OnEnable() { _s = target; }
        void LateUpdate()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _s = Mathf.Lerp(_s, target, 1f - Mathf.Exp(-14f * dt));
            float pulse = 1f + 0.015f * Mathf.Sin(Time.unscaledTime * 3.5f + phase);
            _rt.localScale = Vector3.one * (_s * pulse);
        }
    }

    // Droppy hop. Own LateUpdate + unscaled time, same reasons as above.
    public class DroppyHopFX : MonoBehaviour
    {
        public RectTransform stage;
        RectTransform _rt;
        Vector2 _base;
        bool _ready;
        void Awake() { _rt = (RectTransform)transform; }
        void LateUpdate()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            if (!_ready) { _base = _rt.anchoredPosition; _ready = true; }
            float hgt = (stage != null && stage.rect.height > 1f) ? stage.rect.height : 600f;
            float p = (Time.unscaledTime * 0.65f) % 1f;
            float h = Mathf.Abs(Mathf.Sin(p * Mathf.PI));
            float landed = 1f - h;
            _rt.anchoredPosition = _base + new Vector2(0, h * hgt * 0.05f);
            _rt.localScale = new Vector3(1f + 0.06f * landed * landed, 1f - 0.08f * landed * landed + 0.03f * h, 1f);
        }
    }
}
