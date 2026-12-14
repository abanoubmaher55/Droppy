using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Roadside side missions for levels 3, 4 and 5:
    // - 2 distinct missions per level
    // - Different situations & advice across levels 3, 4, 5 and across all 4 roles
    // - No cloud on approach; pressing تفاعل (or E) opens a large 6-second advice cloud.
    public class SideMissionDirector : MonoBehaviour
    {
        public class Mission
        {
            public int role;                 // 0..3
            public int level;                // 3, 4 or 5
            public float at;                 // 0..1 along the walking route from spawn to fault
            public int side;                 // +1 = right of walking direction, -1 = left
            public SideMissionKind kind;     // 3D visual situation attached to the NPC
            public string advice;            // cloud above the player right after interacting
        }

        // 4 roles x 3 levels (3, 4, 5) x 2 unique missions per level = 24 missions.
        // No character sees the same situation twice across levels 3, 4, and 5.
        static readonly Mission[] All =
        {
            // ==================== ROLE 0: الفني (Technician) ====================
            new Mission { role = 0, level = 3, at = 0.34f, side = +1, kind = SideMissionKind.LeakingTap,
                advice = "قفلت الحنفية وغيرت الجلدة!\nنقطة كل ثانية بتهدر لترات كل يوم" },
            new Mission { role = 0, level = 3, at = 0.72f, side = -1, kind = SideMissionKind.BrokenPipeLeak,
                advice = "ركبت قفيز إحكام ع الماسورة!\nالإصلاح السريع بيوقف التسريب فوراً" },

            new Mission { role = 0, level = 4, at = 0.34f, side = -1, kind = SideMissionKind.CarWashHose,
                advice = "جردل وإسفنجة يكفوا لغسيل العربية!\nالخرطوم بيهدر عشرات اللترات" },
            new Mission { role = 0, level = 4, at = 0.72f, side = +1, kind = SideMissionKind.MeterValveLeak,
                advice = "ربطت محبس صندوق العداد بالمفتاح!\nصيانة صغيرة بتمنع هدر كبير" },

            new Mission { role = 0, level = 5, at = 0.34f, side = +1, kind = SideMissionKind.OverflowingBucket,
                advice = "قفلت المحبس قبل ما البرميل يطفح!\nمتسيبش الميه مفتوحة وتمشي" },
            new Mission { role = 0, level = 5, at = 0.72f, side = -1, kind = SideMissionKind.StreetHose,
                advice = "المكنسة تنضف الشارع من غير نقطة ميه!\nرش الأسفلت بالخرطوم هدر كبير" },

            // ==================== ROLE 1: الكيميائي (Chemist) ====================
            new Mission { role = 1, level = 3, at = 0.34f, side = +1, kind = SideMissionKind.SoapOrChemSpill,
                advice = "بلاش نرمي المنظفات في بالوعة الشارع!\nالمواد الكيميائية بتلوث الميه" },
            new Mission { role = 1, level = 3, at = 0.72f, side = -1, kind = SideMissionKind.OverflowingBucket,
                advice = "خلط الصابون في برميل بيطفح بيهدر ميه نضيفة!\nاستخدم كمية محددة وبس" },

            new Mission { role = 1, level = 4, at = 0.34f, side = -1, kind = SideMissionKind.GardenOverwater,
                advice = "الميه الراكدة الكتير حول الزرع بتجمع طحالب!\nاسقي على قد احتياج الجذور" },
            new Mission { role = 1, level = 4, at = 0.72f, side = +1, kind = SideMissionKind.LeakingTap,
                advice = "الميه المعقمة بتمر بمراحل تنقية غالية!\nقفلت الحنفية عشان نحافظ عليها" },

            new Mission { role = 1, level = 5, at = 0.34f, side = +1, kind = SideMissionKind.BrokenPipeLeak,
                advice = "الماسورة المكسورة بتدخل تراب وتلوث في الخط!\nعزلنا التسريب لحماية نقاء الميه" },
            new Mission { role = 1, level = 5, at = 0.72f, side = -1, kind = SideMissionKind.CarWashHose,
                advice = "رغاوي الصابون مع الخرطوم بتلوث الشارع!\nجردل صغير أوفر وأنضف للبيئة" },

            // ==================== ROLE 2: محصل المياه (Water Collector) ====================
            new Mission { role = 2, level = 3, at = 0.34f, side = +1, kind = SideMissionKind.MeterValveLeak,
                advice = "العداد بيلف ع الفاضي بسبب تسريب في المحبس!\nقفلناه ووفرنا الفاتورة" },
            new Mission { role = 2, level = 3, at = 0.72f, side = -1, kind = SideMissionKind.StreetHose,
                advice = "رش الشارع بالخرطوم بيزود قراءة العداد!\nوفر ميتك وفلوسك" },

            new Mission { role = 2, level = 4, at = 0.34f, side = -1, kind = SideMissionKind.OverflowingBucket,
                advice = "نسيان الحنفية ع البرميل بيطفح ويضيع ميه مدفوعة!\nخليك صاحي لاستهلاك العداد" },
            new Mission { role = 2, level = 4, at = 0.72f, side = +1, kind = SideMissionKind.CarWashHose,
                advice = "غسيل العربية بالخرطوم بيصرف 100 لتر!\nجردل واحد أرخص وأوفر بكتير" },

            new Mission { role = 2, level = 5, at = 0.34f, side = +1, kind = SideMissionKind.LeakingTap,
                advice = "الحنفية العمومية ملك للكل!\nقفلناها عشان كل نقطة بتتحسب في الشبكة" },
            new Mission { role = 2, level = 5, at = 0.72f, side = -1, kind = SideMissionKind.GardenOverwater,
                advice = "سقي الجنينة بالنهار بيرفع فاتورة الحي كله!\nاسقي الصبح بدري وبانتظام" },

            // ==================== ROLE 3: مهندس المياه (Water Engineer) ====================
            new Mission { role = 3, level = 3, at = 0.34f, side = +1, kind = SideMissionKind.BrokenPipeLeak,
                advice = "كسر فرعي بيقلل ضغط الشبكة!\nعزلنا التسريب بحلقة إحكام هندسية" },
            new Mission { role = 3, level = 3, at = 0.72f, side = -1, kind = SideMissionKind.GardenOverwater,
                advice = "الري بالتنقيط أوفر بكتير من الغمر!\nالشمس بتبخر نص الميه في الحر" },

            new Mission { role = 3, level = 4, at = 0.34f, side = -1, kind = SideMissionKind.MeterValveLeak,
                advice = "ظبطنا محبس التوزيع الفرعي!\nضغط الميه رجع مستقر لكل العمارات" },
            new Mission { role = 3, level = 4, at = 0.72f, side = +1, kind = SideMissionKind.StreetHose,
                advice = "رش الشارع بيضيع ضغط المحطة الرئيسية!\nنحافظ على ميه الشرب للبيوت" },

            new Mission { role = 3, level = 5, at = 0.34f, side = +1, kind = SideMissionKind.SoapOrChemSpill,
                advice = "منعنا صرف الملوثات جنب خط الميه الرئيسي!\nسلامة الشبكة مسؤوليتنا كلنا" },
            new Mission { role = 3, level = 5, at = 0.72f, side = -1, kind = SideMissionKind.CarWashHose,
                advice = "غسيل العربيات بالخرطوم بيهدر 80% زيادة!\nاستخدام الجردل بيحمي مواردنا" },
        };

        // ---- tuning ----
        public float litersSaved = 3f;          // litres taken off the counter per mission
        public float rateFactor = 0.7f;         // waste rate is multiplied by this per mission
        public float interactRange = 5.5f;      // the تفاعل button shows inside this distance
        public float interactHysteresis = 6.2f; // and stays until here, so the button can't flicker
        public float adviceDuration = 4.0f;     // how long the post-interact advice cloud stays visible

        GameplayController _gc;
        CityResult _city;
        Droppy3D _droppy;
        Camera _cam;
        Transform _player;
        Transform _canvas;
        Vector3 _faultPos;
        int _level;
        int _role;

        readonly List<NpcWalker> _crowd = new List<NpcWalker>();
        readonly List<NpcWalker> _claimed = new List<NpcWalker>();
        readonly List<WaterSprayerNPC> _npcs = new List<WaterSprayerNPC>();
        readonly List<Mission> _missions = new List<Mission>();
        int _nearIdx = -1;
        float _rate = 1f;

        RectTransform _adviceCloud; Text _adviceLabel;
        RectTransform _praiseCloud; Text _praiseLabel;
        RectTransform _interactBtn;
        float _adviceTimer, _praiseDelay, _praiseTimer;

        public static SideMissionDirector Create(GameplayController gc, CityResult city, Vector3 faultPos,
                                                 Transform player, Droppy3D droppy, LevelData level,
                                                 Transform canvas, Camera cam)
        {
            if (gc == null || city == null || level == null || canvas == null) return null;

            int role = GameManager.I != null ? Mathf.Clamp(GameManager.I.selectedCharacter, 0, GameManager.RoleCount - 1) : 0;

            bool anyOnThisLevel = false;
            for (int i = 0; i < All.Length; i++)
                if (All[i].role == role && All[i].level == level.level) { anyOnThisLevel = true; break; }
            if (!anyOnThisLevel) return null;

            var dir = gc.gameObject.AddComponent<SideMissionDirector>();
            dir._gc = gc;
            dir._city = city;
            dir._faultPos = faultPos;
            dir._player = player;
            dir._droppy = droppy;
            dir._canvas = canvas;
            dir._cam = cam != null ? cam : Camera.main;
            dir._level = level.level;
            dir._role = role;
            dir.SpawnMissions();
            dir.BuildUi();
            return dir;
        }

        // ---------------- spawning ----------------

        void SpawnMissions()
        {
            _crowd.Clear();
            _claimed.Clear();
            _npcs.Clear();
            _missions.Clear();
            if (_city.graph == null) return;

            var walkers = Object.FindObjectsByType<NpcWalker>(FindObjectsSortMode.None);
            for (int i = 0; i < walkers.Length; i++)
                if (walkers[i] != null) _crowd.Add(walkers[i]);
            if (_crowd.Count == 0) return;

            var from = _city.graph.Nearest(_city.spawn);
            var to = _city.graph.Nearest(_faultPos);
            var path = _city.graph.Path(from, to);
            if (path == null || path.Count < 2) return;

            for (int i = 0; i < All.Length; i++)
            {
                var m = All[i];
                if (m.role != _role || m.level != _level) continue;

                Vector3 onRoute, dir;
                if (!PointOnRoute(path, m.at, out onRoute, out dir)) continue;

                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                float side = m.side >= 0 ? 1f : -1f;
                Vector3 spot = onRoute + right * ((_city.roadHalfWidth + 1.5f) * side);
                spot.y = _city.sidewalkY;

                if ((spot - _faultPos).sqrMagnitude < 36f) continue;
                if ((spot - _city.spawn).sqrMagnitude < 36f) continue;

                var walker = BorrowWalker(spot, -right * side);
                if (walker == null) continue;

                var npc = WaterSprayerNPC.Attach(walker.transform, m.kind);
                if (npc == null) continue;
                walker.name = "SideMission_r" + m.role + "_l" + m.level + "_" + (_missions.Count + 1);

                _npcs.Add(npc);
                _missions.Add(m);
            }
        }

        NpcWalker BorrowWalker(Vector3 spot, Vector3 faceDir)
        {
            NpcWalker best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _crowd.Count; i++)
            {
                var w = _crowd[i];
                if (w == null || _claimed.Contains(w)) continue;
                float d = Flat(w.transform.position, spot);
                if (d < bestDist) { bestDist = d; best = w; }
            }
            if (best == null) return null;
            _claimed.Add(best);

            best.enabled = false;
            var rig = best.GetComponentInChildren<CharacterRig>();
            if (rig != null) rig.SetSpeed(0f);

            best.transform.position = spot;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.001f)
                best.transform.rotation = Quaternion.LookRotation(faceDir.normalized);
            return best;
        }

        static bool PointOnRoute(List<RoadNode> path, float t, out Vector3 pos, out Vector3 dir)
        {
            pos = Vector3.zero;
            dir = Vector3.forward;
            if (path == null || path.Count < 2) return false;

            float total = 0f;
            for (int i = 0; i < path.Count - 1; i++) total += Flat(path[i].pos, path[i + 1].pos);
            if (total < 0.01f) return false;

            float want = Mathf.Clamp(t, 0.14f, 0.86f) * total;
            float acc = 0f;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 a = path[i].pos;
                Vector3 b = path[i + 1].pos;
                float len = Flat(a, b);
                if (acc + len >= want || i == path.Count - 2)
                {
                    float u = len > 0.001f ? Mathf.Clamp01((want - acc) / len) : 0.5f;
                    pos = Vector3.Lerp(a, b, u);
                    dir = b - a;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                    dir.Normalize();
                    return true;
                }
                acc += len;
            }
            return false;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ---------------- UI ----------------

        void BuildUi()
        {
            if (_canvas == null) return;

            _adviceCloud = MakeSpeechCloud(_canvas, "SideMissionAdviceCloud",
                new Vector2(640f, 340f), new Color(0.06f, 0.40f, 0.72f), new Color(0.96f, 0.99f, 1f),
                24, 15, 26, out _adviceLabel);
            _praiseCloud = MakeSpeechCloud(_canvas, "SideMissionPraiseCloud",
                new Vector2(520f, 275f), new Color(0.06f, 0.56f, 0.24f), new Color(0.95f, 1f, 0.96f),
                22, 14, 24, out _praiseLabel);
            SetLabel(_praiseLabel, PraiseText());

            var interactTex = Resources.Load<Texture2D>("Art/level_screens/buttons/side-massion");
            if (interactTex != null)
            {
                _interactBtn = UIFactory.Place(_canvas, "SideMissionInteractBtn", 0.815f, 0.295f, 0.960f, 0.485f);
                var faceRt = UIFactory.Root(_interactBtn, "face");
                var fit = faceRt.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = (float)interactTex.width / Mathf.Max(1, interactTex.height);
                var raw = faceRt.gameObject.AddComponent<RawImage>();
                raw.texture = interactTex;
                raw.color = Color.white;
                raw.raycastTarget = true;
                var btn = faceRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = raw;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(OnInteractButton);
            }
            else
            {
                _interactBtn = UIFactory.Place(_canvas, "SideMissionInteractBtn", 0.80f, 0.295f, 0.975f, 0.405f);
                var face = _interactBtn.gameObject.AddComponent<Image>();
                face.sprite = UIFactory.GlossyButtonSprite(new Color(0.11f, 0.74f, 0.34f));
                face.type = Image.Type.Simple;
                face.color = Color.white;
                var btn = _interactBtn.gameObject.AddComponent<Button>();
                btn.targetGraphic = face;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(OnInteractButton);
                var lbl = UIFactory.Label(_interactBtn, "t", "تفاعل", 30, Color.white, TextAnchor.MiddleCenter);
                lbl.fontStyle = FontStyle.Bold;
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 18;
                lbl.resizeTextMaxSize = 30;
                lbl.raycastTarget = false;
            }
            _interactBtn.gameObject.AddComponent<ButtonHover>().hoverScale = 1.08f;
            _interactBtn.gameObject.SetActive(false);
            UISoundManager.HookAllStatic();
        }

        string PraiseText()
        {
            int litres = Mathf.RoundToInt(litersSaved);
            int pct = Mathf.RoundToInt((1f - rateFactor) * 100f);
            return "عاش! وفرت " + litres + " لترات\nومعدل الهدر قل " + pct + "%!";
        }

        RectTransform MakeSpeechCloud(Transform parent, string name, Vector2 size, Color textCol, Color bgTint,
            int fontSize, int minSize, int maxSize, out Text label)
        {
            var rt = UIFactory.Sub(parent, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = size;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = GameplayController.SpeechCloudSprite();
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.color = bgTint;
            bg.raycastTarget = false;

            var msgRt = UIFactory.Place(rt, "msg", 0.18f, 0.31f, 0.82f, 0.72f);
            label = UIFactory.Label(msgRt, "t", "", fontSize, textCol, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.lineSpacing = 1.15f;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minSize;
            label.resizeTextMaxSize = maxSize;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;

            rt.gameObject.SetActive(false);
            return rt;
        }

        static void SetLabel(Text t, string s)
        {
            if (t != null) ArabicText.Set(t, s);
        }

        void TrackCloud(RectTransform cloud, Transform target, float yOffset, float fallbackX, float fallbackY)
        {
            if (cloud == null) return;
            float nx = fallbackX;
            float ny = fallbackY;
            if (target != null && _cam != null && Screen.width > 1 && Screen.height > 1)
            {
                Vector3 headWorld = target.position + Vector3.up * yOffset;
                Vector3 sp = _cam.WorldToScreenPoint(headWorld);
                if (sp.z > 0.1f)
                {
                    nx = Mathf.Clamp(sp.x / Screen.width, 0.18f, 0.82f);
                    ny = Mathf.Clamp(sp.y / Screen.height, 0.20f, 0.72f);
                }
            }
            var anc = new Vector2(nx, ny);
            cloud.anchorMin = anc;
            cloud.anchorMax = anc;
            cloud.anchoredPosition = Vector2.zero;
        }

        void ShowButton(bool on)
        {
            if (_interactBtn != null && _interactBtn.gameObject.activeSelf != on)
                _interactBtn.gameObject.SetActive(on);
        }

        // ---------------- interaction ----------------

        void Update()
        {
            if (_gc == null || _player == null) return;

            if (_gc.running && !_gc.over) TrackNearest();
            else { _nearIdx = -1; ShowButton(false); }

            UpdateAdviceCloud();
            UpdatePraiseCloud();
        }

        void TrackNearest()
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _npcs.Count; i++)
            {
                var npc = _npcs[i];
                if (npc == null || npc.interacted) continue;
                float d = Flat(_player.position, npc.transform.position);
                if (d < bestDist) { bestDist = d; best = i; }
            }

            if (_nearIdx >= 0 && _nearIdx < _npcs.Count)
            {
                var cur = _npcs[_nearIdx];
                if (cur != null && !cur.interacted)
                {
                    float d = Flat(_player.position, cur.transform.position);
                    if (d <= interactHysteresis && d <= bestDist + 1f) { best = _nearIdx; bestDist = d; }
                }
            }

            if (best < 0)
            {
                _nearIdx = -1;
                ShowButton(false);
                return;
            }

            _nearIdx = best;

            bool showBtn = _interactBtn != null && _interactBtn.gameObject.activeSelf
                ? bestDist <= interactHysteresis
                : bestDist <= interactRange;
            ShowButton(showBtn);

            if (showBtn && Input.GetKeyDown(KeyCode.E)) Interact(best);
        }

        void OnInteractButton()
        {
            if (_nearIdx >= 0) Interact(_nearIdx);
        }

        void Interact(int idx)
        {
            if (idx < 0 || idx >= _npcs.Count) return;
            var npc = _npcs[idx];
            if (npc == null || npc.interacted) return;

            npc.Interact(_player.position);
            _nearIdx = -1;
            ShowButton(false);

            _gc.waste = Mathf.Max(0f, _gc.waste - litersSaved);
            _rate *= rateFactor;
            _gc.sideMissionRateMultiplier = _rate;

            _adviceTimer = adviceDuration;
            SetLabel(_adviceLabel, _missions[idx].advice);
            if (_adviceCloud != null)
            {
                _adviceCloud.gameObject.SetActive(true);
                TrackCloud(_adviceCloud, _player, 2.85f, 0.42f, 0.56f);
            }
            _praiseDelay = adviceDuration;
            _praiseTimer = 2.8f;
        }

        void UpdateAdviceCloud()
        {
            if (_adviceTimer <= 0f) return;
            _adviceTimer -= Time.deltaTime;
            if (_adviceTimer <= 0f)
            {
                if (_adviceCloud != null) _adviceCloud.gameObject.SetActive(false);
            }
            else
            {
                TrackCloud(_adviceCloud, _player, 2.85f, 0.42f, 0.56f);
            }
        }

        void UpdatePraiseCloud()
        {
            if (_praiseDelay > 0f)
            {
                _praiseDelay -= Time.deltaTime;
                if (_praiseDelay <= 0f)
                {
                    if (_praiseCloud != null)
                    {
                        _praiseCloud.gameObject.SetActive(true);
                        TrackCloud(_praiseCloud, _droppy != null ? _droppy.transform : null, 1.15f, 0.66f, 0.56f);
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
                    TrackCloud(_praiseCloud, _droppy != null ? _droppy.transform : null, 1.15f, 0.66f, 0.56f);
                }
            }
        }

        public void HidePopups()
        {
            _adviceTimer = 0f;
            _praiseDelay = 0f;
            _praiseTimer = 0f;
            _nearIdx = -1;
            ShowButton(false);
            if (_adviceCloud != null) _adviceCloud.gameObject.SetActive(false);
            if (_praiseCloud != null) _praiseCloud.gameObject.SetActive(false);
        }
    }
}
