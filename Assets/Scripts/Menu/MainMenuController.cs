using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Main menu. Two states:
    //  - Home: the user's menu art full-screen, three big REAL buttons
    //    (المعلومات / الشات بوت / الشخصيات) over the art's button row, animated Droppy.
    //  - Tab view: top bar (home + 3 tabs) with the tab content below.
    public class MainMenuController : MonoBehaviour
    {
        RectTransform _homePanel, _tabBar, _contentWrap;
        RectTransform _infoPanel, _chatPanel, _charsPanel, _extraPanel, _levelsPanel;
        RectTransform _tabsBg;
        Button _tabInfo, _tabChat, _tabChars, _tabExtra;

        // ===== 4th tab (empty for now). Change the name here, that's all. =====
        const string ExtraTabName = "المستويات";
        const string ExtraTabIcon = "🏆";
        static readonly Color ExtraOrange = new Color(0.98f, 0.55f, 0.12f);
        int _tab = -1;

        static readonly Color InfoBlue = new Color(0.10f, 0.55f, 0.95f);
        static readonly Color ChatGreen = new Color(0.20f, 0.75f, 0.30f);
        static readonly Color CharsPurple = new Color(0.55f, 0.30f, 0.85f);

        void Start()
        {
            UIFactory.EnsureCamera(new Color(0.42f, 0.76f, 0.96f));
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.EnsureCanvas("MenuCanvas");
            canvas.gameObject.AddComponent<UISoundManager>();
            canvas.gameObject.AddComponent<TransparentButtonFix>();
            var root = canvas.transform;

                        // خلفية السما والمعالم ورا التابات
            var tabBgTex = Resources.Load<Texture2D>("Art/information_tab/characters_tab_bg");
            if (tabBgTex != null)
            {
                _tabsBg = UIFactory.Root(root, "TabsBG");
                var tabsRaw = _tabsBg.gameObject.AddComponent<RawImage>();
                tabsRaw.texture = tabBgTex;
                tabsRaw.raycastTarget = false;
            }

            // ---------- tab content (under the top bar) ----------
            _contentWrap = UIFactory.Place(root, "Content", 0.025f, 0.015f, 0.975f, 0.845f);
            UIFactory.Panel(_contentWrap, "sky", new Color(0.42f, 0.76f, 0.96f, 0f));
            _infoPanel = UIFactory.Root(_contentWrap, "InfoPanel");
            _infoPanel.gameObject.AddComponent<InfoTabController>();
            _chatPanel = UIFactory.Root(_contentWrap, "ChatPanel");
            var chatCtl = _chatPanel.gameObject.AddComponent<ChatbotController>();
            chatCtl.OnClose = ShowHome; // red X in the chat header goes home
            _extraPanel = UIFactory.Root(_contentWrap, "ExtraPanel"); // empty on purpose, add content later

            // ---------- top bar ----------
            _tabBar = UIFactory.Place(root, "TopBar", 0, 0.855f, 1, 1);
           
                        // زرار الرجوع
            var backRt = UIFactory.Place(_tabBar, "Back", 0.012f, 0.06f, 0.075f, 0.94f);
            var backSprite = Resources.Load<Sprite>("Art/information_tab/btn_back");
            var backImg = UIFactory.Img(backRt, "img", backSprite, Color.white);
            backImg.preserveAspect = true;
            var backBtn = backRt.gameObject.AddComponent<Button>();
            backBtn.targetGraphic = backImg;
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(ShowHome);
            _tabInfo  = MakeSpriteTab(_tabBar, "TabInfo",  "btn_info",   0.205f, 0.355f, () => ShowTab(0));
            _tabChat  = MakeSpriteTab(_tabBar, "TabChat",  "btn_chat",   0.365f, 0.515f, () => ShowTab(1));
            // Characters and Levels buttons are gone: one Start button leads Start -> Characters -> Levels -> Game
            _tabChars = MakeSpriteTab(_tabBar, "TabStart", "btn_start", 0.525f, 0.675f, () => ShowTab(2));
            // ---------- home panel (menu art + real buttons + animated Droppy) ----------
            _homePanel = UIFactory.Root(root, "HomePanel");
            // Background drawn as a RawImage straight from the texture (no sprite mesh),
            // stretched over the whole screen. Falls back to a flat sky colour.
            var bgTex = Resources.Load<Texture2D>("Art/main_menu/menu_bg") ?? Resources.Load<Texture2D>("Art/menu_bg");
            if (bgTex != null)
            {
                var bgRt = UIFactory.Root(_homePanel, "BG");
                var raw = bgRt.gameObject.AddComponent<RawImage>();
                raw.texture = bgTex;
                raw.color = Color.white;
                raw.raycastTarget = false;
                Debug.Log("[SaveWaterEG] menu_bg loaded: " + bgTex.width + "x" + bgTex.height);
            }
            else
            {
                Debug.LogWarning("[SaveWaterEG] Art/menu_bg NOT found in Resources/Art");
                UIFactory.Panel(_homePanel, "BG", new Color(0.42f, 0.76f, 0.96f));
            }

            // animated Droppy where the art's Droppy stood
            var droppyRt = UIFactory.Place(_homePanel, "Droppy", 0.109f, 0.115f, 0.379f, 0.644f);
            var droppySprite = LoadDroppySprite();
            if (droppySprite != null)
            {
                UIFactory.Img(droppyRt, "img", droppySprite, Color.white);
                droppyRt.gameObject.AddComponent<DroppyAnimator>();
            }

            // The art has the three buttons drawn on it. Each one is copied on top of itself as a
            // live button (cut from the art) that breathes, grows on hover, dips on press and
            // bounces when clicked. Falls back to an invisible click area if the cut-out is missing.
            LiveButton("info", "BtnInfo", 0.391f, 0.250f, 0.518f, 0.465f, 0f, () => ShowTab(0));
            LiveButton("chat", "BtnChat", 0.529f, 0.250f, 0.656f, 0.465f, 1.3f, () => ShowTab(1));
            LiveButton("start", "BtnStart", 0.668f, 0.250f, 0.797f, 0.465f, 2.6f, () => ShowTab(2)); // Start -> Characters

            // Characters tab: full screen, on top of everything (has its own top tabs and back arrow)
            _charsPanel = UIFactory.Root(root, "CharsPanel");
            var charsCtl = _charsPanel.gameObject.AddComponent<CharactersTabController>();
            charsCtl.onTab = ShowTab;
            charsCtl.onHome = ShowHome;

            // Levels tab: full screen too (own top tabs, back arrow, progress, islands)
            _levelsPanel = UIFactory.Root(root, "LevelsPanel");
            var levelsCtl = _levelsPanel.gameObject.AddComponent<LevelsTabController>();
            levelsCtl.onTab = ShowTab;
            levelsCtl.onBack = () => ShowTab(2); // Levels -> back goes to Characters, not the menu
            levelsCtl.onHome = ShowHome;

            ShowHome();
        }

        void BigMenuButton(Transform parent, string name, string icon, string label, float xMin, Color color, UnityEngine.Events.UnityAction act)
        {
            var rt = UIFactory.Place(parent, name, xMin, 0.05f, xMin + 0.165f, 0.33f);
            var b = UIFactory.MakeButton(rt, "b", "", 30, color, Color.white, act);
            var ol = b.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0, 0, 0, 0.25f); ol.effectDistance = new Vector2(0, -4);
            var iconRt = UIFactory.Place(rt, "icon", 0.15f, 0.42f, 0.85f, 0.97f);
            UIFactory.Label(iconRt, "t", icon, 64, Color.white);
            var labRt = UIFactory.Place(rt, "label", 0.03f, 0.05f, 0.97f, 0.4f);
            var t = UIFactory.Label(labRt, "t", label, 34, Color.white);
            t.fontStyle = FontStyle.Bold;
            var tol = t.gameObject.AddComponent<Outline>();
            tol.effectColor = new Color(0, 0, 0, 0.4f);
            UIFactory.AddPopIn(rt.gameObject);
        }


        // Loads a sprite from several paths. Works even if the PNG is imported as "Default" texture (not Sprite).
        public static Sprite LoadDroppySprite()
        {
            string[] paths = { "Art/main_menu/droppy", "Art/droppy", "Art/Characters/droppy", "Art/Info/droppy" };
            foreach (var p in paths)
            {
                var sp = Resources.Load<Sprite>(p);
                if (sp != null) return sp;
                var tex = Resources.Load<Texture2D>(p);
                if (tex != null)
                {
                    Debug.Log("[SaveWaterEG] droppy loaded as Texture2D from " + p + " (building sprite)");
                    return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            Debug.LogWarning("[SaveWaterEG] droppy NOT found. Tried: " + string.Join(", ", paths) + " (under Assets/Resources)");
            return null;
        }

        void LiveButton(string art, string name, float xMin, float yMin, float xMax, float yMax, float phase, UnityEngine.Events.UnityAction act)
        {
            string folder = art == "info" ? "Info" : art == "chat" ? "Chat" : art == "start" ? "Start" : "Characters";
            var tex = Resources.Load<Texture2D>("Art/main_menu/btn_" + art);
            if (tex == null) tex = Resources.Load<Texture2D>("Art/" + folder + "/btn_" + art);
            if (tex == null) tex = Resources.Load<Texture2D>("Art/btn_" + art); // old flat path fallback
            if (tex == null) { UIFactory.GhostButton(_homePanel, name, xMin, yMin, xMax, yMax, act); return; }
            var rt = UIFactory.Place(_homePanel, name, xMin, yMin, xMax, yMax);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(act);
            var fx = rt.gameObject.AddComponent<MenuButtonFX>();
            fx.phase = phase;
        }

        Button MakeTab(Transform parent, string name, string label, float xMin, float xMax, Color color, UnityEngine.Events.UnityAction act)
        {
            var rt = UIFactory.Place(parent, name, xMin, 0.1f, xMax, 0.9f);
            var b = UIFactory.MakeButton(rt, "b", label, 30, color, Color.white, act);
            var t = b.GetComponentInChildren<Text>();
            t.fontStyle = FontStyle.Bold;
            var ol = t.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0, 0, 0, 0.35f);
            return b;
        }
        Button MakeSpriteTab(Transform parent, string name, string spriteName, float xMin, float xMax, UnityEngine.Events.UnityAction act)
        {
            var rt = UIFactory.Place(parent, name, xMin, 0.1f, xMax, 0.9f);
            var sprite = Resources.Load<Sprite>("Art/information_tab/" + spriteName);
            var img = UIFactory.Img(rt, "img", sprite, Color.white);
            img.preserveAspect = true;
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(act);
            return b;
        }

        void ShowHome()
        {
            _tab = -1;
            if (_tabsBg != null) _tabsBg.gameObject.SetActive(false);
            _homePanel.gameObject.SetActive(true);
            _tabBar.gameObject.SetActive(false);
            _contentWrap.gameObject.SetActive(false);
            _charsPanel.gameObject.SetActive(false);
            _levelsPanel.gameObject.SetActive(false);
            UIFactory.AddPopIn(_homePanel.gameObject);
            _homePanel.gameObject.SetActive(false);
            _homePanel.gameObject.SetActive(true);
        }

        void ShowTab(int tab)
        {
            if (tab == _tab) return;
            _tab = tab;
            if (_tabsBg != null) _tabsBg.gameObject.SetActive(true);
            _homePanel.gameObject.SetActive(false);
            _tabBar.gameObject.SetActive(tab == 0); // chat (1) is full screen with no top bar; Characters and Levels have their own top row
            SetContentFullScreen(tab == 1);
            _contentWrap.gameObject.SetActive(tab != 2 && tab != 3);
            _infoPanel.gameObject.SetActive(tab == 0);
            _chatPanel.gameObject.SetActive(tab == 1);
            _charsPanel.gameObject.SetActive(tab == 2);
            _extraPanel.gameObject.SetActive(false);
            _levelsPanel.gameObject.SetActive(tab == 3);
            var active = tab == 0 ? _infoPanel : tab == 1 ? _chatPanel : tab == 2 ? _charsPanel : _levelsPanel;
            UIFactory.AddPopIn(active.gameObject);
            active.gameObject.SetActive(false);
            active.gameObject.SetActive(true);
            LayoutTopTabs(tab);
        }

        // Chat tab: content fills the whole screen. Other tabs: back to the normal area under the top bar.
        void SetContentFullScreen(bool full)
        {
            if (full) { _contentWrap.anchorMin = Vector2.zero; _contentWrap.anchorMax = Vector2.one; }
            else { _contentWrap.anchorMin = new Vector2(0.025f, 0.015f); _contentWrap.anchorMax = new Vector2(0.975f, 0.845f); }
            _contentWrap.offsetMin = Vector2.zero; _contentWrap.offsetMax = Vector2.zero;
        }

        // Top buttons sit on the RIGHT edge (back arrow stays at the left). The button of the page you are on is removed
        // (not dimmed), the remaining ones close up from the left.
        void LayoutTopTabs(int tab)
        {
            var all = new Button[] { _tabInfo, _tabChat, _tabChars };   // Info, Chat, Start
            int current = tab == 0 ? 0 : tab == 1 ? 1 : 2;               // Start also covers Characters/Levels
            int visible = 0;
            for (int i = 0; i < all.Length; i++) if (i != current) visible++;
            float x = 0.99f - (visible * 0.15f + (visible - 1) * 0.01f); // right-aligned, closes up toward the right
            for (int i = 0; i < all.Length; i++)
            {
                var b = all[i];
                if (b == null) continue;
                bool show = i != current;
                b.gameObject.SetActive(show);
                if (!show) continue;
                var rt = (RectTransform)b.transform;
                rt.anchorMin = new Vector2(x, 0.1f);
                rt.anchorMax = new Vector2(x + 0.15f, 0.9f);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                var g = b.targetGraphic; if (g != null) g.color = Color.white;
                x += 0.16f;
            }
        }
    }
}
