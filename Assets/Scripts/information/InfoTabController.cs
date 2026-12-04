using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Info tab drawn over the designed backdrop Art/informations_tab/information_bg_.
    // The art already carries the filter panel frame, the illustrated map, the compass,
    // the wooden sign, Droppy and his hint bubble - so this controller only adds the
    // interactive parts on top, in the backdrop's own coordinate space:
    //   - the SaveWaterEG title, laid over the banner that is already in the backdrop
    //   - 5 real filter rows (art with baked icon + label, green check when selected)
    //   - the "show all" button at the bottom of the filter panel
    //   - 10 tappable pins on the map (pulse + tap opens the info card)
    //   - the location info card on the right, as big as in his design; it is open on
    //     Sharm El Sheikh from the start and switches when a pin is tapped
    //
    // The numbers below are measured straight off his design mock (1344 x 756), so the wide
    // layout is that mock 1:1. The backdrop is never blurred and never letterboxed: the stage
    // covers the screen (EnvelopeParent), so the art always fills it edge to edge.
    //
    // Two layouts, picked from the screen aspect:
    //   wide  (aspect >= 1.15): the whole backdrop as designed.
    //   tall  (aspect <  1.15): the same art is split into header / filter panel / map cards
    //                           and stacked; every card is cut from the same texture with a
    //                           RawImage uvRect (no extra assets), so both layouts share one
    //                           set of numbers.
    public class InfoTabController : MonoBehaviour
    {
        const float BgAspect = 1344f / 756f; // information_bg_ design resolution
        const float BgW = 1344f, BgH = 756f;

        // art-space rectangles inside information_bg_ (pixels, y from the top)
        const float PanelX0 = 6f, PanelY0 = 126f, PanelX1 = 322f, PanelY1 = 716f;   // white filter panel + its frame
        const float MapX0 = 324f, MapY0 = 150f, MapX1 = 975f, MapY1 = 705f;         // map (inside the blue board)
        const float HdrX0 = 430f, HdrY0 = 10f, HdrX1 = 950f, HdrY1 = 152f;          // "Information" banner

        // filter rows, in art pixels: 247x56, pitch 70, first centre y 277, button centre y 632
        const float RowX0 = 35f, RowX1 = 282f, RowY1 = 277f, RowPitch = 70f, RowH = 56f;
        const float BtnX0 = 35f, BtnX1 = 282f, BtnY = 632f, BtnH = 56f;

        static readonly string[] Types = { "fresh", "salty", "ground", "well", "spring" };

        // pin positions on the backdrop (0..1, y from bottom). No text: names live inside the pin and card images.
        class Loc { public string id, type; public float x, y; public Loc(string i, string t, float px, float py) { id = i; type = t; x = px; y = py; } }
        static readonly Loc[] Locs = {
            new Loc("alex","salty",0.396f,0.723f), new Loc("portsaid","salty",0.535f,0.722f),
            new Loc("cairo","fresh",0.475f,0.635f), new Loc("siwa","spring",0.314f,0.587f),   // natural springs, not groundwater - matches his new Siwa card
            new Loc("assiut","ground",0.441f,0.460f),   // groundwater (مياه جوفية) chip on his Assiut card, green pin
            new Loc("sharm","salty",0.622f,0.569f),
            new Loc("aswan","fresh",0.538f,0.334f), new Loc("wadynile","fresh",0.353f,0.334f),
            new Loc("nasser","fresh",0.568f,0.196f), new Loc("wagamal","well",0.323f,0.205f) };
        // designed filter row art (Art/filter_rows), aligned with Types
        static readonly string[] FilterArt = { "fresh_water", "salt_water", "ground_water", "wells", "Natural-eyes" };

        readonly Dictionary<string, bool> _enabled = new Dictionary<string, bool>();
        readonly Dictionary<string, Image> _rowImgs = new Dictionary<string, Image>();
        readonly Dictionary<string, Sprite> _rowNormal = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Sprite> _rowSel = new Dictionary<string, Sprite>();
        readonly List<GameObject> _pins = new List<GameObject>();
        readonly List<Loc> _pinLocs = new List<Loc>();
        RectTransform _panelRt, _mapRt, _card, _cardImageRt;
        Image _cardImage;
        Loc _cardLoc;                          // which place the card is showing
        const string DefaultCardId = "sharm";  // his design opens on Sharm El Sheikh

        void Start()
        {
            Debug.Log("[SaveWaterEG] InfoTab build v22 (04-12): the top-bar back arrow gets the same MenuButtonFX hover as the Characters tab arrow; unticking a filter row hides the pins of that water type; Siwa = natural springs, Assiut = groundwater, Wadi El Gamal = wells, Aswan and Wadi El Nil = fresh");
            foreach (var t in Types) _enabled[t] = true;
            var root = (RectTransform)transform;

            var bgTex = Resources.Load<Texture2D>("Art/informations_tab/information_bg_");
            BuildBackdrop(root, bgTex);

            if (ScreenAspect(root) < 1.15f) BuildTall(root, bgTex);
            else BuildWide(root, bgTex);

            UpdateChecks();
            RefreshPins();
            ShowDefaultCard(); // the card is open from the start, as in his design
            HideStrayLogo(root); // belt and braces: nothing in this script draws a title any more
            AttachBackHover(root); // the back arrow is the top bar's button, built by MainMenuController
        }

        // The back arrow in this tab is NOT built here: MainMenuController makes it as the top bar's
        // "Back" button, so it only had a plain Button and no hover. The Characters tab arrow carries
        // MenuButtonFX (grows a little on hover, dips on press, bounces on click) - the exact same
        // component is added here, so both arrows behave the same. It only touches the arrow's scale.
        void AttachBackHover(RectTransform root)
        {
            var canvas = root.GetComponentInParent<Canvas>();
            Transform top = canvas != null ? canvas.transform : root;
            var back = FindBackButton(top);
            if (back == null)
            {
                Debug.LogWarning("[SaveWaterEG] info tab: back arrow not found, hover not added");
                return;
            }
            var fx = back.GetComponent<MenuButtonFX>();
            if (fx == null) fx = back.gameObject.AddComponent<MenuButtonFX>();
            fx.phase = 0f; // same phase as the Characters tab arrow
            Debug.Log("[SaveWaterEG] info tab back arrow hover attached to " + back.name);
        }

        // Finds the top bar's back arrow: the button named "Back" under TopBar, else any un-fx'd
        // button that shows the btn_back art (in case the object was renamed in his project).
        static Transform FindBackButton(Transform root)
        {
            var btns = root.GetComponentsInChildren<Button>(true);
            Transform loose = null;
            for (int i = 0; i < btns.Length; i++)
            {
                var t = btns[i].transform;
                if (t.GetComponent<MenuButtonFX>() != null) continue; // the Characters tab arrow already has it
                if (t.name != "Back") continue;
                if (t.parent != null && t.parent.name == "TopBar") return t;
                if (loose == null) loose = t;
            }
            if (loose != null) return loose;
            for (int i = 0; i < btns.Length; i++)
            {
                var t = btns[i].transform;
                if (t.GetComponent<MenuButtonFX>() != null) continue;
                var img = btns[i].targetGraphic as Image;
                if (img == null || img.sprite == null || img.sprite.texture == null) continue;
                string n = img.sprite.texture.name.ToLowerInvariant();
                if (n.Contains("btn_back") || n.Contains("back_arrow")) return t;
            }
            return null;
        }

        // This tab no longer draws any title: the word "Information" is baked into information_bg_.
        // If an old install still has the "logo_title" overlay somewhere (a leftover object from the
        // previous script, or one left in the scene), it would sit on top of that word - so find any
        // image still showing logo_title in this canvas and switch it off. Nothing else is touched.
        static void HideStrayLogo(RectTransform root)
        {
            var canvas = root.GetComponentInParent<Canvas>();
            Transform top = canvas != null ? canvas.transform : root;
            bool hid = false;
            var images = top.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                var sp = images[i].sprite;
                if (sp != null && sp.texture != null && sp.texture.name.StartsWith("logo_title"))
                { images[i].gameObject.SetActive(false); hid = true; }
            }
            var raws = top.GetComponentsInChildren<RawImage>(true);
            for (int i = 0; i < raws.Length; i++)
            {
                var tx = raws[i].texture;
                if (tx != null && tx.name.StartsWith("logo_title"))
                { raws[i].gameObject.SetActive(false); hid = true; }
            }
            if (hid) Debug.Log("[SaveWaterEG] hid a stray logo_title overlay (the title comes from the art)");
        }

        // opens the card his design shows first (Sharm El Sheikh); pin taps switch it afterwards
        void ShowDefaultCard()
        {
            for (int i = 0; i < Locs.Length; i++)
                if (Locs[i].id == DefaultCardId) { OpenCard(Locs[i]); return; }
        }

        static float ScreenAspect(RectTransform root)
        {
            if (root != null && root.rect.height > 1f) return root.rect.width / root.rect.height;
            return (float)Screen.width / Mathf.Max(1, Screen.height);
        }

        // ---------------- full screen: the plain backdrop, no blur, no black bars ----------------
        void BuildBackdrop(RectTransform root, Texture2D bgTex)
        {
            if (bgTex == null) return;
            var rt = UIFactory.Root(root, "Backdrop");
            rt.SetAsFirstSibling();
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = bgTex;
            raw.color = Color.white;
            raw.raycastTarget = false;
            // cover: crop the art to the screen's aspect instead of stretching it (never blurred)
            float a = ScreenAspect(root);
            float u = 1f, v = 1f;
            if (a > BgAspect) v = BgAspect / a;
            else u = a / BgAspect;
            raw.uvRect = new Rect((1f - u) * 0.5f, (1f - v) * 0.5f, u, v);
        }

        // ---------------- wide screens: the whole backdrop, filling the screen ----------------
        void BuildWide(RectTransform root, Texture2D bgTex)
        {
            // No aspect fitter on purpose: like the Levels tab, ONE image is stretched over the whole
            // screen (no blur, no border, no crop). Every overlay uses the same normalized coordinates,
            // so rows, pins and the card always sit exactly on the art, at any window shape.
            var stage = UIFactory.Root(root, "Stage");

            if (bgTex != null)
            {
                var raw = stage.gameObject.AddComponent<RawImage>();
                raw.texture = bgTex;
                raw.color = Color.white;
                raw.raycastTarget = false;
            }
            else
            {
                Debug.LogWarning("[SaveWaterEG] Art/informations_tab/information_bg_ NOT found");
                UIFactory.Panel(stage, "bg", new Color(0.42f, 0.76f, 0.96f));
            }

            // tapping the map itself (not a pin) closes the info card.
            // It MUST be created BEFORE the map rect: a later sibling would sit on top of the pins
            // and swallow their taps (that is why tapping a pin did nothing).
            UIFactory.GhostButton(stage, "mapHit", MapX0 / BgW, 0f, MapX1 / BgW, 1f, HideCard);

            _panelRt = UIFactory.Place(stage, "PanelArt", PanelX0 / BgW, 1f - PanelY1 / BgH, PanelX1 / BgW, 1f - PanelY0 / BgH);
            _mapRt = UIFactory.Place(stage, "MapArt", MapX0 / BgW, 1f - MapY1 / BgH, MapX1 / BgW, 1f - MapY0 / BgH);

            BuildFilters(_panelRt);
            BuildPins(_mapRt);

            // Card size, measured off his mock (1344 x 756):
            //   width 972..1334 = 27% of the screen width, 4:3 shape, top 141, bottom 412.
            // Keeping the WIDTH share at every aspect keeps the card the same size relative to the map
            // and the panel as in his mock (a share of the HEIGHT made it look small on wide screens).
            // The bottom must never go below 412: that is where Droppy's paragraph starts (first line at
            // 410). If a 4:3 card of that width is taller than his mock, it grows UPWARD into the empty
            // sky instead of downward over the text, and only shrinks if it runs out of sky.
            const float cardRight = 0.9926f;
            const float cardTopDesign = 0.814f;     // his mock: card top 141/756
            const float cardBottomMax = 0.4550f;    // his mock: card bottom 412/756 (Droppy's text starts at 410)
            const float cardWShare = 0.2694f;       // his mock: card width 972..1334
            float scr = Mathf.Max(0.2f, ScreenAspect(root));
            float cardW = cardWShare;
            float cardH = cardW * scr * (1728f / 2304f);          // 4:3, never stretched
            float cardTop = cardTopDesign;
            if (cardH > cardTopDesign - cardBottomMax)
            {
                cardTop = cardBottomMax + cardH;                  // keep the bottom above his text, grow up
                if (cardTop > 0.97f)                              // no sky left: shrink instead
                {
                    cardTop = 0.97f;
                    cardH = cardTop - cardBottomMax;
                    cardW = cardH / (scr * (1728f / 2304f));
                }
            }
            BuildCard(stage, cardRight - cardW, cardTop - cardH, cardRight, cardTop);
        }

        // ---------------- tall screens: header / panel / map stacked, filled from the same texture ----------------
        void BuildTall(RectTransform root, Texture2D bgTex)
        {
            float a = ScreenAspect(root);                       // width / height of the tab
            float hdrAspect = (HdrX1 - HdrX0) / (HdrY1 - HdrY0);
            float panAspect = (PanelX1 - PanelX0) / (PanelY1 - PanelY0);
            float mapAspect = (MapX1 - MapX0) / (MapY1 - MapY0);

            // vertical plan (normalized to the tab height)
            float hdrW = 0.92f;
            float hdrH = hdrW * a / hdrAspect;
            float mapW = 0.94f;
            float mapH = mapW * a / mapAspect;
            float gap = 0.010f;
            float top = 0.012f;
            float bottom = 0.020f;

            float freeTop = top + hdrH + gap;
            float freeBot = 1f - bottom - mapH - gap;
            float freeH = Mathf.Max(0.05f, freeBot - freeTop);
            float panW = Mathf.Min(0.92f, freeH * panAspect / a);
            float panH = panW * a / panAspect;

            // header banner (the "Information" word is baked into the art itself)
            ArtCard(root, "Header", bgTex, HdrX0, HdrY0, HdrX1, HdrY1, 0.5f - hdrW / 2f, 1f - top - hdrH, 0.5f + hdrW / 2f, 1f - top);

            // filter panel, centred in the space between the header and the map
            float panTop = freeTop + (freeH - panH) * 0.5f;
            _panelRt = ArtCard(root, "PanelCard", bgTex, PanelX0, PanelY0, PanelX1, PanelY1,
                0.5f - panW / 2f, 1f - panTop - panH, 0.5f + panW / 2f, 1f - panTop);

            // map, full width at the bottom
            _mapRt = ArtCard(root, "MapCard", bgTex, MapX0, MapY0, MapX1, MapY1,
                0.5f - mapW / 2f, bottom, 0.5f + mapW / 2f, bottom + mapH);

            UIFactory.GhostButton(_mapRt, "mapHit", 0f, 0f, 1f, 1f, HideCard);
            BuildFilters(_panelRt);
            BuildPins(_mapRt);
            BuildCard(_mapRt, 0.03f, 0.03f, 0.97f, 0.97f);
        }

        // a piece of information_bg_ shown as its own card, cut with a uvRect (no extra assets)
        RectTransform ArtCard(RectTransform parent, string name, Texture2D tex, float ax0, float ay0, float ax1, float ay1,
                              float x0, float y0, float x1, float y1)
        {
            var rt = UIFactory.Place(parent, name, x0, y0, x1, y1);
            if (tex == null) return rt;
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            raw.uvRect = new Rect(ax0 / BgW, 1f - ay1 / BgH, (ax1 - ax0) / BgW, (ay1 - ay0) / BgH);
            return rt;
        }

        // ---------------- left: filter rows on the panel ----------------
        void BuildFilters(RectTransform panel)
        {
            float fx0 = (RowX0 - PanelX0) / (PanelX1 - PanelX0);
            float fx1 = (RowX1 - PanelX0) / (PanelX1 - PanelX0);
            float fh = RowH / (PanelY1 - PanelY0);

            for (int i = 0; i < Types.Length; i++)
            {
                string type = Types[i];
                float fcy = ((RowY1 + i * RowPitch) - PanelY0) / (PanelY1 - PanelY0); // from the panel's top
                var rowRt = UIFactory.Place(panel, "row_" + type, fx0, 1f - (fcy + fh * 0.5f), fx1, 1f - (fcy - fh * 0.5f));
                var artBase = "Art/filter_rows/" + FilterArt[i]; // pastel rows cut from his target panel
                var artTex = Resources.Load<Texture2D>(artBase);
                var artTexSel = Resources.Load<Texture2D>(artBase + "_selected");
                if (artTex == null || artTexSel == null)
                {
                    artBase = "Art/informations_tab/filter buttons/" + FilterArt[i];
                    artTex = Resources.Load<Texture2D>(artBase);
                    artTexSel = Resources.Load<Texture2D>(artBase + "_selected");
                }
                if (artTex != null && artTexSel != null)
                {
                    var normal = Sprite.Create(artTex, new Rect(0, 0, artTex.width, artTex.height), new Vector2(0.5f, 0.5f), 100f);
                    var sel = Sprite.Create(artTexSel, new Rect(0, 0, artTexSel.width, artTexSel.height), new Vector2(0.5f, 0.5f), 100f);
                    var rowImg = UIFactory.Img(rowRt, "img", normal, Color.white);
                    rowImg.preserveAspect = false; // the art is exactly the row's shape
                    var rowBtn = rowRt.gameObject.AddComponent<Button>();
                    rowBtn.targetGraphic = rowImg;
                    rowBtn.transition = Selectable.Transition.None;
                    var capturedType = type;
                    rowBtn.onClick.AddListener(() => Toggle(capturedType));
                    _rowImgs[type] = rowImg;
                    _rowNormal[type] = normal;
                    _rowSel[type] = sel;
                }
                else
                {
                    UIFactory.MakeButton(rowRt, "b", "", 20,
                        new Color(0.93f, 0.96f, 1f), new Color(0.12f, 0.25f, 0.4f), () => Toggle(type));
                }
                UIFactory.AddPopIn(rowRt.gameObject);
            }

            // "show all" button at the bottom of the panel
            float bh = BtnH / (PanelY1 - PanelY0);
            float bcy = (BtnY - PanelY0) / (PanelY1 - PanelY0);
            float bx0 = (BtnX0 - PanelX0) / (PanelX1 - PanelX0);
            float bx1 = (BtnX1 - PanelX0) / (PanelX1 - PanelX0);
            var allRt = UIFactory.Place(panel, "All", bx0, 1f - (bcy + bh * 0.5f), bx1, 1f - (bcy - bh * 0.5f));
            var showAllTex = Resources.Load<Texture2D>("Art/filter_rows/show_all_button"); // "عرض الكل", dark blue
            if (showAllTex == null) showAllTex = Resources.Load<Texture2D>("Art/show_all_button");
            if (showAllTex == null) showAllTex = Resources.Load<Texture2D>("Art/informations_tab/filter buttons/select_all");
            if (showAllTex != null)
            {
                var sp = Sprite.Create(showAllTex, new Rect(0, 0, showAllTex.width, showAllTex.height), new Vector2(0.5f, 0.5f), 100f);
                var img = UIFactory.Img(allRt, "img", sp, Color.white);
                img.preserveAspect = false; // stretch to fill
                var btn = allRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(ShowAll);
            }
            else
            {
                UIFactory.MakeButton(allRt, "b", "", 24, new Color(0.1f, 0.55f, 0.95f), Color.white, ShowAll);
            }
        }

        // ---------------- center: pins on the map ----------------
        void BuildPins(RectTransform map)
        {
            float mx = MapX1 - MapX0, my = MapY1 - MapY0;

            foreach (var loc in Locs)
            {
                var pinSprite = LoadPinSprite(loc.id);
                Debug.Log("[SaveWaterEG] pin " + loc.id + " (" + loc.type + ") -> " + (pinSprite == null ? "NOT FOUND" : (_lastCompact ? "pins_compact (new art)" : "OLD pin art (copy pins_compact folder!)")));
                if (pinSprite != null)
                {
                    // labeled pin art; the teardrop tip sits 23.5% up from the bottom of the image
                    float tip = _lastCompact ? 0.4994f : 0.235f;
                    // every pin gets the same height; width follows its art (Wadi El Gamal's label is longer)
                    float fh = _lastCompact ? 0.0900f * BgAspect * (1654f / 1840f) : 0.0900f * BgAspect * 1.5745f;
                    float fw = fh / BgAspect * (pinSprite.rect.width / pinSprite.rect.height);
                    // same pixel size, expressed inside the map rect
                    float mfh = fh * BgH / my;
                    float mfw = fw * BgW / mx;
                    float cx = (loc.x * BgW - MapX0) / mx;
                    // loc.y is measured from the bottom of the backdrop, Place() anchors are too,
                    // so the map's bottom edge is (BgH - MapY1) in that same space.
                    float cy = (loc.y * BgH - (BgH - MapY1)) / my;
                    var pin = UIFactory.Place(map, "pin_" + loc.id,
                        cx - mfw / 2f, cy - tip * mfh, cx + mfw / 2f, cy + (1f - tip) * mfh);
                    var img = UIFactory.Img(pin, "img", pinSprite, Color.white);
                    img.raycastTarget = false;
                    pin.gameObject.AddComponent<PinBob>(); // bounce by moving: scaling re-sampled the big pin texture every frame and made a thin line flicker on its edge

                    var b = UIFactory.GhostButton(pin, "hit", 0, 0, 1, 1, null);
                    var captured = loc;
                    b.onClick.AddListener(() => { Debug.Log("[SaveWaterEG] tapped pin " + captured.id); OpenCard(captured); });
                    _pins.Add(pin.gameObject);
                    _pinLocs.Add(loc);
                    continue;
                }
                Debug.LogWarning("[SaveWaterEG] pin image NOT found for " + loc.id);
                // fallback: colored dot, no text
                var pinFb = UIFactory.Place(map, "pin_" + loc.id,
                    (loc.x * BgW - MapX0) / mx - 0.05f, (loc.y * BgH - (BgH - MapY1)) / my - 0.06f,
                    (loc.x * BgW - MapX0) / mx + 0.05f, (loc.y * BgH - (BgH - MapY1)) / my + 0.06f);
                var circ = UIFactory.Img(pinFb, "ci", UIFactory.WhiteSprite(), GameData.TypeColor(loc.type));
                circ.raycastTarget = false;
                var bFb = UIFactory.GhostButton(pinFb, "hit", 0, 0, 1, 1, null);
                var capturedFb = loc;
                bFb.onClick.AddListener(() => OpenCard(capturedFb));
                _pins.Add(pinFb.gameObject);
                _pinLocs.Add(loc);
            }
        }

        // ---------------- info card (hidden until a pin is tapped) ----------------
        void BuildCard(RectTransform parent, float x0, float y0, float x1, float y1)
        {
            _card = UIFactory.Place(parent, "Card", x0, y0, x1, y1);
            _cardImageRt = UIFactory.Place(_card, "infoimg", 0f, 0f, 1f, 1f);
            _cardImage = UIFactory.Img(_cardImageRt, "img", null, Color.white);
            // Stretch, do NOT preserve aspect. The card rect below is already exactly the art's own
            // 4:3 shape, so stretching is a no-op for a clean texture. It also repairs the case where
            // Unity's importer turns the card art into a SQUARE texture: the card PNGs are 2304x1728
            // with Max Size 2048 and NPOT "To Nearest", so Unity stores them as 2048x2048 (content
            // squeezed horizontally). preserveAspect then fit that square into the rect, which made the
            // card look smaller than his design and squashed its text. Filling the 4:3 rect undoes it.
            _cardImage.preserveAspect = false;
            _cardImage.raycastTarget = false;
            _card.gameObject.SetActive(false);
        }

        // ---------------- behavior ----------------
        void Toggle(string type)
        {
            _enabled[type] = !_enabled[type];
            UpdateChecks();
            RefreshPins();
            Debug.Log("[SaveWaterEG] filter " + type + " -> " + (_enabled[type] ? "ticked" : "unticked") + "; pins on the map: " + VisiblePinList());
        }

        void ShowAll()
        {
            foreach (var t in Types) _enabled[t] = true;
            UpdateChecks();
            RefreshPins();
            Debug.Log("[SaveWaterEG] filter show all; pins on the map: " + VisiblePinList());
        }

        void UpdateChecks()
        {
            foreach (var t in Types)
            {
                Image img;
                if (_rowImgs.TryGetValue(t, out img))
                    img.sprite = _enabled[t] ? _rowSel[t] : _rowNormal[t];
            }
        }

        // Shows exactly the pins whose water type is ticked in the filter panel, and hides the rest.
        // Called on every row tap, on the show-all button, and once after the build.
        void RefreshPins()
        {
            for (int i = 0; i < _pins.Count; i++)
            {
                bool on;
                if (!_enabled.TryGetValue(_pinLocs[i].type, out on)) on = true; // unknown type: never hide a pin by accident
                if (_pins[i].activeSelf != on) _pins[i].SetActive(on);
            }
            // the open card belongs to a place: hide it if its water type just got switched off
            if (_cardLoc != null)
            {
                bool on;
                if (_enabled.TryGetValue(_cardLoc.type, out on) && !on) HideCard();
            }
        }

        // Names of the pins on screen right now, printed to the Console on every toggle so a
        // wrong type mapping shows up immediately instead of looking like "the filter does nothing".
        string VisiblePinList()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _pinLocs.Count; i++)
            {
                bool on;
                _enabled.TryGetValue(_pinLocs[i].type, out on);
                if (!on) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(_pinLocs[i].id);
            }
            return sb.Length == 0 ? "(none)" : sb.ToString();
        }

        void OpenCard(Loc loc)
        {
            var infoPath = InfoPath(loc.id);
            var infoTex = infoPath == null ? null : Resources.Load<Texture2D>(infoPath);
            if (infoTex == null) return;
            Debug.Log("[SaveWaterEG] card open: " + loc.id);
            _cardLoc = loc;
            _cardImage.sprite = Sprite.Create(infoTex, new Rect(0, 0, infoTex.width, infoTex.height), new Vector2(0.5f, 0.5f), 100f);
            UIFactory.AddPopIn(_card.gameObject);
            _card.gameObject.SetActive(false);
            _card.gameObject.SetActive(true);
        }

        void HideCard()
        {
            if (_card != null) _card.gameObject.SetActive(false);
        }

        // map location id -> designed info card under Assets/Resources
        static string InfoPath(string id)
        {
            switch (id)
            {
                case "alex": return "Art/informations_tab/informations/Alex_info";
                case "portsaid": return "Art/informations_tab/informations/Bort Said_info";
                case "cairo": return "Art/informations_tab/informations/Cairo_info";
                case "siwa": return "Art/informations_tab/informations/Siwa Oasis_info";
                case "assiut": return "Art/informations_tab/informations/Assiut_info";
                case "sharm": return "Art/informations_tab/informations/Sharm El Shaikh_info";
                case "aswan": return "Art/informations_tab/informations/Aswan_info";
                case "wadynile": return "Art/informations_tab/informations/WadiElneil_info";
                case "nasser": return "Art/informations_tab/informations/Nasser Lake_info";
                case "wagamal": return "Art/informations_tab/informations/Wadi El Gemal Protected Area_info";
                default: return null;
            }
        }

        // Robust pin loader: Texture2D, then Sprite, then any asset in Art/pins whose name matches
        // (ignores case), then his original governorate icon.
        static bool _lastCompact;
        static Sprite LoadPinSprite(string id)
        {
            _lastCompact = true;
            var cTex = Resources.Load<Texture2D>("Art/pins_compact/" + System.IO.Path.GetFileName(PinPath(id)));
            if (cTex != null) return Sprite.Create(cTex, new Rect(0, 0, cTex.width, cTex.height), new Vector2(0.5f, 0.5f), 100f);
            _lastCompact = false;
            string[] paths = { PinPath(id), AltPinPath(id) };
            foreach (var p in paths)
            {
                var tex = Resources.Load<Texture2D>(p);
                if (tex != null) return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                var sp = Resources.Load<Sprite>(p);
                if (sp != null) return sp;
            }
            string want = System.IO.Path.GetFileName(PinPath(id)).ToLowerInvariant();
            foreach (var t in Resources.LoadAll<Texture2D>("Art/pins"))
                if (t.name.ToLowerInvariant() == want)
                    return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            foreach (var sp in Resources.LoadAll<Sprite>("Art/pins"))
                if (sp.name.ToLowerInvariant() == want) return sp;
            // last resort: any pin / governorate icon whose name contains the key (e.g. "alex" finds Alex_icon or alexandria)
            string key = id == "alex" ? "alex" : id == "portsaid" ? "port" : id == "wagamal" ? "gem" : id;
            foreach (var folder in new[] { "Art/pins", "Art/informations_tab/governorate icons" })
                foreach (var t in Resources.LoadAll<Texture2D>(folder))
                {
                    string n = t.name.ToLowerInvariant();
                    if (n.Contains(key) && !n.StartsWith("img")) return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
                }
            return null;
        }

        // fallback: his original governorate icons (same pin art)
        static string AltPinPath(string id)
        {
            const string d = "Art/informations_tab/governorate icons/";
            switch (id)
            {
                case "alex": return d + "Alex_icon";
                case "portsaid": return d + "Port Said_icon";
                case "cairo": return d + "Cairo_icon";
                case "siwa": return d + "Siwa Oasis_icon";
                case "assiut": return d + "Assiut_icon";
                case "sharm": return d + "Sharm El Sheikh_icon";
                case "aswan": return d + "Aswan_icon";
                case "wadynile": return d + "1796259233413";
                case "nasser": return d + "Nasser Lake_icon";
                case "wagamal": return d + "Wadi El Gemal Protected Area_icon";
                default: return d + id;
            }
        }

        // map location id -> pin art under Assets/Resources
        static string PinPath(string id)
        {
            switch (id)
            {
                case "alex": return "Art/pins/alexandria";
                case "assiut": return "Art/pins/asyut";
                case "wadynile": return "Art/pins/wadi_el_nil";
                case "nasser": return "Art/pins/lake_nasser";
                case "wagamal": return "Art/pins/wadi_el_gamal";
                default: return "Art/pins/" + id; // portsaid, cairo, siwa, sharm, aswan
            }
        }
    }

    // Bounces a map pin by MOVING it instead of scaling it.
    // The pin art is a ~1840 px wide texture drawn at ~50 px on screen. Scaling it a
    // little every frame makes the GPU re-sample that texture at a slightly different
    // ratio each frame, so the pin's 1 px white outline and its baked-in soft shadow
    // shimmer: a thin line appears and hops along the pin's edge while it bounces.
    // Moving the rect re-samples nothing, so the outline and shadow stay clean.
    public class PinBob : MonoBehaviour
    {
        public float amp = 0.0025f;   // travel, as a share of the map's height
        public float speed = 2.0f;
        RectTransform _rt;
        Vector2 _home;

        void Start()
        {
            _rt = (RectTransform)transform;
            _home = _rt.anchoredPosition;
        }

        void Update()
        {
            var parent = _rt.parent as RectTransform;
            if (parent == null) return;
            float y = Mathf.Sin(Time.time * speed) * amp * parent.rect.height;
            _rt.anchoredPosition = _home + new Vector2(0f, y);
        }
    }
}
