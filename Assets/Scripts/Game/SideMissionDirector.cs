using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Ten roadside "side missions", spread over levels 3, 4 and 5 and available to every
    // character. Same mechanic as the original Engineer level 3 sprayer: a neighbour is
    // wasting water on the street, walk up, read the tip, press تفاعل (or E) to advise
    // them. The spray stops, the puddle shrinks, litres come off the counter and the
    // waste rate drops for the rest of the level.
    //
    // The people doing it are not new characters: the director takes pedestrians that are
    // already walking around the city (NpcWalker), stops them where the mission sits and
    // hangs the hose and the spray on them.
    //
    // Nothing here needs wiring in the Inspector: GameplayController creates it once the
    // level and the crowd are built.
    public class SideMissionDirector : MonoBehaviour
    {
        public class Mission
        {
            public int level;      // 3, 4 or 5
            public float at;       // 0..1 along the walking route from the spawn to the fault
            public int side;       // +1 = right of the walking direction, -1 = left
            public string tip;     // cloud above the pedestrian when the player gets close
            public string advice;  // cloud above the player right after interacting
        }

        // ---- the ten missions -------------------------------------------------------
        // To move one, change its text, or add an eleventh, edit this table only.
        // A mission only spawns on its own level, so level 3 shows the first three,
        // level 4 the next three and level 5 the last four.
        static readonly Mission[] All =
        {
            // ---------------- level 3 ----------------
            new Mission
            {
                level = 3, at = 0.28f, side = +1,
                tip = "نصيحة: الخرطوم بيهدر مياه كتير!\nاقرب منها واضغط تفاعل",
                advice = "وفر المياه!\nرش الشارع بيهدر مياه كتير!"
            },
            new Mission
            {
                level = 3, at = 0.55f, side = -1,
                tip = "نصيحة: الحنفية اللي بتنقط\nبتهدر لترات كل يوم",
                advice = "قفل الحنفية كويس!\nقطرة كل ثانية = لترات كل يوم"
            },
            new Mission
            {
                level = 3, at = 0.80f, side = +1,
                tip = "نصيحة: غسيل العربية بالخرطوم\nبياخد مياه أكتر من اللازم",
                advice = "جردل ميه يكفي!\nالخرطوم بياخد مياه أكتر"
            },

            // ---------------- level 4 ----------------
            new Mission
            {
                level = 4, at = 0.22f, side = -1,
                tip = "نصيحة: سقي الزرع في الصبح\nبيوفر مياه كتير",
                advice = "اسقي الزرع بدري!\nالشمس بتبخر الميه"
            },
            new Mission
            {
                level = 4, at = 0.50f, side = +1,
                tip = "نصيحة: السيفون القديم\nبياخد مياه أكتر من اللازم",
                advice = "حط زجاجة في السيفون!\nهيوفر لترات كل يوم"
            },
            new Mission
            {
                level = 4, at = 0.78f, side = -1,
                tip = "نصيحة: سيب الحنفية مقفولة\nوإنت بتغسل سنانك",
                advice = "الحنفية المفتوحة\nبتهدر 6 لترات في الدقيقة"
            },

            // ---------------- level 5 ----------------
            new Mission
            {
                level = 5, at = 0.20f, side = +1,
                tip = "نصيحة: الميه اللي في الشارع\nمحدش بيستفيد منها",
                advice = "الميه في الشارع هدر!\nمحدش بيستفيد منها"
            },
            new Mission
            {
                level = 5, at = 0.42f, side = -1,
                tip = "نصيحة: ماسورة مكسورة تحت الأرض\nبتسرب مياه كتير",
                advice = "بلّغ عن التسريب!\nماسورة مكسورة = مياه ضايعة"
            },
            new Mission
            {
                level = 5, at = 0.62f, side = +1,
                tip = "نصيحة: الرش في الحر\nبيتبخر قبل ما يفيد",
                advice = "الرش الزيادة هدر!\nالميه بتتبخر في الشمس"
            },
            new Mission
            {
                level = 5, at = 0.82f, side = -1,
                tip = "نصيحة: كل قطرة بتفرق\nوفر من دلوقتي",
                advice = "كل قطرة بتفرق!\nوفر مياهك النهاردة"
            },
        };

        // ---- tuning (all of these are safe to change) -------------------------------
        public float litersSaved = 3f;          // litres taken off the counter per mission
        public float rateFactor = 0.7f;         // waste rate is multiplied by this per mission
        public float tipRange = 9f;             // the tip cloud shows inside this distance
        public float interactRange = 5.5f;      // the تفاعل button shows inside this distance
        public float interactHysteresis = 6.2f; // and stays until here, so the button can't flicker

        GameplayController _gc;
        CityResult _city;
        Droppy3D _droppy;
        Camera _cam;
        Transform _player;
        Transform _canvas;
        Vector3 _faultPos;
        int _level;

        readonly List<NpcWalker> _crowd = new List<NpcWalker>();
        readonly List<NpcWalker> _claimed = new List<NpcWalker>();
        readonly List<WaterSprayerNPC> _npcs = new List<WaterSprayerNPC>();
        readonly List<Mission> _missions = new List<Mission>();
        int _nearIdx = -1;
        float _rate = 1f;

        RectTransform _tipCloud;    Text _tipLabel;
        RectTransform _adviceCloud; Text _adviceLabel;
        RectTransform _praiseCloud; Text _praiseLabel;
        RectTransform _interactBtn;
        float _adviceTimer, _praiseDelay, _praiseTimer;

        public static SideMissionDirector Create(GameplayController gc, CityResult city, Vector3 faultPos,
                                                 Transform player, Droppy3D droppy, LevelData level,
                                                 Transform canvas, Camera cam)
        {
            if (gc == null || city == null || level == null || canvas == null) return null;

            bool anyOnThisLevel = false;
            for (int i = 0; i < All.Length; i++)
                if (All[i].level == level.level) { anyOnThisLevel = true; break; }
            if (!anyOnThisLevel) return null;   // levels 1 and 2 have no side missions

            var dir = gc.gameObject.AddComponent<SideMissionDirector>();
            dir._gc = gc;
            dir._city = city;
            dir._faultPos = faultPos;
            dir._player = player;
            dir._droppy = droppy;
            dir._canvas = canvas;
            dir._cam = cam != null ? cam : Camera.main;
            dir._level = level.level;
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

            // the pedestrians GameplayController already put on the streets
            var walkers = Object.FindObjectsByType<NpcWalker>(FindObjectsSortMode.None);
            for (int i = 0; i < walkers.Length; i++)
                if (walkers[i] != null) _crowd.Add(walkers[i]);
            if (_crowd.Count == 0) return;   // no crowd to borrow from, no side missions

            var from = _city.graph.Nearest(_city.spawn);
            var to = _city.graph.Nearest(_faultPos);
            var path = _city.graph.Path(from, to);
            if (path == null || path.Count < 2) return;

            for (int i = 0; i < All.Length; i++)
            {
                var m = All[i];
                if (m.level != _level) continue;

                Vector3 onRoute, dir;
                if (!PointOnRoute(path, m.at, out onRoute, out dir)) continue;

                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                float side = m.side >= 0 ? 1f : -1f;
                Vector3 spot = onRoute + right * ((_city.roadHalfWidth + 1.2f) * side);
                spot.y = _city.sidewalkY;

                // keep clear of the fault and the spawn point
                if ((spot - _faultPos).sqrMagnitude < 36f) continue;
                if ((spot - _city.spawn).sqrMagnitude < 36f) continue;

                var walker = BorrowWalker(spot, -right * side);
                if (walker == null) continue;

                var npc = WaterSprayerNPC.Attach(walker.transform);
                if (npc == null) continue;
                walker.name = "SideMission_" + m.level + "_" + (_missions.Count + 1);

                _npcs.Add(npc);
                _missions.Add(m);
            }
        }

        // Takes the pedestrian closest to the spot, stops them walking and stands them
        // there facing the street. Nobody new is created: it is one of the people who
        // were already crossing the city.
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

            best.enabled = false;   // stop the walk script so they stay put
            var rig = best.GetComponentInChildren<CharacterRig>();
            if (rig != null) rig.SetSpeed(0f);   // and stop the walk animation

            best.transform.position = spot;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.001f)
                best.transform.rotation = Quaternion.LookRotation(faceDir.normalized);
            return best;
        }

        // A point a fraction of the way along the road route, plus the walking direction
        // there. The ends are trimmed so nothing spawns on the spawn point or the fault.
        static bool PointOnRoute(List<RoadNode> path, float t, out Vector3 pos, out Vector3 dir)
        {
            pos = Vector3.zero;
            dir = Vector3.forward;
            if (path == null || path.Count < 2) return false;

            float total = 0f;
            for (int i = 0; i < path.Count - 1; i++) total += Flat(path[i].pos, path[i + 1].pos);
            if (total < 0.01f) return false;

            float want = Mathf.Clamp(t, 0.12f, 0.88f) * total;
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

            _tipCloud = MakeTipCloud(_canvas, "SideMissionTipCloud", out _tipLabel);
            _adviceCloud = MakeSpeechCloud(_canvas, "SideMissionAdviceCloud",
                new Color(0.06f, 0.42f, 0.72f), new Color(0.96f, 0.99f, 1f), out _adviceLabel);
            _praiseCloud = MakeSpeechCloud(_canvas, "SideMissionPraiseCloud",
                new Color(0.06f, 0.56f, 0.24f), new Color(0.95f, 1f, 0.96f), out _praiseLabel);
            SetLabel(_praiseLabel, PraiseText());

            // interact button in the same spot above the speed button the sprayer used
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
            _interactBtn.gameObject.AddComponent<ButtonHover>().hoverScale = 1.08f;
            _interactBtn.gameObject.SetActive(false);
        }

        string PraiseText()
        {
            int litres = Mathf.RoundToInt(litersSaved);
            int pct = Mathf.RoundToInt((1f - rateFactor) * 100f);
            return "عاش! وفرت " + litres + " لترات\nومعدل الهدر قل " + pct + "%!";
        }

        // Tip cloud above the pedestrian: same cloud shape as the others (the sprite is
        // cached at 400x210, so this keeps that aspect) but a little bigger and with a
        // tighter text box, so the tip stays inside the cloud instead of spilling out.
        RectTransform MakeTipCloud(Transform parent, string name, out Text label)
        {
            var rt = UIFactory.Sub(parent, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(420f, 220f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = GameplayController.SpeechCloudSprite();
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.color = new Color(1f, 0.97f, 0.86f);
            bg.raycastTarget = false;

            var msgRt = UIFactory.Place(rt, "msg", 0.12f, 0.24f, 0.88f, 0.80f);
            label = UIFactory.Label(msgRt, "t", "", 26, new Color(0.35f, 0.20f, 0.02f), TextAnchor.MiddleCenter);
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

        RectTransform MakeSpeechCloud(Transform parent, string name, Color textCol, Color bgTint, out Text label)
        {
            var rt = UIFactory.Sub(parent, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(360f, 175f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = GameplayController.SpeechCloudSprite();
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.color = bgTint;
            bg.raycastTarget = false;

            var msgRt = UIFactory.Place(rt, "msg", 0.14f, 0.24f, 0.86f, 0.78f);
            label = UIFactory.Label(msgRt, "t", "", 22, textCol, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = 24;
            label.raycastTarget = false;

            rt.gameObject.SetActive(false);
            return rt;
        }

        static void SetLabel(Text t, string s)
        {
            if (t != null) ArabicText.Set(t, s);
        }

        // Puts a cloud over a world position, kept inside the safe part of the screen.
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
                    nx = Mathf.Clamp(sp.x / Screen.width, 0.14f, 0.86f);
                    ny = Mathf.Clamp(sp.y / Screen.height, 0.18f, 0.72f);
                }
            }
            var anc = new Vector2(nx, ny);
            cloud.anchorMin = anc;
            cloud.anchorMax = anc;
            cloud.anchoredPosition = Vector2.zero;
        }

        void ShowTip(bool on)
        {
            if (_tipCloud != null && _tipCloud.gameObject.activeSelf != on)
                _tipCloud.gameObject.SetActive(on);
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
            else { _nearIdx = -1; ShowTip(false); ShowButton(false); }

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

            // stay on the mission the player is already in range of, so the button can't
            // flicker between two pedestrians standing close together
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
                ShowTip(false);
                ShowButton(false);
                return;
            }

            bool changed = best != _nearIdx;
            _nearIdx = best;

            bool showTip = bestDist <= tipRange;
            if (showTip)
            {
                if (changed) SetLabel(_tipLabel, _missions[best].tip);
                TrackCloud(_tipCloud, _npcs[best].transform, 2.35f, 0.5f, 0.62f);
            }
            ShowTip(showTip);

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
            ShowTip(false);
            ShowButton(false);

            // same reward as the original sprayer: litres off the counter, waste rate down
            _gc.waste = Mathf.Max(0f, _gc.waste - litersSaved);
            _rate *= rateFactor;
            _gc.sideMissionRateMultiplier = _rate;

            _adviceTimer = 2.3f;
            SetLabel(_adviceLabel, _missions[idx].advice);
            if (_adviceCloud != null)
            {
                _adviceCloud.gameObject.SetActive(true);
                TrackCloud(_adviceCloud, _player, 2.85f, 0.45f, 0.56f);
            }
            _praiseDelay = 1.9f;
            _praiseTimer = 3.5f;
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
                TrackCloud(_adviceCloud, _player, 2.85f, 0.45f, 0.56f);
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

        // Called when the level ends or the choices screen opens.
        public void HidePopups()
        {
            _adviceTimer = 0f;
            _praiseDelay = 0f;
            _praiseTimer = 0f;
            _nearIdx = -1;
            ShowTip(false);
            ShowButton(false);
            if (_adviceCloud != null) _adviceCloud.gameObject.SetActive(false);
            if (_praiseCloud != null) _praiseCloud.gameObject.SetActive(false);
        }
    }
}
