
         using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Main menu. Two states:
    //  - Home: the user's menu art full-screen, three big REAL buttons
    //    (المعلومات / الشات بوت / ابدأ) over the art, animated Droppy.
    //  - Tab view: top bar (back arrow + SaveWaterEG logo only) with the tab content below.
    public class MainMenuController : MonoBehaviour
    {
        RectTransform _homePanel, _tabBar, _contentWrap;
        RectTransform _infoPanel, _chatPanel, _charsPanel, _extraPanel, _levelsPanel;
        RectTransform _tabsBg;
        int _tab = -1;

        void Start()
        {
            UIFactory.EnsureCamera(new Color(0.42f, 0.76f, 0.96f));
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.EnsureCanvas("MenuCanvas");
            canvas.gameObject.AddComponent<UISoundManager>();
            canvas.gameObject.AddComponent<TransparentButtonFix>();
            var root = canvas.transform;

            // خلفية السما والمعالم ورا التابات
            var tabBgTex = Resources.Load<Texture2D>("Art/characters_tab/characters_tab_bg");
            if (tabBgTex != null)
            {
                _tabsBg = UIFactory.Root(root, "TabsBG");
                var tabsRaw = _tabsBg.gameObject.AddComponent<RawImage>();
                tabsRaw.texture = tabBgTex;
                tabsRaw.raycastTarget = false;
            }

            // ---------- tab content (the info tab draws its own full-screen art) ----------
            _contentWrap = UIFactory.Place(root, "Content", 0.025f, 0.015f, 0.975f, 0.845f);
            UIFactory.Panel(_contentWrap, "sky", new Color(0.42f, 0.76f, 0.96f, 0f));
            _infoPanel = UIFactory.Root(_contentWrap, "InfoPanel");
            _infoPanel.gameObject.AddComponent<InfoTabController>();
            _chatPanel = UIFactory.Root(_contentWrap, "ChatPanel");
            var chatCtl = _chatPanel.gameObject.AddComponent<ChatbotController>();
            chatCtl.OnClose = ShowHome; // red X in the chat header goes home
            _extraPanel = UIFactory.Root(_contentWrap, "ExtraPanel"); // empty on purpose, add content later

            // ---------- top bar: back arrow (left) + SaveWaterEG logo only ----------
            _tabBar = UIFactory.Place(root, "TopBar", 0, 0.855f, 1, 1);

            // زرار الرجوع
            var backRt = UIFactory.Place(_tabBar, "Back", 0.012f, 0.06f, 0.075f, 0.94f);
            var backTex = Resources.Load<Texture2D>("Art/informations_tab/buttons/btn_back");
            if (backTex == null) backTex = Resources.Load<Texture2D>("Art/characters_tab/btn_back");
            Sprite backSprite = null;
            if (backTex != null)
                backSprite = Sprite.Create(backTex, new Rect(0, 0, backTex.width, backTex.height), new Vector2(0.5f, 0.5f), 100f);
            var backImg = UIFactory.Img(backRt, "img", backSprite, Color.white);
            backImg.preserveAspect = true;
            var backBtn = backRt.gameObject.AddComponent<Button>();
            backBtn.targetGraphic = backImg;
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(ShowHome);

            // لوجو اللعبة جنب زرار الرجوع
            var logoTex = Resources.Load<Texture2D>("Art/main_menu/logo");
            if (logoTex != null)
            {
                var logoRt = UIFactory.Place(_tabBar, "Logo", 0.085f, 0f, 0.30f, 1.06f);
                var logoSprite = Sprite.Create(logoTex, new Rect(0, 0, logoTex.width, logoTex.height), new Vector2(0.5f, 0.5f), 100f);
                var logoImg = UIFactory.Img(logoRt, "img", logoSprite, Color.white);
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
            }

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
            SetContentFullScreen(tab == 0 || tab == 1); // info tab draws its own full-screen art under the top bar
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
        }

        // Chat and Info tabs: content fills the whole screen. Other tabs: normal area under the top bar.
        void SetContentFullScreen(bool full)
        {
            if (full) { _contentWrap.anchorMin = Vector2.zero; _contentWrap.anchorMax = Vector2.one; }
            else { _contentWrap.anchorMin = new Vector2(0.025f, 0.015f); _contentWrap.anchorMax = new Vector2(0.975f, 0.845f); }
            _contentWrap.offsetMin = Vector2.zero;
            _contentWrap.offsetMax = Vector2.zero;
        }
    }
}

