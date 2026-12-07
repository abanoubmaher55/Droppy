using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // One level in the 3D city: a role-specific water fault somewhere on the
    // road grid. The waste counter rises until the player follows the arrows,
    // reaches the fault and picks the correct fix. 25 L wasted = game over.
    public class GameplayController : MonoBehaviour
    {
        [Header("Runtime (auto)")]
        public float waste;
        public bool running;
        public bool over;

        LevelData _level;
        CityResult _city;
        Transform _player;
        CharacterRig _playerRig;
        Vector3 _faultPos;
        float _reachedRadius = 3f;
        FaultVisual _fault;
        ArrowTrail _trail;
        GuideArrow _guide;
        MinimapRig _minimap;
        Droppy3D _droppy;

        // answer sounds: drop Assets/Resources/Audio/correct.* and wrong.* (wav/mp3/ogg)
        public AudioClip correctSfx;
        public AudioClip wrongSfx;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        AudioSource _sfx;

        // HUD
        Text _wasteText;
        Text _titleText;
        Text _wrongWayText;
        RectTransform _overlay;

        // question screen state
        List<ChoiceCard> _cards;
        bool _choiceLocked;
        Text _choiceExpl;

        // wrong-way detection
        Dictionary<RoadNode, int> _distField;
        float _arrowTimer;
        float _wrongWayTimer;
        float _wrongWayCooldown;
        float _badDirectionTime;
        float _prevRemainingDist = -1f;
        Vector3 _prevPlayerPos;
        bool _hasPrevPos;

        // Engineer level 3 roadside water-sprayer encounter
        WaterSprayerNPC _sprayer;
        float _wasteRateMultiplier = 1f;
        RectTransform _interactBtn;
        RectTransform _adviceCloud;
        RectTransform _praiseCloud;
        RectTransform _tipCloud;   // water-saving tip above the sprayer NPC
        float _adviceTimer;
        float _praiseDelay;
        float _praiseTimer;

        void Start()
        {
            int role = Mathf.Max(0, GameManager.I.selectedCharacter);
            var faults = GameData.LoadRoleFaults(role);
            int idx = Mathf.Clamp(GameManager.I.currentLevel, 1, GameData.MaxLevels) - 1;
            _level = idx < faults.Count ? faults[idx] : FallbackLevel(idx);

            _city = CityBuilder.BindOrBuild(20261125);
            BuildCamera();
            BuildPlayer(role);
            BuildFault(idx);
            BuildSprayer(role);
            int npcCount = _city.graph.nodes.Count > 25 ? 42 : 20;
            BuildNpcs(npcCount, 555 + idx);
            BuildHud();
            ShowIntro();
        }

        LevelData FallbackLevel(int i)
        {
            return new LevelData
            {
                level = i + 1,
                title = "المستوى " + (i + 1),
                faultName = "حنفية مكسورة",
                wastePerSecond = 0.5f + i * 0.15f,
                intro = "في عطل بيهدر المياه! روح صلحه بسرعة.",
                choices = new List<FixChoice>
                {
                    new FixChoice { text = "نحط جردل تحتها", correct = false, explanation = "الجردل بيجمع المياه بس مش بيصلح العطل، والمياه لسه بتضيع!" },
                    new FixChoice { text = "نغير الجلدة", correct = true, explanation = "أحسنت! تغيير الجلدة بيوقف التسريب من جذوره. 👏" },
                    new FixChoice { text = "نحط عليها جورنال", correct = false, explanation = "الجورنال بيتبل وبيترمي، وده مش إصلاح أبداً!" },
                }
            };
        }

        // ---------------- world ----------------

        void BuildCamera()
        {
            bool hasSkybox = RenderSettings.skybox != null;
            var cam = UIFactory.EnsureCamera(new Color(0.55f, 0.78f, 0.95f));
            if (hasSkybox) cam.clearFlags = CameraClearFlags.Skybox;
            cam.orthographic = false;
            cam.fieldOfView = 55f;
            cam.transform.position = _city.spawn + new Vector3(0, 3.6f, -5.8f);
            var fc = cam.gameObject.AddComponent<FollowCamera>();
            fc.canOrbit = false;
            fc.followTargetYaw = true;
            fc.pitch = 14f;
            fc.distance = 6.0f;
            fc.focusHeight = 2.0f;
            // target wired after the player exists (BuildPlayer)
            _followCam = fc;
            _mainCam = cam;
        }

        FollowCamera _followCam;
        Camera _mainCam;
        PlayerController3D _pc;

        void BuildPlayer(int role)
        {
            var go = new GameObject("Player");
            // starts in the sky and drops in with Droppy at the level start
            go.transform.position = _city.spawn + Vector3.up * 9f;
            var cc = go.AddComponent<CharacterController>();
            cc.height = CharacterRig.TargetHeight;
            cc.radius = 0.6f;
            cc.center = new Vector3(0, CharacterRig.TargetHeight * 0.5f, 0);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.5f;

            string prefabName = CharacterRig.RolePrefabNames[role % CharacterRig.RolePrefabNames.Length];
            _playerRig = CharacterRig.Create(go.transform, prefabName,
                CharacterRig.RoleColors[role % CharacterRig.RoleColors.Length], true);

            var pc = go.AddComponent<PlayerController3D>();
            pc.bound = _city.bound;
            pc.center = _city.center;
            pc.speed = _city.moveSpeed;
            pc.SetRig(_playerRig);
            _pc = pc;
            _pc.enabled = false; // walks once the intro's start button is pressed
            _player = go.transform;
            if (_followCam != null)
            {
                _followCam.target = _player;
                _followCam.SnapToTarget();
            }

            _droppy = Droppy3D.Create(_player);
            _droppy.transform.position = _player.position + new Vector3(1.4f, 4f, 0.4f);
        }

        void BuildFault(int idx)
        {
            var spots = _city.faultSpots;
            _faultPos = spots[idx % spots.Count];
            _fault = FaultVisual.Create(_faultPos, idx + GameManager.I.selectedCharacter, _city.root);
            _distField = _city.graph.DistancesFrom(_city.graph.Nearest(_faultPos));
            _trail = ArrowTrail.Create(_city.root);
            _guide = GuideArrow.Create(_city.root);
            _guide.player = _player;
            _guide.graph = _city.graph;
            _guide.SetGoal(_faultPos);
        }

        void BuildSprayer(int role)
        {
            // Only Engineer (role 3), level 3
            if (role != 3 || _level == null || _level.level != 3) return;
            var from = _city.graph.Nearest(_city.spawn);
            var to = _city.graph.Nearest(_faultPos);
            var path = _city.graph.Path(from, to);
            if (path == null || path.Count < 2) return;

            int segIdx = Mathf.Clamp(path.Count / 2 - 1, 0, path.Count - 2);
            Vector3 a = path[segIdx].pos;
            Vector3 b = path[segIdx + 1].pos;
            Vector3 segDir = b - a;
            segDir.y = 0f;
            if (segDir.sqrMagnitude < 0.01f) segDir = Vector3.forward;
            segDir.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, segDir).normalized;
            float sideOffset = _city.roadHalfWidth + 1.2f;
            Vector3 pos = Vector3.Lerp(a, b, 0.5f) + right * sideOffset;
            pos.y = _city.sidewalkY;

            // Face toward the street so the spray goes across the edge of the road
            _sprayer = WaterSprayerNPC.Create(pos, -right, _city.root, 303);
        }

        void BuildNpcs(int count, int seed)
        {
            var rng = new System.Random(seed);
            float sidewalkOffset = _city.roadHalfWidth + 1.4f;
            int spawned = 0;
            int maxAttempts = count * 4;
            for (int i = 0; i < maxAttempts && spawned < count; i++)
            {
                var start = _city.graph.nodes[rng.Next(_city.graph.nodes.Count)];
                // don't start an NPC on top of the fault, the player, or the sprayer
                if ((start.pos - _faultPos).sqrMagnitude < 25f) continue;
                if ((start.pos - _city.spawn).sqrMagnitude < 25f) continue;
                if (_sprayer != null && (start.pos - _sprayer.transform.position).sqrMagnitude < 25f) continue;
                NpcWalker.Spawn(_city.graph, start, rng, sidewalkOffset, _city.sidewalkY);
                spawned++;
            }
        }

        // ---------------- HUD ----------------

        void BuildHud()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.EnsureCanvas("GameHud");
            canvas.gameObject.AddComponent<UISoundManager>();

            // answer feedback sounds (optional: the game works fine without them)
            if (correctSfx == null) correctSfx = Resources.Load<AudioClip>("Audio/correct");
            if (wrongSfx == null) wrongSfx = Resources.Load<AudioClip>("Audio/wrong");
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;   // 2D: same level everywhere

            // waste counter (top left)
            var wasteRt = UIFactory.Place(canvas.transform, "Waste", 0.02f, 0.9f, 0.3f, 0.99f);
            UIFactory.Panel(wasteRt, "bg", new Color(0.1f, 0.25f, 0.45f, 0.85f)).GetComponent<Image>().raycastTarget = false;
            _wasteText = UIFactory.Label(wasteRt, "t", "x", 30, Color.white);
            _wasteText.fontStyle = FontStyle.Bold;
            _wasteText.raycastTarget = false;

            // level title (top center)
            var titleRt = UIFactory.Place(canvas.transform, "Title", 0.33f, 0.9f, 0.66f, 0.99f);
            UIFactory.Panel(titleRt, "bg", new Color(0.1f, 0.25f, 0.45f, 0.7f)).GetComponent<Image>().raycastTarget = false;
            _titleText = UIFactory.Label(titleRt, "t", "x", 28, Color.white);
            _titleText.fontStyle = FontStyle.Bold;
            _titleText.raycastTarget = false;

            // back button (top left)
            var menuRt = UIFactory.Place(canvas.transform, "MenuBtn", 0.02f, 0.785f, 0.02f, 0.890f);
            menuRt.pivot = new Vector2(0f, 0.5f);
            var backTex = Resources.Load<Texture2D>("Art/Levels_tab/buttons/btn_back")
                ?? Resources.Load<Texture2D>("Art/characters_tab/btn_back")
                ?? Resources.Load<Texture2D>("Art/informations_tab/buttons/btn_back");
            if (backTex != null)
            {
                var backFit = menuRt.gameObject.AddComponent<AspectRatioFitter>();
                backFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
                backFit.aspectRatio = (float)backTex.width / Mathf.Max(1, backTex.height);
                var backRaw = menuRt.gameObject.AddComponent<RawImage>();
                backRaw.texture = backTex;
                backRaw.color = Color.white;
                backRaw.raycastTarget = true;
                var backBtn = menuRt.gameObject.AddComponent<Button>();
                backBtn.targetGraphic = backRaw;
                backBtn.transition = Selectable.Transition.None;
                backBtn.onClick.AddListener(() => GameManager.I.GoToMenu());
                menuRt.gameObject.AddComponent<MenuButtonFX>().phase = 0.5f;
            }
            else
            {
                menuRt.anchorMax = new Vector2(0.10f, 0.89f);
                UIFactory.MakeButton(menuRt, "b", "رجوع", 22, new Color(0.1f, 0.55f, 0.95f), Color.white, () => GameManager.I.GoToMenu());
            }

            // minimap (top right): live render of the city, player + fault as dots
            var mini = UIFactory.Place(canvas.transform, "Minimap", 0.78f, 0.74f, 0.985f, 0.99f);
            var miniBg = UIFactory.Panel(mini, "bg", new Color(0.85f, 0.93f, 1f, 0.9f));
            miniBg.GetComponent<Image>().raycastTarget = false;
            var frame = miniBg.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(0.1f, 0.35f, 0.6f);
            var mmLabel = UIFactory.Place(mini, "l", 0, 0.85f, 1, 1f);
            var mmTxt = UIFactory.Label(mmLabel, "t", "الخريطة", 18, new Color(0.1f, 0.35f, 0.6f));
            mmTxt.raycastTarget = false;
            var rawRt = UIFactory.Place(mini, "view", 0.02f, 0.02f, 0.98f, 0.84f);
            var raw = rawRt.gameObject.AddComponent<RawImage>();
            raw.color = Color.white;
            _minimap = MinimapRig.Create(raw, _mainCam, _city.graph, _city.bound + 12f, _city.center);
            _minimap.target = _player;
            _minimap.SetFault(_faultPos);

            // Droppy wrong-way speech cloud (tracks above Droppy3D in screen space, hidden)
            _warnPanel = MakeSpeechCloud(canvas.transform, "WarnCloud",
                "أنت ماشي عكس الاتجاه!\nامشي ورا الأسهم",
                new Color(0.82f, 0.14f, 0.08f), Color.white, out _wrongWayText);

            // Engineer advice cloud (tracks above player head after interacting with sprayer)
            _adviceCloud = MakeSpeechCloud(canvas.transform, "AdviceCloud",
                "وفر المياه!\nرش الشارع بيهدر مياه كتير!",
                new Color(0.06f, 0.42f, 0.72f), new Color(0.96f, 0.99f, 1f), out _);

            // Droppy praise cloud (tracks above Droppy3D after advising sprayer)
            _praiseCloud = MakeSpeechCloud(canvas.transform, "PraiseCloud",
                "عاش! وفرت 3 لترات\nومعدل الهدر قل 30%!",
                new Color(0.06f, 0.56f, 0.24f), new Color(0.95f, 1f, 0.96f), out _);

            // Water-saving tip cloud above the sprayer NPC, shown when the player gets close
            if (_sprayer != null)
                _tipCloud = MakeTipCloud(canvas.transform,
                    "نصيحة: الخرطوم بيهدر مياه كتير!\nاقرب منها واضغط تفاعل");

            // joystick (bottom-left)
            JoystickUI.Create(canvas.transform);

            // speed hold button (bottom-right)
            SpeedHoldButton.Create(canvas.transform);

            // interact button above speed button (Engineer level 3 roadside sprayer)
            _interactBtn = UIFactory.Place(canvas.transform, "InteractBtn", 0.80f, 0.295f, 0.975f, 0.405f);
            var intFace = _interactBtn.gameObject.AddComponent<Image>();
            intFace.sprite = UIFactory.GlossyButtonSprite(new Color(0.11f, 0.74f, 0.34f));
            intFace.type = Image.Type.Simple;
            intFace.color = Color.white;
            var intBtn = _interactBtn.gameObject.AddComponent<Button>();
            intBtn.targetGraphic = intFace;
            intBtn.transition = Selectable.Transition.None;
            intBtn.onClick.AddListener(OnInteractSprayer);
            var intLbl = UIFactory.Label(_interactBtn, "t", "تفاعل", 30, Color.white, TextAnchor.MiddleCenter);
            intLbl.fontStyle = FontStyle.Bold;
            intLbl.resizeTextForBestFit = true;
            intLbl.resizeTextMinSize = 18;
            intLbl.resizeTextMaxSize = 30;
            intLbl.raycastTarget = false;
            _interactBtn.gameObject.AddComponent<ButtonHover>().hoverScale = 1.08f;
            _interactBtn.gameObject.SetActive(false);

            var ov = UIFactory.Root(canvas.transform, "Overlay");
            _overlay = ov;
            ov.gameObject.SetActive(false);
        }

        RectTransform _warnPanel;

        // ---------------- overlays ----------------

        // Shows a screen on top of a blurred snapshot of the live scene. If the capture
        // fails the scene simply stays visible behind the card.
        System.Collections.IEnumerator ShowScreen(System.Action build)
        {
            ClearOverlay();

            var blurRt = UIFactory.Root(_overlay, "blur");
            var raw = blurRt.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.enabled = false;                       // not part of its own snapshot

            yield return null;                         // one frame with no card at all
            yield return new WaitForEndOfFrame();

            var tex = SceneBlurBackdrop.Grab(56);
            if (tex != null)
            {
                raw.texture = tex;
                raw.color = Color.white;
                raw.enabled = true;

                var washRt = UIFactory.Root(_overlay, "wash");
                var wash = washRt.gameObject.AddComponent<Image>();
                wash.sprite = UIFactory.WhiteSprite();
                wash.color = new Color(1f, 1f, 1f, 0.16f);   // gentle lift, keeps text comfortable
                wash.raycastTarget = false;
            }

            build();
        }

        void ShowIntro()
        {
            running = false;
            StartCoroutine(ShowScreen(BuildIntroCard));
        }

        void BuildIntroCard()
        {
            var card = UIFactory.Place(_overlay, "card", 0.20f, 0.20f, 0.80f, 0.82f);
            var introBg = card.gameObject.AddComponent<Image>();
            introBg.sprite = UIFactory.RoundedSprite(44);
            introBg.type = Image.Type.Sliced;
            introBg.color = new Color(1f, 1f, 1f, 0.97f);

            string badgeText = "";
            string headline = _level.title;
            int colon = _level.title.IndexOf(':');
            if (colon > 0)
            {
                badgeText = _level.title.Substring(0, colon).Trim();
                headline = _level.title.Substring(colon + 1).Trim();
            }

            if (badgeText.Length > 0)
            {
                var bdRt = UIFactory.Place(card, "badge", 0.355f, 0.860f, 0.645f, 0.940f);
                var bdImg = bdRt.gameObject.AddComponent<Image>();
                bdImg.sprite = UIFactory.RoundedSprite(28);
                bdImg.type = Image.Type.Sliced;
                bdImg.color = new Color(0.88f, 0.94f, 1f, 1f);
                bdImg.raycastTarget = false;

                var bdDropRt = UIFactory.Place(bdRt, "d", 0.800f, 0.18f, 0.890f, 0.82f);
                var bdDrop = bdDropRt.gameObject.AddComponent<Image>();
                bdDrop.sprite = UIFactory.DropSprite(128);
                bdDrop.preserveAspect = true;
                bdDrop.color = new Color(0.13f, 0.55f, 0.92f);
                bdDrop.raycastTarget = false;

                var bdTx = UIFactory.Label(bdRt, "x", badgeText, 26, new Color(0.08f, 0.42f, 0.72f));
                bdTx.fontStyle = FontStyle.Bold;
                bdTx.rectTransform.anchorMin = new Vector2(0.05f, 0.05f);
                bdTx.rectTransform.anchorMax = new Vector2(0.82f, 0.95f);
                bdTx.rectTransform.offsetMin = Vector2.zero;
                bdTx.rectTransform.offsetMax = Vector2.zero;
                bdTx.resizeTextForBestFit = true; bdTx.resizeTextMinSize = 18; bdTx.resizeTextMaxSize = 26;
            }

            var tRt = UIFactory.Place(card, "t", 0.05f, 0.712f, 0.95f, 0.840f);
            var t = UIFactory.Label(tRt, "x", headline, 44, new Color(0.06f, 0.28f, 0.54f));
            t.fontStyle = FontStyle.Bold;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 44;

            var lineRt = UIFactory.Place(card, "line", 0.09f, 0.690f, 0.91f, 0.698f);
            var line = lineRt.gameObject.AddComponent<Image>();
            line.sprite = UIFactory.WhiteSprite();
            line.color = new Color(0.60f, 0.77f, 0.90f, 0.9f);
            line.raycastTarget = false;

            var bRt = UIFactory.Place(card, "b", 0.08f, 0.552f, 0.92f, 0.672f);
            var b = UIFactory.Label(bRt, "x", StripEmoji(_level.intro), 28, new Color(0.16f, 0.26f, 0.42f));
            b.resizeTextForBestFit = true; b.resizeTextMinSize = 18; b.resizeTextMaxSize = 28;

            var pRt = UIFactory.Place(card, "p", 0.235f, 0.462f, 0.765f, 0.538f);
            var pImg = pRt.gameObject.AddComponent<Image>();
            pImg.sprite = UIFactory.RoundedSprite(26);
            pImg.type = Image.Type.Sliced;
            pImg.color = new Color(0.90f, 0.95f, 1f, 1f);
            pImg.raycastTarget = false;

            var pdRt = UIFactory.Place(pRt, "d", 0.800f, 0.18f, 0.890f, 0.82f);
            var pdImg = pdRt.gameObject.AddComponent<Image>();
            pdImg.sprite = UIFactory.DropSprite(128);
            pdImg.preserveAspect = true;
            pdImg.color = new Color(0.13f, 0.55f, 0.92f);
            pdImg.raycastTarget = false;

            var pl = UIFactory.Label(pRt, "x", "شخصيتك: " + GameManager.CharacterNames[Mathf.Max(0, GameManager.I.selectedCharacter)], 26, new Color(0.08f, 0.38f, 0.62f));
            pl.fontStyle = FontStyle.Bold;
            pl.rectTransform.anchorMin = new Vector2(0.05f, 0.05f);
            pl.rectTransform.anchorMax = new Vector2(0.82f, 0.95f);
            pl.rectTransform.offsetMin = Vector2.zero;
            pl.rectTransform.offsetMax = Vector2.zero;
            pl.resizeTextForBestFit = true; pl.resizeTextMinSize = 16; pl.resizeTextMaxSize = 26;

            var hRt = UIFactory.Place(card, "h", 0.08f, 0.404f, 0.92f, 0.448f);
            var hl = UIFactory.Label(hRt, "x", "اتبع الأسهم الصفرا على الطريق لحد العطل!", 24, new Color(0.40f, 0.48f, 0.60f));
            hl.resizeTextForBestFit = true; hl.resizeTextMinSize = 15; hl.resizeTextMaxSize = 24;

            MakeResultButton(card, "start", "ابدأ!", new Color(0.13f, 0.78f, 0.34f), 0, 0.430f, 0.570f, () =>
            {
                _overlay.gameObject.SetActive(false);
                if (_pc != null) _pc.enabled = true;
                running = true;
            }, 0.050f, 0.291f, 32);
            UISoundManager.HookAllStatic();
        }

        void HideHudPopups()
        {
            _wrongWayTimer = 0f;
            _adviceTimer = 0f;
            _praiseDelay = 0f;
            _praiseTimer = 0f;
            if (_warnPanel != null) _warnPanel.gameObject.SetActive(false);
            if (_adviceCloud != null) _adviceCloud.gameObject.SetActive(false);
            if (_praiseCloud != null) _praiseCloud.gameObject.SetActive(false);
            if (_interactBtn != null) _interactBtn.gameObject.SetActive(false);
        }

        void ShowChoices()
        {
            running = false; // freeze waste while deciding (kid-friendly)
            HideHudPopups();
            if (_pc != null) _pc.enabled = false;
            if (_followCam != null) _followCam.canOrbit = false;
            _overlay.gameObject.SetActive(true);
            ClearOverlay();

            _choiceLocked = false;
            _cards = new List<ChoiceCard>();

            // rounded near-white frame, floating over the game scene (no painted background, no dark veil)
            var card = UIFactory.Place(_overlay, "card", 0.06f, 0.05f, 0.94f, 0.95f);
            var cardBg = card.gameObject.AddComponent<Image>();
            cardBg.sprite = UIFactory.RoundedSprite(52);
            cardBg.type = Image.Type.Sliced;
            cardBg.color = new Color(1f, 1f, 1f, 0.97f);

            // title: وصلت! العطل: ...
            var tRt = UIFactory.Place(card, "t", 0.04f, 0.885f, 0.96f, 0.975f);
            var t = UIFactory.Label(tRt, "x", "وصلت! العطل: " + _level.faultName, 60, new Color(0.88f, 0.26f, 0.05f));
            t.fontStyle = FontStyle.Bold;

            // question line over the pictures
            var qRt = UIFactory.Place(card, "q", 0.04f, 0.80f, 0.96f, 0.885f);
            string q = string.IsNullOrEmpty(_level.question) ? "إزاي تصلحه؟ دوس على الصورة الصح:" : _level.question;
            var ql = UIFactory.Label(qRt, "x", q, 40, new Color(0.12f, 0.22f, 0.38f));
            ql.fontStyle = FontStyle.Bold;

            // hero picture of the fault
            var heroSprite = GameData.LoadSprite(_level.faultImage);
            if (heroSprite != null)
            {
                var hRt = UIFactory.Place(card, "hero", 0.31f, 0.50f, 0.69f, 0.80f);
                var hImg = UIFactory.Img(hRt, "x", heroSprite, Color.white);
                hImg.color = Color.white;
                hImg.raycastTarget = false;
                UIFactory.AddPopIn(hRt.gameObject);
            }

            // explanation strip under the pictures
            var explRt = UIFactory.Place(card, "expl", 0.03f, 0.008f, 0.97f, 0.125f);
            _choiceExpl = UIFactory.Label(explRt, "x", "", 32, new Color(0.8f, 0.15f, 0.15f), TextAnchor.MiddleCenter);
            _choiceExpl.fontStyle = FontStyle.Bold;
            _choiceExpl.resizeTextForBestFit = true;
            _choiceExpl.resizeTextMinSize = 20;
            _choiceExpl.resizeTextMaxSize = 32;

            // shuffle so the right answer is not always in the same slot
            var shuffled = new List<FixChoice>(_level.choices);
            for (int i = 0; i < shuffled.Count; i++)
            {
                int j = Random.Range(i, shuffled.Count);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }

            for (int i = 0; i < shuffled.Count; i++)
                _cards.Add(BuildChoiceCard(card, shuffled[i]));

            LayoutChoiceCards();
        }

        ChoiceCard BuildChoiceCard(RectTransform parent, FixChoice choice)
        {
            var c = new ChoiceCard();
            c.choice = choice;

            var rt = UIFactory.Sub(parent, "c", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            c.root = rt;

            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = UIFactory.RoundedSprite(30);
            bg.color = new Color(0.94f, 0.97f, 1f, 1f);
            bg.type = Image.Type.Sliced;

            var borderRt = UIFactory.Place(rt, "border", 0f, 0f, 1f, 1f);
            var borderImg = borderRt.gameObject.AddComponent<Image>();
            borderImg.sprite = UIFactory.RoundedBorderSprite(30, 3);
            borderImg.type = Image.Type.Sliced;
            borderImg.color = new Color(0.44f, 0.66f, 0.92f, 1f);
            borderImg.raycastTarget = false;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;   // no tint multiply on hover/press/disable
            c.button = btn;

            // keep the card fully opaque: no inherited fade from a parent group
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;

            var sp = GameData.LoadSprite(choice.image);
            float capBottom = 0.02f;
            float capTop = 0.30f;
            if (sp != null)
            {
                // white picture area with the cartoon inside it
                var artRt = UIFactory.Place(rt, "art", 0.05f, 0.30f, 0.95f, 0.96f);
                var art = artRt.gameObject.AddComponent<Image>();
                art.sprite = UIFactory.RoundedSprite(16);
                art.type = Image.Type.Sliced;
                art.color = Color.white;
                art.raycastTarget = false;

                var picRt = UIFactory.Place(artRt, "pic", 0.02f, 0.02f, 0.98f, 0.98f);
                var pic = picRt.gameObject.AddComponent<Image>();
                pic.sprite = sp;
                pic.color = Color.white;                 // never tinted
                pic.preserveAspect = true;
                pic.raycastTarget = false;
                pic.useSpriteMesh = false;
            }
            else
            {
                // no picture: caption fills the card (old text-only data still works)
                capBottom = 0.05f;
                capTop = 0.95f;
            }

            var capRt = UIFactory.Place(rt, "cap", 0.06f, capBottom, 0.94f, capTop);
            var cap = UIFactory.Label(capRt, "x", StripEmoji(choice.text), sp != null ? 32 : 36, new Color(0.08f, 0.16f, 0.3f));
            cap.fontStyle = FontStyle.Bold;
            cap.color = new Color(0.08f, 0.16f, 0.3f, 1f);   // solid, full alpha
            cap.raycastTarget = false;
            cap.resizeTextForBestFit = true;
            cap.resizeTextMinSize = 18;
            cap.resizeTextMaxSize = sp != null ? 32 : 36;

            // glow overlay: green when right, red when wrong
            var glowRt = UIFactory.Place(rt, "glow", 0f, 0f, 1f, 1f);
            var glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = UIFactory.RoundedSprite(30);
            glowImg.type = Image.Type.Sliced;
            glowImg.color = new Color(1f, 1f, 1f, 0f);
            glowImg.raycastTarget = false;
            glowRt.SetAsLastSibling(); // draw the flash over the picture, not under it
            glowRt.gameObject.SetActive(false);

            // rounded border that lights up green/red, following the card's corners
            var ring = new Image[1];
            var gbRt = UIFactory.Place(rt, "glowBorder", 0f, 0f, 1f, 1f);
            var gb = gbRt.gameObject.AddComponent<Image>();
            gb.sprite = UIFactory.RoundedBorderSprite(30, 7);
            gb.type = Image.Type.Sliced;
            gb.color = new Color(1f, 1f, 1f, 0f);
            gb.raycastTarget = false;
            gbRt.gameObject.SetActive(false);
            ring[0] = gb;

            var fx = rt.gameObject.AddComponent<ChoiceCardFX>();
            fx.glow = glowImg;
            fx.cardBg = bg;
            fx.ring = ring;
            c.fx = fx;

            btn.onClick.AddListener(() => OnChoicePicked(c));
            return c;
        }

        void PlayAnswerSound(bool correct)
        {
            var clip = correct ? correctSfx : wrongSfx;
            if (clip == null || _sfx == null) return;
            _sfx.Stop();                       // never overlap two feedback sounds
            _sfx.PlayOneShot(clip, Mathf.Clamp01(sfxVolume));
        }

        // The bundled Arabic font has no emoji glyphs, so drop anything outside the
        // Arabic/Latin range before it turns into an empty box on screen.
        static string StripEmoji(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (char.IsSurrogate(ch)) continue;
                if (ch == '\uFE0F' || ch == '\u200D' || ch == '\u20E3') continue;
                if (ch >= '\u2190' && ch <= '\u21FF') continue;
                if (ch >= '\u2600' && ch <= '\u27BF') continue;
                if (ch >= '\u2B00' && ch <= '\u2BFF') continue;
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        Image MakeGlowRing(Transform parent, string name, float xMin, float yMin, float xMax, float yMax)
        {
            var rt = UIFactory.Place(parent, name, xMin, yMin, xMax, yMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UIFactory.WhiteSprite();
            img.color = new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            rt.gameObject.SetActive(false);
            return img;
        }

        void LayoutChoiceCards()
        {
            if (_cards == null || _cards.Count == 0) return;
            int n = _cards.Count;
            float w = n >= 3 ? 0.28f : 0.32f;
            float gap = n >= 3 ? 0.02f : 0.04f;
            float total = n * w + (n - 1) * gap;
            float x0 = (1f - total) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * (w + gap);
                var rt = _cards[i].root;
                rt.anchorMin = new Vector2(x, 0.155f);
                rt.anchorMax = new Vector2(x + w, 0.495f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        void OnChoicePicked(ChoiceCard c)
        {
            if (_choiceLocked) return;
            _choiceLocked = true;
            if (c.button != null) c.button.interactable = false;

            var glowColor = c.choice.correct ? new Color(0.15f, 0.95f, 0.35f) : new Color(1f, 0.18f, 0.18f);
            if (_choiceExpl != null)
            {
                if (c.choice.correct)
                {
                    _choiceExpl.color = new Color(0.05f, 0.55f, 0.2f);
                    ArabicText.Set(_choiceExpl, StripEmoji(c.choice.explanation));
                }
                else
                {
                    _choiceExpl.color = new Color(0.8f, 0.15f, 0.15f);
                    ArabicText.Set(_choiceExpl, StripEmoji(c.choice.explanation) + "\nجرّب اختيار تاني!");
                }
            }

            PlayAnswerSound(c.choice.correct);

            if (c.fx == null) { AfterGlow(c); return; }
            c.fx.Play(glowColor, () => AfterGlow(c));
        }

        void AfterGlow(ChoiceCard c)
        {
            if (c.choice.correct) { Win(c.choice); return; }

            // wrong answer: the card disappears and the other two choices stay
            if (_cards != null) _cards.Remove(c);
            if (c.root != null) Destroy(c.root.gameObject);
            LayoutChoiceCards();
            _choiceLocked = false;
        }

        void ClearOverlay()
        {
            foreach (Transform c in _overlay)
            {
                if (c == null) continue;
                c.gameObject.SetActive(false);   // hide now, destroy at end of frame: no ghost leftovers
                Destroy(c.gameObject);
            }
            _overlay.gameObject.SetActive(true);
        }

        Button MakeResultButton(Transform parent, string name, string label, Color color, int iconKind,
            float x0, float x1, UnityEngine.Events.UnityAction onClick, float y0 = 0.10f, float y1 = 0.36f,
            int labelSize = 32, bool compact = false)
        {
            var rt = UIFactory.Place(parent, name, x0, y0, x1, y1);

            var faceRt = UIFactory.Place(rt, "face", 0f, 0f, 1f, 1f);
            var face = faceRt.gameObject.AddComponent<Image>();
            face.sprite = UIFactory.GlossyButtonSprite(color);
            face.type = Image.Type.Simple;
            face.color = Color.white;

            var btn = faceRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);

            var icRt = UIFactory.Place(faceRt, "icon", 0.24f, 0.44f, 0.76f, 0.92f);
            var ic = icRt.gameObject.AddComponent<Image>();
            ic.sprite = UIFactory.IconSprite(iconKind);
            ic.preserveAspect = true;
            ic.color = Color.white;
            ic.raycastTarget = false;

            var lab = UIFactory.Label(faceRt, "l", label, labelSize, Color.white, TextAnchor.MiddleCenter);
            var labRt = lab.rectTransform;
            labRt.anchorMin = new Vector2(0.10f, 0.08f);
            labRt.anchorMax = new Vector2(0.90f, 0.43f);
            labRt.offsetMin = Vector2.zero;
            labRt.offsetMax = Vector2.zero;
            lab.fontStyle = FontStyle.Bold;
            lab.resizeTextForBestFit = true;
            lab.resizeTextMinSize = 14;
            lab.resizeTextMaxSize = labelSize;


            var hover = rt.gameObject.AddComponent<ButtonHover>();
            hover.hoverScale = 1.10f;
            return btn;
        }

        void Win(FixChoice correct)
        {
            over = true;
            if (_pc != null) _pc.enabled = false;
            if (_followCam != null) _followCam.canOrbit = false;
            int earned = waste < 8f ? 3 : waste < 16f ? 2 : 1;
            GameManager.I.CompleteLevel(_level.level, earned);
            if (_fault != null) _fault.SetFixed();
            if (_trail != null) _trail.ClearTrail();
            if (_guide != null) _guide.Hide();
            if (_minimap != null) _minimap.ClearFault();

            StartCoroutine(ShowScreen(() => BuildWinCard(correct, earned)));
        }

        void BuildWinCard(FixChoice correct, int earned)
        {
            var card = UIFactory.Place(_overlay, "card", 0.16f, 0.10f, 0.84f, 0.92f);
            var cardBg = card.gameObject.AddComponent<Image>();
            cardBg.sprite = UIFactory.RoundedSprite(44);
            cardBg.type = Image.Type.Sliced;
            cardBg.color = new Color(1f, 1f, 1f, 0.97f);

            var tRt = UIFactory.Place(card, "t", 0.05f, 0.885f, 0.95f, 0.965f);
            var t = UIFactory.Label(tRt, "x", "برافو! صلحت العطل!", 50, new Color(0.09f, 0.56f, 0.24f));
            t.fontStyle = FontStyle.Bold;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 26; t.resizeTextMaxSize = 50;

            var lineRt = UIFactory.Place(card, "line", 0.13f, 0.868f, 0.87f, 0.876f);
            var line = lineRt.gameObject.AddComponent<Image>();
            line.sprite = UIFactory.WhiteSprite();
            line.color = new Color(0.70f, 0.85f, 0.76f, 0.9f);
            line.raycastTarget = false;

            var starRow = UIFactory.Place(card, "stars", 0.23f, 0.690f, 0.77f, 0.855f);
            for (int i = 0; i < 3; i++)
            {
                var sr = UIFactory.Place(starRow, "s" + i, i / 3f + 0.03f, 0.05f, (i + 1) / 3f - 0.03f, 0.95f);
                var si = sr.gameObject.AddComponent<Image>();
                si.sprite = UIFactory.StarSprite(128);
                si.preserveAspect = true;
                si.raycastTarget = false;
                si.color = i < earned ? new Color(1f, 0.77f, 0.08f) : new Color(0.85f, 0.88f, 0.92f);
            }

            var wChipRt = UIFactory.Place(card, "wchip", 0.19f, 0.585f, 0.81f, 0.665f);
            var wChip = wChipRt.gameObject.AddComponent<Image>();
            wChip.sprite = UIFactory.RoundedSprite(24);
            wChip.type = Image.Type.Sliced;
            wChip.color = new Color(0.91f, 0.95f, 1f, 1f);
            wChip.raycastTarget = false;
            var wl = UIFactory.Label(wChipRt, "x", "المياه المهدورة: " + waste.ToString("0.0") + " لتر", 30, new Color(0.14f, 0.30f, 0.50f));
            wl.fontStyle = FontStyle.Bold;
            wl.resizeTextForBestFit = true; wl.resizeTextMinSize = 18; wl.resizeTextMaxSize = 30;

            var eRt = UIFactory.Place(card, "e", 0.07f, 0.475f, 0.93f, 0.565f);
            var el = UIFactory.Label(eRt, "x", StripEmoji(correct.explanation), 27, new Color(0.20f, 0.30f, 0.45f));
            el.resizeTextForBestFit = true; el.resizeTextMinSize = 17; el.resizeTextMaxSize = 27;

            bool last = _level.level >= GameData.MaxLevels;
            if (last)
            {
                var totRt = UIFactory.Place(card, "tot", 0.07f, 0.435f, 0.93f, 0.470f);
                var tl = UIFactory.Label(totRt, "x", "خلصت كل مستويات " + GameManager.CharacterNames[Mathf.Max(0, GameManager.I.selectedCharacter)] + "! مجموع نجومك: " + GameManager.I.TotalStars(), 24, new Color(0.60f, 0.38f, 0.05f));
                tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 15; tl.resizeTextMaxSize = 24;
            }

            MakeResultButton(card, "n", last ? "من الأول" : "المستوى التالي", new Color(0.13f, 0.78f, 0.34f), 0, 0.125f, 0.325f, () =>
            {
                if (last) { GameManager.I.currentLevel = 1; GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"); }
                else GameManager.I.NextLevelOrMenu();
            }, 0.040f, 0.335f, 34);
            MakeResultButton(card, "m", "القائمة", new Color(0.10f, 0.47f, 1.00f), 1, 0.400f, 0.600f, () => GameManager.I.GoToMenu(), 0.040f, 0.335f, 34);
            MakeResultButton(card, "r", "إعادة", new Color(0.66f, 0.28f, 0.98f), 2, 0.675f, 0.875f, () => GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"), 0.040f, 0.335f, 34);
            UISoundManager.HookAllStatic();
        }

        void GameOver()
        {
            over = true;
            running = false;
            HideHudPopups();
            if (_pc != null) _pc.enabled = false;
            if (_followCam != null) _followCam.canOrbit = false;
            if (_trail != null) _trail.ClearTrail();
            if (_guide != null) _guide.Hide();
            StartCoroutine(ShowScreen(BuildGameOverCard));
        }

        void BuildGameOverCard()
        {
            var card = UIFactory.Place(_overlay, "card", 0.20f, 0.22f, 0.80f, 0.80f);
            var cardBg = card.gameObject.AddComponent<Image>();
            cardBg.sprite = UIFactory.RoundedSprite(44);
            cardBg.type = Image.Type.Sliced;
            cardBg.color = new Color(1f, 1f, 1f, 0.97f);

            var tRt = UIFactory.Place(card, "t", 0.05f, 0.800f, 0.95f, 0.950f);
            var t = UIFactory.Label(tRt, "x", "انتهت اللعبة!", 48, new Color(0.85f, 0.22f, 0.15f));
            t.fontStyle = FontStyle.Bold;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 26; t.resizeTextMaxSize = 48;

            var bRt = UIFactory.Place(card, "b", 0.07f, 0.520f, 0.93f, 0.760f);
            var bl = UIFactory.Label(bRt, "x", "وصل هدر المياه 25 لتر قبل ما تصلح العطل.\nالمرة الجاية اتبع الأسهم أسرع!", 28, new Color(0.2f, 0.3f, 0.45f));
            bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 18; bl.resizeTextMaxSize = 28;

            MakeResultButton(card, "r", "حاول تاني", new Color(0.13f, 0.78f, 0.34f), 2, 0.180f, 0.340f, () => GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"), 0.050f, 0.344f, 34);
            MakeResultButton(card, "m", "القائمة", new Color(0.10f, 0.47f, 1.00f), 1, 0.660f, 0.820f, () => GameManager.I.GoToMenu(), 0.050f, 0.344f, 34);
            UISoundManager.HookAllStatic();
        }

        // ---------------- main loop ----------------

        void Update()
        {
            if (_level == null) return;

            if (running && !over && _player != null)
            {
                waste += _level.wastePerSecond * _city.wasteScale * _wasteRateMultiplier * Time.deltaTime;
                if (waste >= GameData.WasteLimit) { waste = GameData.WasteLimit; GameOver(); }

                _arrowTimer -= Time.deltaTime;
                if (_arrowTimer <= 0f) { _arrowTimer = 0.5f; RefreshArrows(); CheckWrongWay(); }

                if (_sprayer != null && !_sprayer.interacted && _interactBtn != null)
                {
                    Vector3 d = _player.position - _sprayer.transform.position;
                    d.y = 0f;
                    float dist = d.magnitude;
                    bool near = _interactBtn.gameObject.activeSelf ? dist <= 6.2f : dist <= 5.5f;
                    if (_interactBtn.gameObject.activeSelf != near)
                        _interactBtn.gameObject.SetActive(near);
                    // tip cloud: shows as soon as the player gets close, before the interact button range
                    bool nearTip = dist <= 9f;
                    if (_tipCloud != null && _tipCloud.gameObject.activeSelf != nearTip)
                        _tipCloud.gameObject.SetActive(nearTip);
                    if (nearTip) TrackCloud(_tipCloud, _sprayer.transform, 2.35f, 0.5f, 0.62f);

                    if (near && Input.GetKeyDown(KeyCode.E))
                        OnInteractSprayer();
                }

                Vector3 flat = _player.position - _faultPos; flat.y = 0;
                if (flat.magnitude <= _reachedRadius)
                    ShowChoices();
            }

            if (_wasteText != null)
            {
                ArabicText.Set(_wasteText, "🚰 الهدر: " + waste.ToString("0.0") + " / 25 لتر");
                _wasteText.color = waste > 18f ? new Color(1f, 0.4f, 0.3f) : Color.white;
            }
            if (_titleText != null)
                ArabicText.Set(_titleText, _level.title + "  |  " + GameManager.CharacterNames[Mathf.Max(0, GameManager.I.selectedCharacter)]);

            // wrong-way message visibility & cloud tracking above Droppy3D
            if (_wrongWayTimer > 0f)
            {
                _wrongWayTimer -= Time.deltaTime;
                if (_wrongWayTimer <= 0f)
                {
                    if (_warnPanel != null) _warnPanel.gameObject.SetActive(false);
                }
                else
                {
                    UpdateWarnCloudPos();
                }
            }

            // Engineer advice cloud above player
            if (_adviceTimer > 0f)
            {
                _adviceTimer -= Time.deltaTime;
                if (_adviceTimer <= 0f)
                {
                    if (_adviceCloud != null) _adviceCloud.gameObject.SetActive(false);
                }
                else
                {
                    TrackCloud(_adviceCloud, _player, 2.85f, 0.45f, 0.56f);
                }
            }

            // Delayed Droppy praise cloud after Engineer advises sprayer
            if (_praiseDelay > 0f)
            {
                _praiseDelay -= Time.deltaTime;
                if (_praiseDelay <= 0f)
                {
                    if (_praiseCloud != null)
                    {
                        _praiseCloud.gameObject.SetActive(true);
                        TrackCloud(_praiseCloud, _droppy != null ? _droppy.transform : null, 1.15f, 0.62f, 0.56f);
                    }
                    if (_droppy != null) _droppy.AlertWrongWay(_praiseTimer);
                }
            }
            else if (_praiseTimer > 0f)
            {
                _praiseTimer -= Time.deltaTime;
                if (_praiseTimer <= 0f)
                {
                    if (_praiseCloud != null) _praiseCloud.gameObject.SetActive(false);
                }
                else
                {
                    TrackCloud(_praiseCloud, _droppy != null ? _droppy.transform : null, 1.15f, 0.62f, 0.56f);
                }
            }
        }

        void RefreshArrows()
        {
            if (_trail == null || _player == null) return;
            var from = _city.graph.Nearest(_player.position);
            var to = _city.graph.Nearest(_faultPos);
            var path = _city.graph.Path(from, to);
            if (path == null) { _trail.ClearTrail(); return; }
            var pts = new List<Vector3>();
            pts.Add(path[0].pos);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1].pos;
                Vector3 b = path[i].pos;
                float dist = Vector3.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.RoundToInt(dist / 22f));
                for (int s = 1; s <= steps; s++)
                    pts.Add(Vector3.Lerp(a, b, (float)s / steps));
            }
            _trail.SetPath(pts);
        }

        void CheckWrongWay()
        {
            if (_player == null) return;
            if (_wrongWayCooldown > 0f) _wrongWayCooldown = Mathf.Max(0f, _wrongWayCooldown - 0.5f);

            if (!_hasPrevPos)
            {
                _prevPlayerPos = _player.position;
                _prevRemainingDist = EstimateRemainingDist(_player.position, out _, out _);
                _hasPrevPos = true;
                return;
            }

            Vector3 move = _player.position - _prevPlayerPos;
            move.y = 0f;
            _prevPlayerPos = _player.position;

            bool moving = move.magnitude > 0.4f && (JoystickUI.Direction.sqrMagnitude > 0.04f
                || Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.2f
                || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.2f);
            if (!moving)
            {
                _badDirectionTime = Mathf.Max(0f, _badDirectionTime - 0.25f);
                return;
            }

            float currRemaining = EstimateRemainingDist(_player.position, out float distToRoad, out bool onWrongBranch);
            float delta = _prevRemainingDist >= 0f ? (currRemaining - _prevRemainingDist) : 0f;
            _prevRemainingDist = currRemaining;

            bool farFromArrows = distToRoad > (_city != null ? _city.roadHalfWidth + 12f : 16f);

            if (delta <= -0.3f && !farFromArrows && !onWrongBranch)
            {
                // Moving clearly toward the fault along the guided road
                _badDirectionTime = 0f;
            }
            else if (delta > 0.6f || (onWrongBranch && delta >= -0.2f) || (farFromArrows && delta >= -0.2f))
            {
                _badDirectionTime += 0.5f;
            }
            else
            {
                _badDirectionTime = Mathf.Max(0f, _badDirectionTime - 0.25f);
            }

            if (_badDirectionTime >= 2.0f && _wrongWayTimer <= 0f && _wrongWayCooldown <= 0f)
            {
                _badDirectionTime = 0f;
                _wrongWayTimer = 3.0f;
                _wrongWayCooldown = 12.0f;
                if (_warnPanel != null)
                {
                    _warnPanel.gameObject.SetActive(true);
                    UpdateWarnCloudPos();
                }
                if (_droppy != null) _droppy.AlertWrongWay(3.0f);
            }
        }

        float EstimateRemainingDist(Vector3 pos, out float distToRoad, out bool onWrongBranch)
        {
            distToRoad = 0f;
            onWrongBranch = false;

            Vector3 pXZ = new Vector3(pos.x, 0f, pos.z);
            Vector3 fXZ = new Vector3(_faultPos.x, 0f, _faultPos.z);
            float straightDist = Vector3.Distance(pXZ, fXZ);

            if (_city == null || _city.graph == null || _distField == null)
                return straightDist;

            var nearest = _city.graph.Nearest(pos);
            if (nearest == null || !_distField.TryGetValue(nearest, out int hopA))
                return straightDist;

            float pitch = Mathf.Max(1f, _city.graph.pitch);
            if (hopA == 0)
            {
                distToRoad = Vector3.Distance(pXZ, new Vector3(nearest.pos.x, 0f, nearest.pos.z));
                if (distToRoad > straightDist) distToRoad = straightDist * 0.5f;
                return straightDist;
            }

            // Project onto the closest connected road segment [nearest, nb]
            Vector3 a = new Vector3(nearest.pos.x, 0f, nearest.pos.z);
            RoadNode bestNb = null;
            float bestT = 0f;
            float bestSegDist = Vector3.Distance(pXZ, a);

            foreach (var nb in nearest.next)
            {
                Vector3 b = new Vector3(nb.pos.x, 0f, nb.pos.z);
                Vector3 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                if (lenSq < 0.01f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(pXZ - a, ab) / lenSq);
                Vector3 proj = a + ab * t;
                float d = Vector3.Distance(pXZ, proj);
                if (bestNb == null || d < bestSegDist)
                {
                    bestSegDist = d;
                    bestNb = nb;
                    bestT = t;
                }
            }

            distToRoad = bestSegDist;
            if (bestNb == null || !_distField.TryGetValue(bestNb, out int hopB))
                return hopA * pitch;

            if (hopB > hopA && bestT > 0.25f)
                onWrongBranch = true;

            return Mathf.Lerp(hopA * pitch, hopB * pitch, bestT);
        }

        void OnInteractSprayer()
        {
            if (!running || over || _sprayer == null || _sprayer.interacted) return;
            _sprayer.Interact(_player != null ? _player.position : _sprayer.transform.position);
            if (_interactBtn != null) _interactBtn.gameObject.SetActive(false);
            if (_tipCloud != null) _tipCloud.gameObject.SetActive(false);

            // Reduce current waste by 3L and cut ongoing waste rate by 30%
            waste = Mathf.Max(0f, waste - 3f);
            _wasteRateMultiplier = 0.70f;

            // Hide any overlapping wrong-way popup so advice & praise read cleanly
            _wrongWayTimer = 0f;
            if (_warnPanel != null) _warnPanel.gameObject.SetActive(false);

            _adviceTimer = 2.3f;
            if (_adviceCloud != null)
            {
                _adviceCloud.gameObject.SetActive(true);
                TrackCloud(_adviceCloud, _player, 2.85f, 0.45f, 0.56f);
            }
            _praiseDelay = 1.9f;
            _praiseTimer = 3.5f;
        }

        RectTransform MakeSpeechCloud(Transform parent, string name, string msg, Color textCol, Color bgTint, out Text label)
        {
            var rt = UIFactory.Sub(parent, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(360f, 175f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpeechCloudSprite();
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.color = bgTint;
            bg.raycastTarget = false;

            var msgRt = UIFactory.Place(rt, "msg", 0.14f, 0.24f, 0.86f, 0.78f);
            label = UIFactory.Label(msgRt, "t", msg, 22, textCol, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = 24;
            label.raycastTarget = false;

            rt.gameObject.SetActive(false);
            return rt;
        }

        // Tip cloud for the sprayer NPC. Same cloud shape as the others (the sprite is
        // cached at 400x210, so this keeps that aspect) but a little bigger and with a
        // tighter text box, so the tip stays inside the cloud instead of spilling out.
        RectTransform MakeTipCloud(Transform parent, string msg)
        {
            var rt = UIFactory.Sub(parent, "TipCloud",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(420f, 220f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpeechCloudSprite();
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.color = new Color(1f, 0.97f, 0.86f);
            bg.raycastTarget = false;

            var msgRt = UIFactory.Place(rt, "msg", 0.12f, 0.24f, 0.88f, 0.80f);
            var label = UIFactory.Label(msgRt, "t", msg, 26, new Color(0.35f, 0.20f, 0.02f), TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 26;
            label.lineSpacing = 1.15f;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;

            rt.gameObject.SetActive(false);
            return rt;
        }

        void TrackCloud(RectTransform cloud, Transform target, float yOffset, float fallbackX, float fallbackY)
        {
            if (cloud == null) return;
            float nx = fallbackX;
            float ny = fallbackY;
            if (target != null && _mainCam != null && Screen.width > 1 && Screen.height > 1)
            {
                Vector3 headWorld = target.position + Vector3.up * yOffset;
                Vector3 sp = _mainCam.WorldToScreenPoint(headWorld);
                if (sp.z > 0.1f)
                {
                    nx = Mathf.Clamp(sp.x / Screen.width, 0.14f, 0.86f);
                    ny = Mathf.Clamp(sp.y / Screen.height, 0.18f, 0.72f);
                }
            }
            var anc = new Vector2(nx, ny);
            cloud.anchorMin = anc;
            cloud.anchorMax = anc;
            cloud.anchoredPosition = Vector2.zero;
        }

        void UpdateWarnCloudPos()
        {
            TrackCloud(_warnPanel, _droppy != null ? _droppy.transform : null, 1.15f, 0.58f, 0.56f);
        }

        static Sprite _speechCloudSprite;
        static float SpeechCloudSignedDist(float x, float y)
        {
            const float ax = 1.65f;
            float d = Mathf.Sqrt((x - 0.22f) * (x - 0.22f) * ax * ax + (y - 0.55f) * (y - 0.55f)) - 0.18f;
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.38f) * (x - 0.38f) * ax * ax + (y - 0.67f) * (y - 0.67f)) - 0.22f);
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.62f) * (x - 0.62f) * ax * ax + (y - 0.67f) * (y - 0.67f)) - 0.22f);
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.78f) * (x - 0.78f) * ax * ax + (y - 0.55f) * (y - 0.55f)) - 0.18f);
            float bx = Mathf.Clamp(x, 0.22f, 0.78f);
            d = Mathf.Min(d, Mathf.Sqrt((x - bx) * (x - bx) * ax * ax + (y - 0.43f) * (y - 0.43f)) - 0.17f);
            // small thought puffs pointing down toward Droppy
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.50f) * (x - 0.50f) * ax * ax + (y - 0.20f) * (y - 0.20f)) - 0.062f);
            d = Mathf.Min(d, Mathf.Sqrt((x - 0.50f) * (x - 0.50f) * ax * ax + (y - 0.08f) * (y - 0.08f)) - 0.036f);
            return d;
        }

        static Sprite SpeechCloudSprite(int w = 400, int h = 210)
        {
            if (_speechCloudSprite != null) return _speechCloudSprite;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];

            Color fillTop = Color.white;
            Color fillBot = new Color(0.90f, 0.96f, 1f, 1f);
            Color rimCol = new Color(0.14f, 0.54f, 0.92f, 1f);
            Color shadowCol = new Color(0.05f, 0.20f, 0.42f, 0.24f);
            const float border = 0.018f;
            const float aa = 0.007f;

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
                            float d = SpeechCloudSignedDist(fx, fy);
                            float dSh = SpeechCloudSignedDist(fx, fy + 0.025f);

                            Color sample = new Color(0, 0, 0, 0);
                            if (d <= 0f)
                            {
                                float t = Mathf.Clamp01((fy - 0.24f) / 0.65f);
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
            _speechCloudSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _speechCloudSprite.name = "SWG_SpeechCloud";
            return _speechCloudSprite;
        }
    }

    // Hold-to-sprint circular button (bottom-right) for touch and mouse.
    public class SpeedHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        static readonly Color IdleCol = new Color(0.10f, 0.55f, 0.95f, 0.90f);
        static readonly Color HeldCol = new Color(1.00f, 0.58f, 0.08f, 0.96f);

        Image _face;
        RectTransform _rt;

        public static SpeedHoldButton Create(Transform canvasRoot)
        {
            var slotRt = UIFactory.Place(canvasRoot, "SpeedSlot", 0.82f, 0.05f, 0.965f, 0.27f);
            var btnRt = UIFactory.Root(slotRt, "SpeedBtn");
            var fitter = btnRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;

            var face = UIFactory.Img(btnRt, "face", UIFactory.RoundedSprite(64, 128), IdleCol, false);
            face.type = Image.Type.Simple;
            face.raycastTarget = true;

            var ring = UIFactory.Img(btnRt, "ring", UIFactory.RoundedBorderSprite(64, 5, 128),
                new Color(1f, 1f, 1f, 0.85f), false);
            ring.type = Image.Type.Simple;
            ring.raycastTarget = false;

            var boltRt = UIFactory.Place(btnRt, "bolt", 0.28f, 0.42f, 0.72f, 0.84f);
            var bolt = boltRt.gameObject.AddComponent<Image>();
            bolt.sprite = BoltSprite();
            bolt.preserveAspect = true;
            bolt.color = Color.white;
            bolt.raycastTarget = false;

            var lblRt = UIFactory.Place(btnRt, "lbl", 0.12f, 0.12f, 0.88f, 0.44f);
            var lbl = UIFactory.Label(lblRt, "t", "سرعة", 28, Color.white, TextAnchor.MiddleCenter);
            lbl.fontStyle = FontStyle.Bold;
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 14;
            lbl.resizeTextMaxSize = 28;
            lbl.raycastTarget = false;

            var sb = btnRt.gameObject.AddComponent<SpeedHoldButton>();
            sb._face = face;
            sb._rt = btnRt;
            PlayerController3D.SpeedButtonHeld = false;
            return sb;
        }

        static Sprite _boltSprite;
        static Sprite BoltSprite(int size = 96)
        {
            if (_boltSprite != null) return _boltSprite;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];

            Vector2[] poly =
            {
                new Vector2(0.56f, 0.92f),
                new Vector2(0.24f, 0.47f),
                new Vector2(0.49f, 0.47f),
                new Vector2(0.38f, 0.08f),
                new Vector2(0.76f, 0.54f),
                new Vector2(0.51f, 0.54f),
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float a = 0f;
                    for (int sy = 0; sy < 3; sy++)
                    {
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float fx = (x + (sx + 0.5f) / 3f) / size;
                            float fy = (y + (sy + 0.5f) / 3f) / size;
                            if (PointInPoly(fx, fy, poly)) a += 1f / 9f;
                        }
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _boltSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _boltSprite.name = "SWG_SpeedBolt";
            return _boltSprite;
        }

        static bool PointInPoly(float x, float y, Vector2[] p)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                if (((p[i].y > y) != (p[j].y > y)) &&
                    (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y + 1e-6f) + p[i].x))
                    inside = !inside;
            }
            return inside;
        }

        void SetHeld(bool held)
        {
            PlayerController3D.SpeedButtonHeld = held;
            if (_face != null) _face.color = held ? HeldCol : IdleCol;
            if (_rt != null) _rt.localScale = held ? Vector3.one * 0.92f : Vector3.one;
        }

        public void OnPointerDown(PointerEventData e) { SetHeld(true); }
        public void OnPointerUp(PointerEventData e) { SetHeld(false); }
        void OnDisable() { SetHeld(false); }
        void OnApplicationFocus(bool hasFocus) { if (!hasFocus) SetHeld(false); }
    }
}
