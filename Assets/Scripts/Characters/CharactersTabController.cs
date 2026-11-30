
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

            TopTab("btn_info", "TabInfo", 0.205f,
                () => Go(0), false);

            TopTab("btn_chat", "TabChat", 0.365f,
                () => Go(1), false);

            TopTab("btn_chars", "TabChars", 0.525f,
                null, true);

            TopTab("btn_levels", "TabLevels", 0.685f,
                () => Go(3), false);

            // Back button
            var backRt = UIFactory.Place(
                _stage,
                "Back",
                0.012f, 0.8637f,
                0.075f, 0.9913f
            );

            var backSprite = Resources.Load<Sprite>("Art/information_tab/btn_back");

            var backImg = UIFactory.Img(backRt, "img", backSprite, Color.white);
            backImg.preserveAspect = true;
            backImg.raycastTarget = true;

            var backBtn = backRt.gameObject.AddComponent<Button>();
            backBtn.targetGraphic = backImg;
            backBtn.transition = Selectable.Transition.None;

            backBtn.onClick.AddListener(() =>
            {
                if (onHome != null)
                    onHome();
            });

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

                _cards[i] = card;
            }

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
              //  raw.rectTransform.localScale = Vector3.one * 1.08f;
            }
        }

        void Go(int tab)
        {
            if (onTab != null)
                onTab(tab);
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

            if (GameManager.I != null)
                GameManager.I.StartGame();
        }
    }
}