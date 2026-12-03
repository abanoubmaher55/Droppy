using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Info tab drawn over the designed backdrop Art/informations_tab/information_bg_.
    // The art already carries the header, the filter panel frame, the illustrated map,
    // the compass, the wooden sign, Droppy and his hint bubble - so this controller only
    // adds the interactive parts on top, in the backdrop's own coordinate space:
    //   - 4 real filter rows (art with baked icon + label, green check when selected)
    //   - the "show all" button at the bottom of the filter panel
    //   - 10 tappable pins on the map (pulse + tap opens the info card)
    //   - the location info card on the right (hidden until a pin is tapped)
    //   - the discovery counter under the wooden sign
    public class InfoTabController : MonoBehaviour
    {
        const float BgAspect = 1344f / 756f; // information_bg_ design resolution

        static readonly string[] Types = { "fresh", "salty", "ground", "well", "spring" };

        // pin positions on the backdrop (0..1, y from bottom). No text: names live inside the pin and card images.
        class Loc { public string id, type; public float x, y; public Loc(string i, string t, float px, float py) { id = i; type = t; x = px; y = py; } }
        static readonly Loc[] Locs = {
            new Loc("alex","salty",0.396f,0.723f), new Loc("portsaid","salty",0.535f,0.722f),
            new Loc("cairo","fresh",0.475f,0.635f), new Loc("siwa","spring",0.314f,0.587f),
            new Loc("assiut","ground",0.441f,0.460f), new Loc("sharm","salty",0.622f,0.569f),
            new Loc("aswan","fresh",0.538f,0.334f), new Loc("wadynile","ground",0.353f,0.334f),
            new Loc("nasser","fresh",0.568f,0.196f), new Loc("wagamal","well",0.323f,0.205f) };
        // designed filter row art (Art/informations_tab/filter buttons), aligned with Types
        static readonly string[] FilterArt = { "fresh_water", "salt_water", "ground_water", "wells", "Natural-eyes" };

        readonly Dictionary<string, bool> _enabled = new Dictionary<string, bool>();
        readonly Dictionary<string, Image> _rowImgs = new Dictionary<string, Image>();
        readonly Dictionary<string, Sprite> _rowNormal = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Sprite> _rowSel = new Dictionary<string, Sprite>();
        readonly List<GameObject> _pins = new List<GameObject>();
        readonly List<Loc> _pinLocs = new List<Loc>();
        RectTransform _card, _cardImageRt;
        Image _cardImage;

        void Start()
        {
                        foreach (var t in Types) _enabled[t] = true;
            var root = (RectTransform)transform;

            // stage keeps the backdrop's 16:9 so every overlay stays aligned with the art
            var stage = UIFactory.Root(root, "Stage");
            var fit = stage.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = BgAspect;

            var bgTex = Resources.Load<Texture2D>("Art/informations_tab/information_bg_");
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

            BuildFilters(stage);
            BuildPins(stage);
            BuildCard(stage);
            UpdateChecks();
            RefreshPins();
        }

        // ---------------- left: filter rows on the baked panel ----------------
        void BuildFilters(RectTransform stage)
        {
            for (int i = 0; i < Types.Length; i++)
            {
                string type = Types[i];
                // 4 rows inside the panel's white area (backdrop pixels y 258..538, x 28..282)
                // proportions taken from his reference panel: row pitch 66px, row 254x62px (full panel width), centered in the panel
                float cy = 283f + i * 70f;
                float y1 = 1f - (cy - 35f) / 756f;
                float y0 = 1f - (cy + 35f) / 756f;
                var rowRt = UIFactory.Place(stage, "row_" + type, 155f / 1344f - 131f / 1344f, y0, 155f / 1344f + 131f / 1344f, y1);
                var artBase = "Art/filter_rows/" + FilterArt[i]; // pastel rows (made from his filter art)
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
                    rowImg.preserveAspect = false; // stretch to fill the row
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
            var allRt = UIFactory.Place(stage, "All", 155f / 1344f - 131f / 1344f, 1f - (642f + 28f) / 756f, 155f / 1344f + 131f / 1344f, 1f - (642f - 28f) / 756f);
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

        // ---------------- center: pins on the baked map ----------------
        void BuildPins(RectTransform stage)
        {
            // tapping the map itself (not a pin) closes the info card
            UIFactory.GhostButton(stage, "mapHit", 0.21f, 0f, 0.75f, 1f, HideCard);

            foreach (var loc in Locs)
            {
                float x = Mathf.Clamp01(loc.x), y = Mathf.Clamp01(loc.y);
                var pinSprite = LoadPinSprite(loc.id);
                Debug.Log("[SaveWaterEG] pin " + loc.id + " -> " + (pinSprite == null ? "NOT FOUND" : (_lastCompact ? "pins_compact (new art)" : "OLD pin art (copy pins_compact folder!)")));
                if (pinSprite != null)
                {
                    // labeled pin art; the teardrop tip sits 23.5% up from the bottom of the image
                    float tip = _lastCompact ? 0.4994f : 0.235f;
                    // every pin gets the same height; width follows its art (Wadi El Gamal's label is longer)
                    float fh = _lastCompact ? 0.0700f * BgAspect * (1654f / 1840f) : 0.0700f * BgAspect * 1.5745f;
                    float fw = fh / BgAspect * (pinSprite.rect.width / pinSprite.rect.height);
                    var pin = UIFactory.Place(stage, "pin_" + loc.id,
                        x - fw / 2f, y - tip * fh, x + fw / 2f, y + (1f - tip) * fh);
                    var img = UIFactory.Img(pin, "img", pinSprite, Color.white);
                    img.raycastTarget = false;
                    UIFactory.AddPulse(pin.gameObject, 0.025f, 2.0f); // very subtle motion, just enough to feel alive

                    var b = UIFactory.GhostButton(pin, "hit", 0, 0, 1, 1, null);
                    var captured = loc;
                    b.onClick.AddListener(() => OpenCard(captured));
                    _pins.Add(pin.gameObject);
                    _pinLocs.Add(loc);
                    continue;
                }
                Debug.LogWarning("[SaveWaterEG] pin image NOT found for " + loc.id);
                // fallback: colored dot + name pill
                var pinFb = UIFactory.Place(stage, "pin_" + loc.id, x - 0.05f, y - 0.06f, x + 0.05f, y + 0.06f);
                var circ = UIFactory.Img(pinFb, "ci", UIFactory.WhiteSprite(), GameData.TypeColor(loc.type));
                circ.raycastTarget = false;
                var bFb = UIFactory.GhostButton(pinFb, "hit", 0, 0, 1, 1, null);
                var capturedFb = loc;
                bFb.onClick.AddListener(() => OpenCard(capturedFb));
                _pins.Add(pinFb.gameObject);
                _pinLocs.Add(loc);
            }
        }

        // ---------------- right: info card (hidden until a pin is tapped) ----------------
        void BuildCard(RectTransform stage)
        {
            _card = UIFactory.Place(stage, "Card", 0.748f, 0.47f, 0.986f, 0.79f);
            _cardImageRt = UIFactory.Place(_card, "infoimg", 0f, 0f, 1f, 1f);
            _cardImage = UIFactory.Img(_cardImageRt, "img", null, Color.white);
            _cardImage.preserveAspect = true;
            _cardImage.raycastTarget = false;
            _card.gameObject.SetActive(false);
        }

        // ---------------- behavior ----------------
        void Toggle(string type)
        {
            _enabled[type] = !_enabled[type];
            UpdateChecks();
            RefreshPins();
        }

        void ShowAll()
        {
            foreach (var t in Types) _enabled[t] = true;
            UpdateChecks();
            RefreshPins();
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

        void RefreshPins()
        {
            for (int i = 0; i < _pins.Count; i++)
                _pins[i].SetActive(_enabled[_pinLocs[i].type]);
        }

        void OpenCard(Loc loc)
        {
            var infoPath = InfoPath(loc.id);
            var infoTex = infoPath == null ? null : Resources.Load<Texture2D>(infoPath);
            if (infoTex == null) return;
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
}

