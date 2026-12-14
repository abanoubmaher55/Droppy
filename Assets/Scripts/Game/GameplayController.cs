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
        Image _wasteBarFill;
        Text _titleText;
        Text _wrongWayText;
        RectTransform _overlay;

        // question screen state
        List<ChoiceCard> _cards;
        bool _choiceLocked;
        bool _usingArtChoices;
        Text _choiceExpl;
        GameObject _choiceExplBox;

        // Maps (role 0..3, level 0..4, visualSlot 0=left, 1=mid, 2=right) -> role_faults.json choices[] index
        static readonly int[,,] ChoiceSlotMap = new int[4, 5, 3]
        {
            // role 0: tik (Technician)
            {
                { 2, 1, 0 }, // L1
                { 2, 1, 0 }, // L2
                { 0, 1, 2 }, // L3
                { 1, 0, 2 }, // L4
                { 1, 0, 2 }, // L5
            },
            // role 1: chm (Chemist)
            {
                { 1, 2, 0 }, // L1
                { 0, 1, 2 }, // L2
                { 0, 1, 2 }, // L3
                { 1, 2, 0 }, // L4
                { 1, 0, 2 }, // L5
            },
            // role 2: moh (Collector)
            {
                { 0, 1, 2 }, // L1
                { 1, 2, 0 }, // L2
                { 2, 1, 0 }, // L3
                { 2, 0, 1 }, // L4
                { 2, 0, 1 }, // L5
            },
            // role 3: eng (Engineer)
            {
                { 0, 1, 2 }, // L1
                { 1, 2, 0 }, // L2
                { 2, 1, 0 }, // L3
                { 1, 2, 0 }, // L4
                { 0, 1, 2 }, // L5
            },
        };

        // wrong-way detection
        Dictionary<RoadNode, int> _distField;
        float _arrowTimer;
        float _wrongWayTimer;
        float _wrongWayCooldown;
        float _badDirectionTime;
        float _prevRemainingDist = -1f;
        Vector3 _prevPlayerPos;
        bool _hasPrevPos;

        // Side missions (roadside water-waster encounters). All the spawning, the UI and
        // the interaction live in SideMissionDirector; this controller only hands it the
        // scene references and reads back its waste-rate multiplier.
        SideMissionDirector _sideMissions;
        public float sideMissionRateMultiplier = 1f;
        Transform _hudCanvas;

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
            BuildHud();
            int npcCount = _city.graph.nodes.Count > 25 ? 42 : 20;
            BuildNpcs(npcCount, 555 + idx);
            BuildSideMissions();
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
            Vector3 spawnPos = _city.spawn;
            spawnPos.y = NpcWalker.SampleGroundY(spawnPos.x, spawnPos.z, _city.roadY);
            go.transform.position = spawnPos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = CharacterRig.TargetHeight;
            cc.radius = 0.6f;
            cc.skinWidth = 0.02f;
            cc.center = new Vector3(0, CharacterRig.TargetHeight * 0.5f + cc.skinWidth, 0);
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

        void BuildSideMissions()
        {
            _sideMissions = SideMissionDirector.Create(this, _city, _faultPos, _player, _droppy, _level, _hudCanvas, _mainCam);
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
                // don't start an NPC on top of the fault or the player
                if ((start.pos - _faultPos).sqrMagnitude < 25f) continue;
                if ((start.pos - _city.spawn).sqrMagnitude < 25f) continue;
                NpcWalker.Spawn(_city.graph, start, rng, sidewalkOffset, _city.sidewalkY);
                spawned++;
            }
        }

        // ---------------- HUD ----------------

        void BuildHud()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.EnsureCanvas("GameHud");
            _hudCanvas = canvas.transform;
            canvas.gameObject.AddComponent<UISoundManager>();

            // answer feedback sounds (optional: the game works fine without them)
            if (correctSfx == null) correctSfx = Resources.Load<AudioClip>("Audio/correct");
            if (wrongSfx == null) wrongSfx = Resources.Load<AudioClip>("Audio/wrong");
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;   // 2D: same level everywhere

            // Waste counter badge (top left) — water-themed pill with drop emblem & live meter
            var wasteRt = UIFactory.Place(canvas.transform, "Waste", 0.015f, 0.888f, 0.320f, 0.986f);
            var wShadow = UIFactory.Sub(wasteRt, "shadow", Vector2.zero, Vector2.one, new Vector2(4f, -5f), new Vector2(4f, -5f))
                .gameObject.AddComponent<Image>();
            wShadow.sprite = UIFactory.RoundedSprite(30);
            wShadow.type = Image.Type.Sliced;
            wShadow.color = new Color(0.02f, 0.10f, 0.22f, 0.45f);
            wShadow.raycastTarget = false;

            var wBg = UIFactory.Root(wasteRt, "bg").gameObject.AddComponent<Image>();
            wBg.sprite = UIFactory.RoundedSprite(30);
            wBg.type = Image.Type.Sliced;
            wBg.color = new Color(0.06f, 0.27f, 0.52f, 0.94f);
            wBg.raycastTarget = false;

            var wRim = UIFactory.Root(wasteRt, "rim").gameObject.AddComponent<Image>();
            wRim.sprite = UIFactory.RoundedBorderSprite(30, 3);
            wRim.type = Image.Type.Sliced;
            wRim.color = new Color(0.40f, 0.84f, 1f, 0.88f);
            wRim.raycastTarget = false;

            var wBadgeRt = UIFactory.Place(wasteRt, "badge", 0.025f, 0.12f, 0.185f, 0.88f);
            var wBadgeFit = wBadgeRt.gameObject.AddComponent<AspectRatioFitter>();
            wBadgeFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            wBadgeFit.aspectRatio = 1f;
            var wBadgeBg = wBadgeRt.gameObject.AddComponent<Image>();
            wBadgeBg.sprite = UIFactory.RoundedSprite(48, 96);
            wBadgeBg.color = new Color(0.10f, 0.54f, 0.94f, 1f);
            wBadgeBg.raycastTarget = false;
            var wBadgeRim = UIFactory.Root(wBadgeRt, "rim").gameObject.AddComponent<Image>();
            wBadgeRim.sprite = UIFactory.RoundedBorderSprite(48, 3, 96);
            wBadgeRim.color = new Color(0.75f, 0.95f, 1f, 0.9f);
            wBadgeRim.raycastTarget = false;
            var wDropRt = UIFactory.Place(wBadgeRt, "drop", 0.18f, 0.16f, 0.82f, 0.84f);
            var wDrop = wDropRt.gameObject.AddComponent<Image>();
            wDrop.sprite = UIFactory.DropSprite(128);
            wDrop.preserveAspect = true;
            wDrop.color = Color.white;
            wDrop.raycastTarget = false;

            var wTxtRt = UIFactory.Place(wasteRt, "txt", 0.20f, 0.42f, 0.95f, 0.92f);
            _wasteText = UIFactory.Label(wTxtRt, "t", "الهدر: 0.0 / 25 لتر", 26, Color.white, TextAnchor.MiddleCenter);
            _wasteText.fontStyle = FontStyle.Bold;
            _wasteText.resizeTextForBestFit = true;
            _wasteText.resizeTextMinSize = 15;
            _wasteText.resizeTextMaxSize = 26;
            _wasteText.raycastTarget = false;

            var barTrackRt = UIFactory.Place(wasteRt, "track", 0.21f, 0.16f, 0.94f, 0.36f);
            var barTrack = barTrackRt.gameObject.AddComponent<Image>();
            barTrack.sprite = UIFactory.RoundedSprite(10, 48);
            barTrack.type = Image.Type.Sliced;
            barTrack.color = new Color(0.03f, 0.13f, 0.28f, 0.95f);
            barTrack.raycastTarget = false;
            var barFillRt = UIFactory.Place(barTrackRt, "fill", 0f, 0f, 0f, 1f);
            _wasteBarFill = barFillRt.gameObject.AddComponent<Image>();
            _wasteBarFill.sprite = UIFactory.RoundedSprite(10, 48);
            _wasteBarFill.type = Image.Type.Sliced;
            _wasteBarFill.color = new Color(0.18f, 0.82f, 1f, 1f);
            _wasteBarFill.raycastTarget = false;

            // Level & character banner pill (top center)
            int roleIdx = Mathf.Clamp(GameManager.I.selectedCharacter, 0, CharacterRig.RoleColors.Length - 1);
            Color roleCol = CharacterRig.RoleColors[roleIdx];
            var titleRt = UIFactory.Place(canvas.transform, "Title", 0.335f, 0.892f, 0.760f, 0.984f);
            var tShadow = UIFactory.Sub(titleRt, "shadow", Vector2.zero, Vector2.one, new Vector2(4f, -5f), new Vector2(4f, -5f))
                .gameObject.AddComponent<Image>();
            tShadow.sprite = UIFactory.RoundedSprite(30);
            tShadow.type = Image.Type.Sliced;
            tShadow.color = new Color(0.02f, 0.10f, 0.22f, 0.40f);
            tShadow.raycastTarget = false;

            var tBg = UIFactory.Root(titleRt, "bg").gameObject.AddComponent<Image>();
            tBg.sprite = UIFactory.RoundedSprite(30);
            tBg.type = Image.Type.Sliced;
            tBg.color = new Color(0.08f, 0.34f, 0.65f, 0.93f);
            tBg.raycastTarget = false;

            var tRim = UIFactory.Root(titleRt, "rim").gameObject.AddComponent<Image>();
            tRim.sprite = UIFactory.RoundedBorderSprite(30, 3);
            tRim.type = Image.Type.Sliced;
            tRim.color = new Color(0.62f, 0.88f, 1f, 0.85f);
            tRim.raycastTarget = false;

            // Role color accent pill + star on the left side of the banner
            var tRoleRt = UIFactory.Place(titleRt, "roleDot", 0.02f, 0.16f, 0.12f, 0.84f);
            var tRoleFit = tRoleRt.gameObject.AddComponent<AspectRatioFitter>();
            tRoleFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            tRoleFit.aspectRatio = 1f;
            var tRoleBg = tRoleRt.gameObject.AddComponent<Image>();
            tRoleBg.sprite = UIFactory.RoundedSprite(48, 96);
            tRoleBg.color = roleCol;
            tRoleBg.raycastTarget = false;
            var tRoleRim = UIFactory.Root(tRoleRt, "rim").gameObject.AddComponent<Image>();
            tRoleRim.sprite = UIFactory.RoundedBorderSprite(48, 3, 96);
            tRoleRim.color = Color.white;
            tRoleRim.raycastTarget = false;
            var tStarRt = UIFactory.Place(tRoleRt, "star", 0.18f, 0.18f, 0.82f, 0.82f);
            var tStar = tStarRt.gameObject.AddComponent<Image>();
            tStar.sprite = UIFactory.GlossyStarSprite(128);
            tStar.preserveAspect = true;
            tStar.color = Color.white;
            tStar.raycastTarget = false;

            var tTxtRt = UIFactory.Place(titleRt, "txt", 0.13f, 0.10f, 0.96f, 0.90f);
            _titleText = UIFactory.Label(tTxtRt, "t", "x", 26, Color.white, TextAnchor.MiddleCenter);
            _titleText.fontStyle = FontStyle.Bold;
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 15;
            _titleText.resizeTextMaxSize = 27;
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

            // joystick (bottom-left)
            JoystickUI.Create(canvas.transform);

            // speed hold button (bottom-right)
            SpeedHoldButton.Create(canvas.transform);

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

        static Texture2D LoadScreenArt(int role, int level, string kind)
        {
            return Resources.Load<Texture2D>($"Art/level_screens/role{role}_l{level}_{kind}");
        }

        RectTransform BuildFittedArtCard(Texture2D tex)
        {
            var holder = UIFactory.Place(_overlay, "ArtCard", 0.04f, 0.03f, 0.96f, 0.97f);
            var fit = holder.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)tex.width / Mathf.Max(1, tex.height);

            var raw = holder.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.color = Color.white;
            raw.raycastTarget = false;
            return holder;
        }

        // Builds a water-splash + top level pill + wooden header banner frame (matching the
        // Drive artwork style) for ShowChoices and any role without custom PNG screens.
        RectTransform BuildSplashCardBase(float x0, float y0, float x1, float y1, string bannerTitle, Color titleCol, bool showDroppy)
        {
            var card = UIFactory.Place(_overlay, "card", x0, y0, x1, y1);

            // Outer water-blue splash border + ice-blue inner background
            var outer = UIFactory.Root(card, "outer").gameObject.AddComponent<Image>();
            outer.sprite = UIFactory.RoundedSprite(48);
            outer.type = Image.Type.Sliced;
            outer.color = new Color(0.08f, 0.56f, 0.96f, 0.98f);
            outer.raycastTarget = false;

            var inner = UIFactory.Sub(card, "inner", Vector2.zero, Vector2.one, new Vector2(12f, 14f), new Vector2(-12f, -12f))
                .gameObject.AddComponent<Image>();
            inner.sprite = UIFactory.RoundedSprite(40);
            inner.type = Image.Type.Sliced;
            inner.color = new Color(0.94f, 0.98f, 1f, 0.98f);
            inner.raycastTarget = false;

            var innerRim = UIFactory.Root(inner.transform, "rim").gameObject.AddComponent<Image>();
            innerRim.sprite = UIFactory.RoundedBorderSprite(40, 3);
            innerRim.type = Image.Type.Sliced;
            innerRim.color = new Color(0.42f, 0.80f, 1f, 0.65f);
            innerRim.raycastTarget = false;

            // Decorative bottom water-wave strip
            var waveRt = UIFactory.Place(card, "wave", 0.01f, 0.005f, 0.99f, 0.075f);
            var waveImg = waveRt.gameObject.AddComponent<Image>();
            waveImg.sprite = UIFactory.RoundedSprite(28);
            waveImg.type = Image.Type.Sliced;
            waveImg.color = new Color(0.12f, 0.68f, 0.98f, 0.90f);
            waveImg.raycastTarget = false;

            // Decorative water droplets in the upper corners
            Vector2[] dropSpots = { new Vector2(0.055f, 0.85f), new Vector2(0.945f, 0.85f), new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.14f) };
            for (int i = 0; i < dropSpots.Length; i++)
            {
                var dRt = UIFactory.Sub(card, "drop" + i, dropSpots[i], dropSpots[i], new Vector2(-16f, -18f), new Vector2(16f, 18f));
                var dImg = dRt.gameObject.AddComponent<Image>();
                dImg.sprite = UIFactory.DropSprite(128);
                dImg.preserveAspect = true;
                dImg.color = new Color(0.24f, 0.74f, 0.98f, 0.72f);
                dImg.raycastTarget = false;
            }

            // Wooden header banner near the top
            var woodBorder = UIFactory.Place(card, "woodBanner", 0.15f, 0.835f, 0.85f, 0.955f);
            var wbImg = woodBorder.gameObject.AddComponent<Image>();
            wbImg.sprite = UIFactory.RoundedSprite(34);
            wbImg.type = Image.Type.Sliced;
            wbImg.color = new Color(0.36f, 0.16f, 0.04f, 1f);
            wbImg.raycastTarget = false;

            var woodFill = UIFactory.Sub(woodBorder, "fill", Vector2.zero, Vector2.one, new Vector2(5f, 5f), new Vector2(-5f, -5f))
                .gameObject.AddComponent<Image>();
            woodFill.sprite = UIFactory.RoundedSprite(30);
            woodFill.type = Image.Type.Sliced;
            woodFill.color = new Color(0.97f, 0.71f, 0.18f, 1f);
            woodFill.raycastTarget = false;

            var woodShine = UIFactory.Place(woodFill.transform, "shine", 0.05f, 0.68f, 0.95f, 0.90f)
                .gameObject.AddComponent<Image>();
            woodShine.sprite = UIFactory.RoundedSprite(14);
            woodShine.type = Image.Type.Sliced;
            woodShine.color = new Color(1f, 0.92f, 0.62f, 0.45f);
            woodShine.raycastTarget = false;

            // Silver rivets on left & right of wooden banner
            for (int r = 0; r < 2; r++)
            {
                float rx = r == 0 ? 0.045f : 0.955f;
                var riv = UIFactory.Sub(woodFill.transform, "riv" + r, new Vector2(rx, 0.5f), new Vector2(rx, 0.5f),
                    new Vector2(-9f, -9f), new Vector2(9f, 9f)).gameObject.AddComponent<Image>();
                riv.sprite = UIFactory.RoundedSprite(16, 32);
                riv.color = new Color(0.84f, 0.88f, 0.92f, 1f);
                riv.raycastTarget = false;
            }

            var bTxtRt = UIFactory.Place(woodFill.transform, "title", 0.08f, 0.06f, 0.92f, 0.90f);
            var bt = UIFactory.Label(bTxtRt, "t", bannerTitle, 42, titleCol);
            bt.fontStyle = FontStyle.Bold;
            bt.resizeTextForBestFit = true;
            bt.resizeTextMinSize = 20;
            bt.resizeTextMaxSize = 44;
            bt.raycastTarget = false;

            // Top blue "المستوى X" pill straddling above the wooden banner
            var lvPill = UIFactory.Place(card, "levelPill", 0.34f, 0.945f, 0.66f, 1.035f);
            var lvRim = lvPill.gameObject.AddComponent<Image>();
            lvRim.sprite = UIFactory.RoundedSprite(28);
            lvRim.type = Image.Type.Sliced;
            lvRim.color = new Color(0.05f, 0.34f, 0.72f, 1f);
            lvRim.raycastTarget = false;
            var lvFill = UIFactory.Sub(lvPill, "fill", Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f))
                .gameObject.AddComponent<Image>();
            lvFill.sprite = UIFactory.RoundedSprite(24);
            lvFill.type = Image.Type.Sliced;
            lvFill.color = new Color(0.10f, 0.56f, 0.96f, 1f);
            lvFill.raycastTarget = false;

            var lvDrop = UIFactory.Place(lvFill.transform, "d", 0.72f, 0.14f, 0.90f, 0.86f)
                .gameObject.AddComponent<Image>();
            lvDrop.sprite = UIFactory.DropSprite(128);
            lvDrop.preserveAspect = true;
            lvDrop.color = new Color(0.75f, 0.95f, 1f, 1f);
            lvDrop.raycastTarget = false;

            var lvTxt = UIFactory.Label(UIFactory.Place(lvFill.transform, "t", 0.08f, 0.05f, 0.74f, 0.95f),
                "x", "المستوى " + _level.level, 28, Color.white);
            lvTxt.fontStyle = FontStyle.Bold;
            lvTxt.resizeTextForBestFit = true;
            lvTxt.resizeTextMinSize = 16;
            lvTxt.resizeTextMaxSize = 30;
            lvTxt.raycastTarget = false;

            if (showDroppy)
            {
                var dTex = Resources.Load<Texture2D>("Art/main_menu/droppy") ?? Resources.Load<Texture2D>("Art/levels_tab/droppy");
                if (dTex != null)
                {
                    var dRt = UIFactory.Place(card, "droppy", 0.04f, 0.06f, 0.28f, 0.54f);
                    var dRaw = dRt.gameObject.AddComponent<RawImage>();
                    dRaw.texture = dTex;
                    dRaw.color = Color.white;
                    dRaw.raycastTarget = false;
                    var dFit = dRt.gameObject.AddComponent<AspectRatioFitter>();
                    dFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    dFit.aspectRatio = (float)dTex.width / Mathf.Max(1, dTex.height);
                }
            }

            return card;
        }

        void BuildIntroCard()
        {
            int role = Mathf.Clamp(GameManager.I.selectedCharacter, 0, GameManager.RoleCount - 1);
            var artTex = LoadScreenArt(role, _level.level, "intro");
            if (artTex != null)
            {
                var card = BuildFittedArtCard(artTex);
                MakeResultButton(card, "start", "ابدأ!", new Color(0.13f, 0.78f, 0.34f), 0, 0.350f, 0.650f, () =>
                {
                    _overlay.gameObject.SetActive(false);
                    if (_pc != null) _pc.enabled = true;
                    running = true;
                }, 0.132f, 0.352f, 34);
                UISoundManager.HookAllStatic();
                return;
            }

            // Fallback (e.g. Collector role) using matching splash + wooden banner style
            string headline = _level.title;
            int colon = _level.title.IndexOf(':');
            if (colon > 0) headline = _level.title.Substring(colon + 1).Trim();

            var fallbackCard = BuildSplashCardBase(0.10f, 0.08f, 0.90f, 0.88f, headline, new Color(0.05f, 0.24f, 0.52f), true);

            var bRt = UIFactory.Place(fallbackCard, "b", 0.28f, 0.58f, 0.93f, 0.78f);
            var b = UIFactory.Label(bRt, "x", StripEmoji(_level.intro), 28, new Color(0.10f, 0.24f, 0.44f));
            b.fontStyle = FontStyle.Bold;
            b.resizeTextForBestFit = true; b.resizeTextMinSize = 18; b.resizeTextMaxSize = 28;

            var pRt = UIFactory.Place(fallbackCard, "p", 0.33f, 0.45f, 0.82f, 0.56f);
            var pImg = pRt.gameObject.AddComponent<Image>();
            pImg.sprite = UIFactory.RoundedSprite(26);
            pImg.type = Image.Type.Sliced;
            pImg.color = new Color(0.68f, 0.89f, 0.98f, 0.92f);
            pImg.raycastTarget = false;

            var pdRt = UIFactory.Place(pRt, "d", 0.78f, 0.14f, 0.90f, 0.86f);
            var pdImg = pdRt.gameObject.AddComponent<Image>();
            pdImg.sprite = UIFactory.DropSprite(128);
            pdImg.preserveAspect = true;
            pdImg.color = new Color(0.10f, 0.55f, 0.95f);
            pdImg.raycastTarget = false;

            var pl = UIFactory.Label(UIFactory.Place(pRt, "x", 0.06f, 0.05f, 0.78f, 0.95f),
                "x", "شخصيتك: " + GameManager.CharacterNames[role], 26, new Color(0.06f, 0.26f, 0.48f));
            pl.fontStyle = FontStyle.Bold;
            pl.resizeTextForBestFit = true; pl.resizeTextMinSize = 16; pl.resizeTextMaxSize = 26;

            var hRt = UIFactory.Place(fallbackCard, "h", 0.30f, 0.34f, 0.88f, 0.43f);
            var hl = UIFactory.Label(hRt, "x", "اتبع الأسهم الصفرا على الطريق لحد العطل!", 24, new Color(0.12f, 0.28f, 0.48f));
            hl.fontStyle = FontStyle.Bold;
            hl.resizeTextForBestFit = true; hl.resizeTextMinSize = 15; hl.resizeTextMaxSize = 24;

            MakeResultButton(fallbackCard, "start", "ابدأ!", new Color(0.13f, 0.78f, 0.34f), 0, 0.400f, 0.620f, () =>
            {
                _overlay.gameObject.SetActive(false);
                if (_pc != null) _pc.enabled = true;
                running = true;
            }, 0.090f, 0.300f, 34);
            UISoundManager.HookAllStatic();
        }

        void HideHudPopups()
        {
            _wrongWayTimer = 0f;
            if (_warnPanel != null) _warnPanel.gameObject.SetActive(false);
            if (_sideMissions != null) _sideMissions.HidePopups();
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
            _usingArtChoices = false;
            _choiceExplBox = null;
            _cards = new List<ChoiceCard>();

            int role = Mathf.Clamp(GameManager.I.selectedCharacter, 0, GameManager.RoleCount - 1);
            var artTex = LoadScreenArt(role, _level.level, "choices");
            if (artTex != null && _level.choices != null && _level.choices.Count >= 3)
            {
                _usingArtChoices = true;
                var artCard = BuildFittedArtCard(artTex);

                int lvIdx = Mathf.Clamp(_level.level - 1, 0, 4);
                float[] slotX0 = { 0.123f, 0.380f, 0.638f };
                float[] slotX1 = { 0.362f, 0.620f, 0.878f };
                for (int s = 0; s < 3; s++)
                {
                    int choiceIdx = Mathf.Clamp(ChoiceSlotMap[role, lvIdx, s], 0, _level.choices.Count - 1);
                    _cards.Add(BuildArtChoiceCard(artCard, _level.choices[choiceIdx], slotX0[s], 0.126f, slotX1[s], 0.380f));
                }

                // Floating explanation pill at bottom, hidden until the player picks an option
                var explPillRt = UIFactory.Place(artCard, "explPill", 0.14f, 0.025f, 0.86f, 0.118f);
                var explBg = explPillRt.gameObject.AddComponent<Image>();
                explBg.sprite = UIFactory.RoundedSprite(22);
                explBg.type = Image.Type.Sliced;
                explBg.color = new Color(1f, 0.98f, 0.95f, 0.96f);
                explBg.raycastTarget = false;

                var explRimRt = UIFactory.Place(explPillRt, "rim", 0f, 0f, 1f, 1f);
                var explRim = explRimRt.gameObject.AddComponent<Image>();
                explRim.sprite = UIFactory.RoundedBorderSprite(22, 3);
                explRim.type = Image.Type.Sliced;
                explRim.color = new Color(0.14f, 0.48f, 0.85f, 0.92f);
                explRim.raycastTarget = false;

                var explTxtRt = UIFactory.Place(explPillRt, "txt", 0.03f, 0.06f, 0.97f, 0.94f);
                _choiceExpl = UIFactory.Label(explTxtRt, "x", "", 24, new Color(0.8f, 0.15f, 0.15f), TextAnchor.MiddleCenter);
                _choiceExpl.fontStyle = FontStyle.Bold;
                _choiceExpl.resizeTextForBestFit = true;
                _choiceExpl.resizeTextMinSize = 15;
                _choiceExpl.resizeTextMaxSize = 26;
                _choiceExpl.raycastTarget = false;

                _choiceExplBox = explPillRt.gameObject;
                _choiceExplBox.SetActive(false);

                UISoundManager.HookAllStatic();
                return;
            }

            // Same water-splash + level pill + wooden banner frame as Intro/Win/GameOver
            var card = BuildSplashCardBase(0.05f, 0.04f, 0.95f, 0.92f, "وصلت! العطل: " + _level.faultName, new Color(0.05f, 0.22f, 0.50f), false);

            // question line over the hero picture
            var qRt = UIFactory.Place(card, "q", 0.06f, 0.745f, 0.94f, 0.825f);
            string q = string.IsNullOrEmpty(_level.question) ? "إزاي تصلحه؟ دوس على الصورة الصح:" : _level.question;
            var ql = UIFactory.Label(qRt, "x", q, 34, new Color(0.08f, 0.22f, 0.42f));
            ql.fontStyle = FontStyle.Bold;
            ql.resizeTextForBestFit = true;
            ql.resizeTextMinSize = 20;
            ql.resizeTextMaxSize = 36;

            // hero picture of the fault
            var heroSprite = GameData.LoadSprite(_level.faultImage);
            if (heroSprite != null)
            {
                var hRt = UIFactory.Place(card, "hero", 0.30f, 0.495f, 0.70f, 0.742f);
                var hImg = UIFactory.Img(hRt, "x", heroSprite, Color.white);
                hImg.color = Color.white;
                hImg.raycastTarget = false;
                UIFactory.AddPopIn(hRt.gameObject);
            }

            // explanation strip under the choice cards (above the bottom water wave)
            var explRt = UIFactory.Place(card, "expl", 0.04f, 0.068f, 0.96f, 0.148f);
            _choiceExpl = UIFactory.Label(explRt, "x", "", 28, new Color(0.8f, 0.15f, 0.15f), TextAnchor.MiddleCenter);
            _choiceExpl.fontStyle = FontStyle.Bold;
            _choiceExpl.resizeTextForBestFit = true;
            _choiceExpl.resizeTextMinSize = 18;
            _choiceExpl.resizeTextMaxSize = 28;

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

        ChoiceCard BuildArtChoiceCard(RectTransform parent, FixChoice choice, float x0, float y0, float x1, float y1)
        {
            var c = new ChoiceCard { choice = choice };
            var rt = UIFactory.Place(parent, "artChoice", x0, y0, x1, y1);
            c.root = rt;

            var hit = rt.gameObject.AddComponent<Image>();
            hit.sprite = UIFactory.RoundedSprite(24);
            hit.type = Image.Type.Sliced;
            hit.color = new Color(1f, 1f, 1f, 0.01f);

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            c.button = btn;

            var glowRt = UIFactory.Place(rt, "glow", 0f, 0f, 1f, 1f);
            var glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = UIFactory.RoundedSprite(24);
            glowImg.type = Image.Type.Sliced;
            glowImg.color = new Color(1f, 1f, 1f, 0f);
            glowImg.raycastTarget = false;
            glowRt.gameObject.SetActive(false);

            var ring = new Image[1];
            var gbRt = UIFactory.Place(rt, "glowBorder", 0f, 0f, 1f, 1f);
            var gb = gbRt.gameObject.AddComponent<Image>();
            gb.sprite = UIFactory.RoundedBorderSprite(24, 8);
            gb.type = Image.Type.Sliced;
            gb.color = new Color(1f, 1f, 1f, 0f);
            gb.raycastTarget = false;
            gbRt.gameObject.SetActive(false);
            ring[0] = gb;

            var fx = rt.gameObject.AddComponent<ChoiceCardFX>();
            fx.glow = glowImg;
            fx.ring = ring;
            c.fx = fx;

            var hover = rt.gameObject.AddComponent<ButtonHover>();
            hover.hoverScale = 1.04f;
            hover.pressScale = 0.96f;

            btn.onClick.AddListener(() => OnChoicePicked(c));
            return c;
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
                rt.anchorMax = new Vector2(x + w, 0.480f);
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
            if (_choiceExplBox != null) _choiceExplBox.SetActive(true);
            if (_choiceExpl != null)
            {
                if (c.choice.correct)
                {
                    _choiceExpl.color = new Color(0.05f, 0.55f, 0.2f);
                    ArabicText.Set(_choiceExpl, StripEmoji(c.choice.explanation));
                }
                else
                {
                    waste = Mathf.Min(GameData.WasteLimit, waste + 3f);
                    _choiceExpl.color = new Color(0.8f, 0.15f, 0.15f);
                    ArabicText.Set(_choiceExpl, StripEmoji(c.choice.explanation) + "\nالإجابة الغلط زودت الهدر 3 لتر!");
                }
            }
            else if (!c.choice.correct)
            {
                waste = Mathf.Min(GameData.WasteLimit, waste + 3f);
            }

            PlayAnswerSound(c.choice.correct);

            if (c.fx == null) { AfterGlow(c); return; }
            c.fx.Play(glowColor, () => AfterGlow(c));
        }

        void AfterGlow(ChoiceCard c)
        {
            if (c.choice.correct) { Win(c.choice); return; }

            if (waste >= GameData.WasteLimit)
            {
                waste = GameData.WasteLimit;
                GameOver();
                return;
            }

            if (_usingArtChoices)
            {
                // Keep the baked card slot in place, dimmed and non-clickable so the player sees which was eliminated
                if (c.button != null) c.button.interactable = false;
                if (c.root != null)
                {
                    var hover = c.root.GetComponent<ButtonHover>();
                    if (hover != null) hover.enabled = false;
                }
                if (c.fx != null)
                {
                    if (c.fx.glow != null)
                    {
                        c.fx.glow.color = new Color(0.85f, 0.12f, 0.12f, 0.42f);
                        c.fx.glow.gameObject.SetActive(true);
                    }
                    if (c.fx.ring != null && c.fx.ring.Length > 0 && c.fx.ring[0] != null)
                    {
                        c.fx.ring[0].color = new Color(0.88f, 0.14f, 0.14f, 0.90f);
                        c.fx.ring[0].gameObject.SetActive(true);
                    }
                }
                _choiceLocked = false;
                return;
            }

            // wrong answer: the card disappears and the other choices stay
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

        static Texture2D LoadButtonArt(string name, string label)
        {
            const string dir = "Art/level_screens/buttons/";
            if (name == "start") return Resources.Load<Texture2D>(dir + "play");
            if (name == "m") return Resources.Load<Texture2D>(dir + "list");
            if (name == "r") return Resources.Load<Texture2D>(dir + "repet");
            if (name == "n")
            {
                return label == "من الأول"
                    ? Resources.Load<Texture2D>(dir + "agin-levels")
                    : Resources.Load<Texture2D>(dir + "level-next");
            }
            return null;
        }

        Button MakeResultButton(Transform parent, string name, string label, Color color, int iconKind,
            float x0, float x1, UnityEngine.Events.UnityAction onClick, float y0 = 0.10f, float y1 = 0.36f,
            int labelSize = 32, bool compact = false)
        {
            var rt = UIFactory.Place(parent, name, x0, y0, x1, y1);
            var artTex = LoadButtonArt(name, label);

            var faceRt = UIFactory.Place(rt, "face", 0f, 0f, 1f, 1f);
            Button btn;

            if (artTex != null)
            {
                var fit = faceRt.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = (float)artTex.width / Mathf.Max(1, artTex.height);

                var raw = faceRt.gameObject.AddComponent<RawImage>();
                raw.texture = artTex;
                raw.color = Color.white;
                raw.raycastTarget = true;

                btn = faceRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = raw;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(onClick);
            }
            else
            {
                var face = faceRt.gameObject.AddComponent<Image>();
                face.sprite = UIFactory.GlossyButtonSprite(color);
                face.type = Image.Type.Simple;
                face.color = Color.white;

                btn = faceRt.gameObject.AddComponent<Button>();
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
            }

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
            int role = Mathf.Clamp(GameManager.I.selectedCharacter, 0, GameManager.RoleCount - 1);
            bool last = _level.level >= GameData.MaxLevels;
            var artTex = LoadScreenArt(role, _level.level, "win");

            if (artTex != null)
            {
                var card = BuildFittedArtCard(artTex);

                // 3 stars (earned = glossy golden star, unearned = soft gray star)
                var starRow = UIFactory.Place(card, "stars", 0.360f, 0.560f, 0.640f, 0.695f);
                for (int i = 0; i < 3; i++)
                {
                    var sr = UIFactory.Place(starRow, "s" + i, i / 3f + 0.03f, 0.04f, (i + 1) / 3f - 0.03f, 0.96f);
                    var si = sr.gameObject.AddComponent<Image>();
                    bool got = i < earned;
                    si.sprite = got ? UIFactory.GlossyStarSprite(128) : UIFactory.PuffyStarMaskSprite(128);
                    si.preserveAspect = true;
                    si.raycastTarget = false;
                    si.color = got ? Color.white : new Color(0.80f, 0.84f, 0.88f, 1f);
                }

                // Wasted liters value placed cleanly on the left side of the baked "المياه المهدورة:" pill
                bool lowerPill = role == 0 && (_level.level == 1 || _level.level == 2 || _level.level == 4);
                var wValRt = lowerPill
                    ? UIFactory.Place(card, "wval", 0.315f, 0.429f, 0.448f, 0.509f)
                    : UIFactory.Place(card, "wval", 0.315f, 0.460f, 0.448f, 0.540f);
                var wVal = UIFactory.Label(wValRt, "x", waste.ToString("0.0") + " لتر", 28, new Color(0.06f, 0.22f, 0.42f), TextAnchor.MiddleRight);
                wVal.fontStyle = FontStyle.Bold;
                wVal.resizeTextForBestFit = true; wVal.resizeTextMinSize = 16; wVal.resizeTextMaxSize = 30;
                wVal.raycastTarget = false;

                if (last)
                {
                    // All 4 roles' level 5 art includes "... مجموع نجومك:"; place total right beside the colon.
                    var totNumRt = role == 1
                        ? UIFactory.Place(card, "totNum", 0.290f, 0.332f, 0.344f, 0.378f)
                        : UIFactory.Place(card, "totNum", 0.275f, 0.304f, 0.391f, 0.359f);
                    var tnl = UIFactory.Label(totNumRt, "x", GameManager.I.TotalStars() + "/15", 22, new Color(0.60f, 0.38f, 0.05f), TextAnchor.MiddleRight);
                    tnl.fontStyle = FontStyle.Bold;
                    tnl.resizeTextForBestFit = true; tnl.resizeTextMinSize = 14; tnl.resizeTextMaxSize = 24;
                    tnl.raycastTarget = false;
                }

                MakeResultButton(card, "n", last ? "من الأول" : "المستوى التالي", new Color(0.13f, 0.78f, 0.34f), 0, 0.308f, 0.436f, () =>
                {
                    if (last) { GameManager.I.currentLevel = 1; GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"); }
                    else GameManager.I.NextLevelOrMenu();
                }, 0.094f, 0.314f, 30);
                MakeResultButton(card, "m", "القائمة", new Color(0.10f, 0.47f, 1.00f), 1, 0.436f, 0.564f, () => GameManager.I.GoToMenu(), 0.094f, 0.314f, 30);
                MakeResultButton(card, "r", "إعادة", new Color(0.66f, 0.28f, 0.98f), 2, 0.564f, 0.692f, () => GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"), 0.094f, 0.314f, 30);
                UISoundManager.HookAllStatic();
                return;
            }

            // Fallback (Collector role) with matching splash + wooden banner design
            var cardFb = BuildSplashCardBase(0.08f, 0.06f, 0.92f, 0.89f, "برافو! صلحت العطل!", new Color(0.05f, 0.24f, 0.52f), true);

            var starRowFb = UIFactory.Place(cardFb, "stars", 0.34f, 0.64f, 0.72f, 0.80f);
            for (int i = 0; i < 3; i++)
            {
                var sr = UIFactory.Place(starRowFb, "s" + i, i / 3f + 0.03f, 0.04f, (i + 1) / 3f - 0.03f, 0.96f);
                var si = sr.gameObject.AddComponent<Image>();
                bool got = i < earned;
                si.sprite = got ? UIFactory.GlossyStarSprite(128) : UIFactory.PuffyStarMaskSprite(128);
                si.preserveAspect = true;
                si.raycastTarget = false;
                si.color = got ? Color.white : new Color(0.80f, 0.84f, 0.88f, 1f);
            }

            var wChipRt = UIFactory.Place(cardFb, "wchip", 0.31f, 0.53f, 0.80f, 0.62f);
            var wChip = wChipRt.gameObject.AddComponent<Image>();
            wChip.sprite = UIFactory.RoundedSprite(24);
            wChip.type = Image.Type.Sliced;
            wChip.color = new Color(0.68f, 0.89f, 0.98f, 0.92f);
            wChip.raycastTarget = false;
            var wl = UIFactory.Label(wChipRt, "x", "المياه المهدورة: " + waste.ToString("0.0") + " لتر", 28, new Color(0.06f, 0.24f, 0.46f));
            wl.fontStyle = FontStyle.Bold;
            wl.resizeTextForBestFit = true; wl.resizeTextMinSize = 16; wl.resizeTextMaxSize = 28;

            var eRt = UIFactory.Place(cardFb, "e", 0.29f, 0.41f, 0.92f, 0.51f);
            var el = UIFactory.Label(eRt, "x", StripEmoji(correct.explanation), 24, new Color(0.10f, 0.24f, 0.42f));
            el.fontStyle = FontStyle.Bold;
            el.resizeTextForBestFit = true; el.resizeTextMinSize = 15; el.resizeTextMaxSize = 24;

            if (last)
            {
                var totRt = UIFactory.Place(cardFb, "tot", 0.30f, 0.35f, 0.90f, 0.40f);
                var tl = UIFactory.Label(totRt, "x", "خلصت كل مستويات " + GameManager.CharacterNames[role] + "! مجموع نجومك: " + GameManager.I.TotalStars() + "/15", 22, new Color(0.60f, 0.38f, 0.05f));
                tl.fontStyle = FontStyle.Bold;
                tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 14; tl.resizeTextMaxSize = 22;
            }

            MakeResultButton(cardFb, "n", last ? "من الأول" : "المستوى التالي", new Color(0.13f, 0.78f, 0.34f), 0, 0.320f, 0.465f, () =>
            {
                if (last) { GameManager.I.currentLevel = 1; GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"); }
                else GameManager.I.NextLevelOrMenu();
            }, 0.095f, 0.325f, 30);
            MakeResultButton(cardFb, "m", "القائمة", new Color(0.10f, 0.47f, 1.00f), 1, 0.495f, 0.640f, () => GameManager.I.GoToMenu(), 0.095f, 0.325f, 30);
            MakeResultButton(cardFb, "r", "إعادة", new Color(0.66f, 0.28f, 0.98f), 2, 0.670f, 0.815f, () => GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"), 0.095f, 0.325f, 30);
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
            int role = Mathf.Clamp(GameManager.I.selectedCharacter, 0, GameManager.RoleCount - 1);
            var artTex = LoadScreenArt(role, _level.level, "lose");
            if (artTex != null)
            {
                var card = BuildFittedArtCard(artTex);
                MakeResultButton(card, "r", "حاول تاني", new Color(0.13f, 0.78f, 0.34f), 2, 0.372f, 0.500f, () => GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"), 0.145f, 0.365f, 32);
                MakeResultButton(card, "m", "القائمة", new Color(0.10f, 0.47f, 1.00f), 1, 0.500f, 0.628f, () => GameManager.I.GoToMenu(), 0.145f, 0.365f, 32);
                UISoundManager.HookAllStatic();
                return;
            }

            // Fallback (Collector role) with matching splash + wooden banner design
            var fallbackCard = BuildSplashCardBase(0.10f, 0.08f, 0.90f, 0.88f, "انتهت اللعبة!", new Color(0.78f, 0.14f, 0.10f), true);

            var bRt = UIFactory.Place(fallbackCard, "b", 0.30f, 0.44f, 0.91f, 0.74f);
            var bl = UIFactory.Label(bRt, "x", "وصل هدر المياه 25 لتر قبل ما تصلح العطل.\nالمرة الجاية اتبع الأسهم أسرع!", 28, new Color(0.08f, 0.22f, 0.42f));
            bl.fontStyle = FontStyle.Bold;
            bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 18; bl.resizeTextMaxSize = 28;

            MakeResultButton(fallbackCard, "r", "حاول تاني", new Color(0.13f, 0.78f, 0.34f), 2, 0.360f, 0.515f, () => GameManager.LoadSceneSmart(GameManager.SceneGame, "Assets/Scenes/Game.unity"), 0.100f, 0.330f, 32);
            MakeResultButton(fallbackCard, "m", "القائمة", new Color(0.10f, 0.47f, 1.00f), 1, 0.555f, 0.710f, () => GameManager.I.GoToMenu(), 0.100f, 0.330f, 32);
            UISoundManager.HookAllStatic();
        }

        // ---------------- main loop ----------------

        void Update()
        {
            if (_level == null) return;

            if (running && !over && _player != null)
            {
                waste += _level.wastePerSecond * _city.wasteScale * sideMissionRateMultiplier * Time.deltaTime;
                if (waste >= GameData.WasteLimit) { waste = GameData.WasteLimit; GameOver(); }

                _arrowTimer -= Time.deltaTime;
                if (_arrowTimer <= 0f) { _arrowTimer = 0.5f; RefreshArrows(); CheckWrongWay(); }

                Vector3 flat = _player.position - _faultPos; flat.y = 0;
                if (flat.magnitude <= _reachedRadius)
                    ShowChoices();
            }

            if (_wasteText != null)
            {
                ArabicText.Set(_wasteText, "الهدر: " + waste.ToString("0.0") + " / 25 لتر");
                _wasteText.color = waste > 18f ? new Color(1f, 0.48f, 0.40f) : Color.white;
            }
            if (_wasteBarFill != null)
            {
                float ratio = Mathf.Clamp01(waste / GameData.WasteLimit);
                var rt = _wasteBarFill.rectTransform;
                rt.anchorMax = new Vector2(ratio, 1f);
                _wasteBarFill.color = ratio > 0.72f
                    ? new Color(0.96f, 0.24f, 0.20f, 1f)
                    : ratio > 0.48f
                        ? new Color(1.00f, 0.66f, 0.12f, 1f)
                        : new Color(0.18f, 0.84f, 1f, 1f);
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

        RectTransform MakeSpeechCloud(Transform parent, string name, string msg, Color textCol, Color bgTint, out Text label)
        {
            var rt = UIFactory.Sub(parent, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(460f, 240f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpeechCloudSprite();
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.color = bgTint;
            bg.raycastTarget = false;

            var msgRt = UIFactory.Place(rt, "msg", 0.18f, 0.31f, 0.82f, 0.72f);
            label = UIFactory.Label(msgRt, "t", msg, 22, textCol, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = 24;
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

        public static Sprite SpeechCloudSprite(int w = 400, int h = 210)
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

    // Tap-to-sprint circular button (bottom-right):
    // 5 seconds active speed boost with a shrinking green outer ring,
    // followed by a 10-second recharge cooldown before it can be used again.
    public class SpeedHoldButton : MonoBehaviour, IPointerDownHandler
    {
        const float ActiveDuration = 5.0f;
        const float CooldownDuration = 10.0f;

        static readonly Color IdleCol = new Color(0.10f, 0.55f, 0.95f, 0.92f);
        static readonly Color ActiveCol = new Color(0.09f, 0.70f, 0.34f, 0.96f);
        static readonly Color CooldownCol = new Color(0.34f, 0.44f, 0.56f, 0.85f);
        static readonly Color GreenRingCol = new Color(0.16f, 0.94f, 0.38f, 1f);
        static readonly Color RechargeRingCol = new Color(0.48f, 0.78f, 1.00f, 0.82f);

        enum BoostState { Ready, Active, Cooldown }

        BoostState _state = BoostState.Ready;
        float _timer;

        Image _face;
        Image _bolt;
        Image _ringTrack;
        Image _timerRing;
        Text _lbl;
        RectTransform _rt;

        public static SpeedHoldButton Create(Transform canvasRoot)
        {
            var slotRt = UIFactory.Place(canvasRoot, "SpeedSlot", 0.815f, 0.055f, 0.960f, 0.265f);
            var btnRt = UIFactory.Root(slotRt, "SpeedBtn");
            var fitter = btnRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;

            // Outer ring track & radial progress ring wrapping around the button
            var ringSp = RadialRingSprite(160, 0.10f);
            var trackRt = UIFactory.Sub(btnRt, "RingTrack", new Vector2(-0.11f, -0.11f), new Vector2(1.11f, 1.11f), Vector2.zero, Vector2.zero);
            var trackImg = trackRt.gameObject.AddComponent<Image>();
            trackImg.sprite = ringSp;
            trackImg.color = new Color(0.04f, 0.14f, 0.28f, 0.45f);
            trackImg.raycastTarget = false;
            trackImg.gameObject.SetActive(false);

            var timerRt = UIFactory.Sub(btnRt, "TimerRing", new Vector2(-0.11f, -0.11f), new Vector2(1.11f, 1.11f), Vector2.zero, Vector2.zero);
            var timerImg = timerRt.gameObject.AddComponent<Image>();
            timerImg.sprite = ringSp;
            timerImg.type = Image.Type.Filled;
            timerImg.fillMethod = Image.FillMethod.Radial360;
            timerImg.fillOrigin = (int)Image.Origin360.Top;
            timerImg.fillClockwise = true;
            timerImg.fillAmount = 1f;
            timerImg.color = GreenRingCol;
            timerImg.raycastTarget = false;
            timerImg.gameObject.SetActive(false);

            var face = UIFactory.Img(btnRt, "face", UIFactory.RoundedSprite(64, 128), IdleCol, false);
            face.type = Image.Type.Simple;
            face.raycastTarget = true;

            var ring = UIFactory.Img(btnRt, "ring", UIFactory.RoundedBorderSprite(64, 5, 128),
                new Color(1f, 1f, 1f, 0.85f), false);
            ring.type = Image.Type.Simple;
            ring.raycastTarget = false;

            var boltRt = UIFactory.Place(btnRt, "bolt", 0.28f, 0.44f, 0.72f, 0.85f);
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
            sb._bolt = bolt;
            sb._ringTrack = trackImg;
            sb._timerRing = timerImg;
            sb._lbl = lbl;
            sb._rt = btnRt;
            PlayerController3D.SpeedButtonHeld = false;
            PlayerController3D.SpeedControlledByTimer = true;
            sb.ApplyReadyVisual();
            return sb;
        }

        static Sprite _ringSprite;
        static Sprite RadialRingSprite(int size = 160, float thickness = 0.10f)
        {
            if (_ringSprite != null) return _ringSprite;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];

            float outerR = 0.49f;
            float innerR = outerR - thickness;
            float aa = 1.5f / size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = (x + 0.5f) / size - 0.5f;
                    float fy = (y + 0.5f) / size - 0.5f;
                    float d = Mathf.Sqrt(fx * fx + fy * fy);
                    float outerA = Mathf.Clamp01((outerR - d) / aa + 0.5f);
                    float innerA = Mathf.Clamp01((d - innerR) / aa + 0.5f);
                    float a = Mathf.Min(outerA, innerA);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _ringSprite.name = "SWG_SpeedTimerRing";
            return _ringSprite;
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

        void TryActivate()
        {
            if (_state != BoostState.Ready) return;
            _state = BoostState.Active;
            _timer = ActiveDuration;
            PlayerController3D.SpeedButtonHeld = true;
            if (_ringTrack != null) _ringTrack.gameObject.SetActive(true);
            if (_timerRing != null)
            {
                _timerRing.gameObject.SetActive(true);
                _timerRing.color = GreenRingCol;
                _timerRing.fillAmount = 1f;
            }
            if (_face != null) _face.color = ActiveCol;
            if (_bolt != null) _bolt.color = Color.white;
            if (_rt != null) _rt.localScale = Vector3.one * 1.05f;
        }

        void ApplyReadyVisual()
        {
            if (_ringTrack != null) _ringTrack.gameObject.SetActive(false);
            if (_timerRing != null) _timerRing.gameObject.SetActive(false);
            if (_face != null) _face.color = IdleCol;
            if (_bolt != null) _bolt.color = Color.white;
            if (_rt != null) _rt.localScale = Vector3.one;
            if (_lbl != null) ArabicText.Set(_lbl, "سرعة");
        }

        void Update()
        {
            if (_state == BoostState.Ready)
            {
                if (Input.GetKeyDown(KeyCode.Space)) TryActivate();
                return;
            }

            _timer -= Time.deltaTime;
            if (_state == BoostState.Active)
            {
                if (_timer <= 0f)
                {
                    _state = BoostState.Cooldown;
                    _timer = CooldownDuration;
                    PlayerController3D.SpeedButtonHeld = false;
                    if (_face != null) _face.color = CooldownCol;
                    if (_bolt != null) _bolt.color = new Color(1f, 1f, 1f, 0.45f);
                    if (_rt != null) _rt.localScale = Vector3.one * 0.94f;
                    if (_timerRing != null)
                    {
                        _timerRing.color = RechargeRingCol;
                        _timerRing.fillAmount = 0f;
                    }
                    if (_lbl != null) _lbl.text = Mathf.CeilToInt(_timer).ToString();
                }
                else
                {
                    if (_timerRing != null) _timerRing.fillAmount = Mathf.Clamp01(_timer / ActiveDuration);
                    if (_lbl != null) _lbl.text = Mathf.CeilToInt(_timer).ToString();
                }
            }
            else if (_state == BoostState.Cooldown)
            {
                if (_timer <= 0f)
                {
                    _state = BoostState.Ready;
                    _timer = 0f;
                    ApplyReadyVisual();
                }
                else
                {
                    if (_timerRing != null) _timerRing.fillAmount = 1f - Mathf.Clamp01(_timer / CooldownDuration);
                    if (_lbl != null) _lbl.text = Mathf.CeilToInt(_timer).ToString();
                }
            }
        }

        public void OnPointerDown(PointerEventData e) { TryActivate(); }
        void OnDisable() { PlayerController3D.SpeedButtonHeld = false; }
        void OnDestroy() { PlayerController3D.SpeedButtonHeld = false; PlayerController3D.SpeedControlledByTimer = false; }
        void OnApplicationFocus(bool hasFocus) { if (!hasFocus && _state != BoostState.Active) PlayerController3D.SpeedButtonHeld = false; }
    }
}
