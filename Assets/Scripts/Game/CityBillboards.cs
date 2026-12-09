using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Spawns 3D water-conservation awareness billboards along city sidewalks.
    // Uses WorldSpace UI canvases with ArabicText + UIFactory.DropSprite so
    // Arabic slogans render crisply from both directions without external textures.
    public static class CityBillboards
    {
        struct Slogan
        {
            public string header;
            public string body;
            public Color accent;
        }

        static readonly Slogan[] Slogans =
        {
            new Slogan
            {
                header = "قطرة حياة",
                body = "كل نقطة ميه بتفرق\nقفل الحنفية بعد الاستخدام",
                accent = new Color(0.08f, 0.50f, 0.88f)
            },
            new Slogan
            {
                header = "نيلنا حياتنا",
                body = "النيل شريان مصر\nحافظ على نظافته دايماً",
                accent = new Color(0.06f, 0.56f, 0.44f)
            },
            new Slogan
            {
                header = "وفر من بيتك",
                body = "قفل الحنفية وإنت\nبتغسل سنانك كل يوم",
                accent = new Color(0.10f, 0.46f, 0.82f)
            },
            new Slogan
            {
                header = "غسيل أذكى",
                body = "اغسل العربية بجردل\nووفر عشرات اللترات",
                accent = new Color(0.14f, 0.58f, 0.86f)
            },
            new Slogan
            {
                header = "ري الزرع صح",
                body = "اسقي الزرع الصبح بدري\nعشان الشمس متبخرش الميه",
                accent = new Color(0.16f, 0.60f, 0.30f)
            },
            new Slogan
            {
                header = "بلّغ عن التسريب",
                body = "لو شفت ماسورة مكسورة\nبلّغ عنها فوراً",
                accent = new Color(0.86f, 0.44f, 0.10f)
            },
            new Slogan
            {
                header = "انتبه للتنقيط",
                body = "نقطة كل ثانية\nبتهدر لترات كل يوم",
                accent = new Color(0.08f, 0.52f, 0.84f)
            },
            new Slogan
            {
                header = "مصر تستاهل",
                body = "الميه نعمة غالية\nحافظ عليها ليك ولغيرك",
                accent = new Color(0.12f, 0.44f, 0.78f)
            },
        };

        public static void SpawnForCity(CityResult city)
        {
            if (city == null || city.root == null || city.graph == null) return;
            if (city.root.Find("AwarenessBillboards") != null) return;

            var holder = new GameObject("AwarenessBillboards").transform;
            holder.SetParent(city.root, false);

            var spots = CollectSpots(city);
            for (int i = 0; i < spots.Count; i++)
            {
                var sp = spots[i];
                var slogan = Slogans[i % Slogans.Length];
                BuildBillboard(holder, i + 1, sp.pos, sp.yaw, slogan);
            }
        }

        struct BoardSpot
        {
            public Vector3 pos;
            public float yaw;
        }

        static List<BoardSpot> CollectSpots(CityResult city)
        {
            var list = new List<BoardSpot>();
            var g = city.graph;
            if (g.sizeX < 2 || g.sizeZ < 2) return list;

            float sideOffset = city.roadHalfWidth + 2.2f;
            float y = city.sidewalkY;

            // Curated grid mid-segments spread across the city (including near spawn)
            int[,] candidates =
            {
                { 1, 1, 1, 0 },  // along X road near spawn
                { 1, 1, 0, 1 },  // along Z road near spawn
                { 2, 1, 1, 0 },
                { 1, 2, 0, 1 },
                { 2, 2, 1, 0 },
                { 3, 2, 0, 1 },
                { 2, 3, 1, 0 },
                { 3, 3, 0, 1 },
                { 4, 2, 0, 1 },
                { 3, 4, 1, 0 },
                { 0, 2, 0, 1 },
                { 2, 0, 1, 0 },
            };

            for (int i = 0; i < candidates.GetLength(0) && list.Count < 10; i++)
            {
                int ix = Mathf.Clamp(candidates[i, 0], 0, g.sizeX - 1);
                int iz = Mathf.Clamp(candidates[i, 1], 0, g.sizeZ - 1);
                int dx = candidates[i, 2];
                int dz = candidates[i, 3];

                int nx = Mathf.Clamp(ix + dx, 0, g.sizeX - 1);
                int nz = Mathf.Clamp(iz + dz, 0, g.sizeZ - 1);
                if (nx == ix && nz == iz) continue;

                Vector3 a = g.Node(ix, iz).pos;
                Vector3 b = g.Node(nx, nz).pos;
                Vector3 mid = Vector3.Lerp(a, b, 0.48f);
                Vector3 dir = (b - a);
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) continue;
                dir.Normalize();

                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector3 pos = mid + right * (sideOffset * side);
                pos.y = y;

                if (TooClose(pos, city.spawn, 10f)) continue;
                bool nearFault = false;
                if (city.faultSpots != null)
                {
                    for (int f = 0; f < city.faultSpots.Count; f++)
                    {
                        if (TooClose(pos, city.faultSpots[f], 9f)) { nearFault = true; break; }
                    }
                }
                if (nearFault) continue;

                // Angle slightly toward the approaching street so both faces read easily
                Vector3 faceRoad = -right * side;
                float yaw = Quaternion.LookRotation(faceRoad).eulerAngles.y + (side > 0 ? -24f : 24f);
                list.Add(new BoardSpot { pos = pos, yaw = yaw });
            }
            return list;
        }

        static bool TooClose(Vector3 a, Vector3 b, float dist)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (dx * dx + dz * dz) < (dist * dist);
        }

        static void BuildBillboard(Transform parent, int idx, Vector3 pos, float yaw, Slogan slogan)
        {
            var root = new GameObject("WaterBillboard_" + idx).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            var poleMat = Gfx.Mat(new Color(0.24f, 0.30f, 0.38f));
            var frameMat = Gfx.Mat(slogan.accent);
            var capMat = Gfx.Mat(new Color(0.20f, 0.78f, 0.98f));

            // Two support posts planted on the sidewalk
            MakePrim(PrimitiveType.Cylinder, "PostL", root, new Vector3(-1.35f, 1.45f, 0f), new Vector3(0.14f, 1.45f, 0.14f), poleMat);
            MakePrim(PrimitiveType.Cylinder, "PostR", root, new Vector3(1.35f, 1.45f, 0f), new Vector3(0.14f, 1.45f, 0.14f), poleMat);

            // Outer frame & top decorative bar (raised at y = 3.05m so players walk under/by freely)
            MakePrim(PrimitiveType.Cube, "Frame", root, new Vector3(0f, 3.05f, 0f), new Vector3(3.76f, 2.06f, 0.16f), frameMat);
            MakePrim(PrimitiveType.Cube, "TopCap", root, new Vector3(0f, 4.13f, 0f), new Vector3(3.88f, 0.14f, 0.22f), capMat);

            // Front and back WorldSpace UI faces
            CreateSignFace(root, "FaceFront", new Vector3(0f, 3.05f, -0.09f), Quaternion.identity, slogan);
            CreateSignFace(root, "FaceBack", new Vector3(0f, 3.05f, 0.09f), Quaternion.Euler(0f, 180f, 0f), slogan);
        }

        static void CreateSignFace(Transform parent, string name, Vector3 localPos, Quaternion localRot, Slogan slogan)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.layer = 0; // Default layer so main camera renders it cleanly
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localPosition = localPos;
            rt.localRotation = localRot;

            const float pxW = 460f;
            const float pxH = 240f;
            const float worldW = 3.52f;
            rt.sizeDelta = new Vector2(pxW, pxH);
            float scale = worldW / pxW;
            rt.localScale = new Vector3(scale, scale, scale);

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            // Card background
            var bgRt = UIFactory.Root(rt, "BG");
            var bg = bgRt.gameObject.AddComponent<Image>();
            bg.sprite = UIFactory.RoundedSprite(18);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.96f, 0.99f, 1f, 1f);
            bg.raycastTarget = false;

            // Header bar
            var headRt = UIFactory.Place(rt, "Header", 0.03f, 0.72f, 0.97f, 0.95f);
            var headImg = headRt.gameObject.AddComponent<Image>();
            headImg.sprite = UIFactory.RoundedSprite(12);
            headImg.type = Image.Type.Sliced;
            headImg.color = slogan.accent;
            headImg.raycastTarget = false;

            var headLbl = UIFactory.Label(headRt, "HeadTxt", slogan.header, 30, Color.white, TextAnchor.MiddleCenter);
            headLbl.fontStyle = FontStyle.Bold;
            headLbl.resizeTextForBestFit = true;
            headLbl.resizeTextMinSize = 18;
            headLbl.resizeTextMaxSize = 30;
            headLbl.raycastTarget = false;

            // Water drop emblem on the left side of the card
            var dropRt = UIFactory.Place(rt, "DropIcon", 0.05f, 0.14f, 0.24f, 0.64f);
            var dropImg = dropRt.gameObject.AddComponent<Image>();
            dropImg.sprite = UIFactory.DropSprite(128);
            dropImg.preserveAspect = true;
            dropImg.color = new Color(0.14f, 0.64f, 0.96f, 1f);
            dropImg.raycastTarget = false;

            // Main Arabic awareness message
            var msgRt = UIFactory.Place(rt, "Body", 0.25f, 0.10f, 0.95f, 0.68f);
            var msgLbl = UIFactory.Label(msgRt, "BodyTxt", slogan.body, 28, new Color(0.08f, 0.22f, 0.40f), TextAnchor.MiddleCenter);
            msgLbl.fontStyle = FontStyle.Bold;
            msgLbl.resizeTextForBestFit = true;
            msgLbl.resizeTextMinSize = 16;
            msgLbl.resizeTextMaxSize = 30;
            msgLbl.lineSpacing = 1.15f;
            msgLbl.raycastTarget = false;
        }

        static GameObject MakePrim(PrimitiveType prim, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(prim);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Gfx.StripCollider(go);
            return go;
        }
    }
}
