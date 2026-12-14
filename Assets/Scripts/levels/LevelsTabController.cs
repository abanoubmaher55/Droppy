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
        StarSlotRow[] _starSlots;
        RawImage _droppy;         // optional: shown only if droppy exists

        struct StarSlotRow
        {
            public Image frame;
            public Image inner;
            public Image[] carved;
            public Image[] earned;
        }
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

            // Star counter: sits on the screen itself (not the 16:9 stage) so it stays tucked at the top-right edge.
            var starArt = LoadOpt("star_0");
            if (starArt != null)
            {
                var scImgRt = UIFactory.Sub(root, "StarCounterImg", new Vector2(1f, 0.858f), new Vector2(1f, 0.976f), Vector2.zero, Vector2.zero);
                scImgRt.pivot = new Vector2(1f, 0.5f);
                scImgRt.anchoredPosition = new Vector2(-16f, 0f);
                var scFit = scImgRt.gameObject.AddComponent<AspectRatioFitter>();
                scFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
                scFit.aspectRatio = (float)starArt.width / Mathf.Max(1, starArt.height);
                _counterImg = scImgRt.gameObject.AddComponent<RawImage>();
                _counterImg.texture = starArt;
                _counterImg.color = Color.white;
                _counterImg.raycastTarget = false;

                var coverRt = UIFactory.Place(_counterImg.transform, "WoodCover", 0.435f, 0.22f, 0.860f, 0.78f);
                var cover = coverRt.gameObject.AddComponent<RawImage>();
                cover.texture = starArt;
                cover.uvRect = new Rect(0.418f, 0.22f, 0.022f, 0.56f);
                cover.color = Color.white;
                cover.raycastTarget = false;

                var numRt = UIFactory.Place(_counterImg.transform, "Num", 0.435f, 0.21f, 0.860f, 0.79f);
                _counter = UIFactory.Label(numRt, "t", "0/15", 44, new Color(0.32f, 0.14f, 0.03f, 1f));
                _counter.fontStyle = FontStyle.Bold;
                _counter.resizeTextForBestFit = true;
                _counter.resizeTextMinSize = 20;
                _counter.resizeTextMaxSize = 46;
                _counter.raycastTarget = false;
            }
            else
            {
                var wood = new Color(0.85f, 0.56f, 0.24f, 0.98f);
                var scRt = UIFactory.Sub(root, "StarCounter", new Vector2(1f, 0.862f), new Vector2(1f, 0.970f), Vector2.zero, Vector2.zero);
                scRt.pivot = new Vector2(1f, 0.5f);
                scRt.anchoredPosition = new Vector2(-16f, 0f);
                var scFit = scRt.gameObject.AddComponent<AspectRatioFitter>();
                scFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
                scFit.aspectRatio = 2.5f;
                var scBg = scRt.gameObject.AddComponent<Image>();
                scBg.sprite = UIFactory.RoundedSprite(24);
                scBg.type = Image.Type.Sliced;
                scBg.color = wood;
                scBg.raycastTarget = false;

                var scRim = UIFactory.Root(scRt, "rim").gameObject.AddComponent<Image>();
                scRim.sprite = UIFactory.RoundedBorderSprite(24, 3);
                scRim.type = Image.Type.Sliced;
                scRim.color = new Color(0.34f, 0.16f, 0.04f, 1f);
                scRim.raycastTarget = false;

                var scIconRt = UIFactory.Place(scRt, "starIcon", 0.06f, 0.14f, 0.34f, 0.86f);
                var scIcon = scIconRt.gameObject.AddComponent<Image>();
                scIcon.sprite = UIFactory.GlossyStarSprite(128);
                scIcon.preserveAspect = true;
                scIcon.color = Color.white;
                scIcon.raycastTarget = false;

                _drawnCounter = scRt;
                var scTitle = UIFactory.Place(scRt, "txtHolder", 0.34f, 0.08f, 0.94f, 0.92f);
                _counter = UIFactory.Label(scTitle, "t", "0/15", 42, new Color(0.32f, 0.14f, 0.03f, 1f));
                _counter.fontStyle = FontStyle.Bold;
                _counter.resizeTextForBestFit = true;
                _counter.resizeTextMinSize = 20;
                _counter.resizeTextMaxSize = 42;
                _counter.raycastTarget = false;
            }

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

            // Engraved star slot plaque under each level card (3 carved star sockets + gold earned stars)
            _starSlots = new StarSlotRow[LevelCount];
            for (int i = 0; i < LevelCount; i++)
                _starSlots[i] = BuildStarSlotRow(_stage, i);

            // Droppy on the left (Art/levels_tab/droppy or Art/main_menu/droppy), skipped if missing
            var dt = LoadOpt("droppy");
            if (dt != null) { _droppy = Pic(_stage, "Droppy", dt, 0.013f, 0.15f, 0.207f, 0.61f, false); _droppy.rectTransform.pivot = new Vector2(0.5f, 0f); var hop = _droppy.gameObject.AddComponent<DroppyHopFX>(); hop.stage = _stage; }

            // The banner "دروبي مستنيك في المرحلة الجاية" is already part of levels_bg, so nothing is drawn here.

            Refresh();
        }

        static float CardX(int i) { return 0.28f + i * 0.154f; }
        static float CardH(int i) { return 0.36f * (1f - 0.04f * i); }

        static StarSlotRow BuildStarSlotRow(Transform parent, int index)
        {
            float cx = CardX(index);
            var plaqueRt = UIFactory.Place(parent, "StarSlot" + (index + 1), cx - 0.066f, 0.204f, cx + 0.066f, 0.284f);

            // Dark-brown pill outline matching star_0..5 badge art (#58280C)
            var frame = plaqueRt.gameObject.AddComponent<Image>();
            frame.sprite = UIFactory.RoundedSprite(26);
            frame.type = Image.Type.Sliced;
            frame.color = new Color(0.35f, 0.16f, 0.05f, 1f);
            frame.raycastTarget = false;

            // Warm honey-wood body matching star_0..5 badge art
            var innerRt = UIFactory.Sub(plaqueRt, "Inner", Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            var inner = innerRt.gameObject.AddComponent<Image>();
            inner.sprite = UIFactory.RoundedSprite(22);
            inner.type = Image.Type.Sliced;
            inner.color = new Color(0.90f, 0.60f, 0.27f, 1f);
            inner.raycastTarget = false;

            // Subtle top highlight rim like the top of star_0..5
            var rimRt = UIFactory.Place(innerRt, "Shine", 0.06f, 0.72f, 0.94f, 0.92f);
            var rim = rimRt.gameObject.AddComponent<Image>();
            rim.sprite = UIFactory.RoundedSprite(10);
            rim.type = Image.Type.Sliced;
            rim.color = new Color(1f, 0.91f, 0.70f, 0.42f);
            rim.raycastTarget = false;

            var maskSp = UIFactory.PuffyStarMaskSprite(128);
            var glossySp = UIFactory.GlossyStarSprite(128);
            var row = new StarSlotRow
            {
                frame = frame,
                inner = inner,
                carved = new Image[3],
                earned = new Image[3]
            };

            for (int k = 0; k < 3; k++)
            {
                float x0 = 0.05f + k * 0.30f;
                float x1 = x0 + 0.30f;
                float y0 = k == 1 ? 0.08f : 0.12f;
                float y1 = k == 1 ? 0.96f : 0.88f;
                var cell = UIFactory.Place(innerRt, "S" + k, x0, y0, x1, y1);

                // Engraved bevel edge
                var bevelRt = UIFactory.Sub(cell, "Bevel", Vector2.zero, Vector2.one, new Vector2(1.5f, -1.5f), new Vector2(1.5f, -1.5f));
                var bevel = bevelRt.gameObject.AddComponent<Image>();
                bevel.sprite = maskSp;
                bevel.preserveAspect = true;
                bevel.color = new Color(1f, 0.88f, 0.62f, 0.32f);
                bevel.raycastTarget = false;

                // Carved hollow star socket matching the puffy star silhouette
                var carved = UIFactory.Img(cell, "Carved", maskSp, new Color(0.32f, 0.15f, 0.05f, 0.88f), true);
                carved.raycastTarget = false;
                row.carved[k] = carved;

                // Earned puffy golden star matching the top-right badge star
                var fillRt = UIFactory.Sub(cell, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var fill = fillRt.gameObject.AddComponent<Image>();
                fill.sprite = glossySp;
                fill.preserveAspect = true;
                fill.color = Color.white;
                fill.raycastTarget = false;
                fill.gameObject.SetActive(false);
                row.earned[k] = fill;
            }
            return row;
        }

        static void ApplyStarSlotRow(StarSlotRow row, int earnedCount, bool unlocked)
        {
            if (row.frame != null)
                row.frame.color = unlocked ? new Color(0.35f, 0.16f, 0.05f, 1f) : new Color(0.32f, 0.22f, 0.14f, 0.78f);
            if (row.inner != null)
                row.inner.color = unlocked ? new Color(0.90f, 0.60f, 0.27f, 1f) : new Color(0.62f, 0.48f, 0.34f, 0.82f);

            for (int k = 0; k < 3; k++)
            {
                bool got = k < earnedCount;
                if (row.carved != null && row.carved[k] != null)
                    row.carved[k].color = unlocked ? new Color(0.32f, 0.15f, 0.05f, 0.88f) : new Color(0.28f, 0.19f, 0.11f, 0.72f);
                if (row.earned != null && row.earned[k] != null)
                    row.earned[k].gameObject.SetActive(got);
            }
        }
        Text _counter;
        RawImage _counterImg;
        RectTransform _drawnCounter;
        int _hover = -1;
        Vector2 _droppyBase;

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
            int totalStars = 0;
            for (int i = 1; i <= LevelCount; i++) totalStars += Mathf.Clamp(StarsOf(i), 0, 3);
            if (_counter != null) _counter.text = totalStars + "/" + (LevelCount * 3);
            if (_drawnCounter != null) _drawnCounter.gameObject.SetActive(true);
            for (int i = 0; i < LevelCount; i++)
            {
                if (_cards[i] != null) ApplyArt(i, Done < LevelCount ? Done : -1);
                
            }
            if (_starSlots != null)
            {
                for (int i = 0; i < LevelCount; i++)
                    ApplyStarSlotRow(_starSlots[i], Mathf.Clamp(StarsOf(i + 1), 0, 3), Unlocked(i + 1));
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
            if (_cards == null || _stage == null) return;
            int cur = Done < LevelCount ? Done : -1; // current level index (0-based), none when all done
            int active = (_hover >= 0 && Unlocked(_hover + 1)) ? _hover : cur;
            for (int k = 0; k < LevelCount; k++)
            {
                if (_cards[k] == null) continue;
                bool lit = (k == active);
                ApplyArt(k, cur);
                _target[k] = lit ? 1.08f : 1f;
                if (_fx[k] != null) _fx[k].target = _target[k]; // pulse itself runs in LevelCardFX.LateUpdate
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
