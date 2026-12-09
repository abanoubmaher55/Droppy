using System.Collections.Generic;
using UnityEngine;

namespace SaveWaterEG
{
    public enum SideMissionKind
    {
        StreetHose,        // Hose + coiled tubing spraying the street
        CarWashHose,       // Detailed parked car being washed with hose + soapy foam
        GardenOverwater,   // Brick planter with flowers & shrubs being overwatered
        LeakingTap,        // Standpipe faucet + drain basin dripping water
        OverflowingBucket, // Ribbed barrel/bucket under a spigot overflowing onto sidewalk
        BrokenPipeLeak,    // Flanged roadside pipe spraying water jet until clamped
        SoapOrChemSpill,   // Tipped chemical/detergent drum spilling foam toward a drain grate
        MeterValveLeak     // Municipal water meter cabinet + copper pipes + leaking gate valve
    }

    // Roadside NPC wasting water in a situation-specific way until the player
    // approaches and presses Interact (تفاعل / E) to advise them.
    public class WaterSprayerNPC : MonoBehaviour
    {
        public bool interacted { get; private set; }
        public SideMissionKind kind { get; private set; } = SideMissionKind.StreetHose;

        readonly List<Transform> _drops = new List<Transform>();
        readonly List<Vector3> _dropVel = new List<Vector3>();
        readonly List<Vector3> _dropOrigin = new List<Vector3>();
        readonly List<Vector3> _dropDirMin = new List<Vector3>();
        readonly List<Vector3> _dropDirMax = new List<Vector3>();
        readonly List<Transform> _foam = new List<Transform>();
        readonly List<GameObject> _hideOnInteract = new List<GameObject>();

        Transform _puddle;
        Transform _ring;
        Transform _tapHandle;
        Transform _fixProp;
        float _puddleBaseScale = 1.9f;
        float _t;

        public static WaterSprayerNPC Create(Vector3 pos, Vector3 faceDir, Transform parent, int seed = 777, SideMissionKind kind = SideMissionKind.StreetHose)
        {
            var go = new GameObject("WaterSprayerNPC");
            go.transform.position = pos;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.001f)
                go.transform.rotation = Quaternion.LookRotation(faceDir.normalized);
            if (parent != null) go.transform.SetParent(parent, true);

            var npc = go.AddComponent<WaterSprayerNPC>();
            npc.kind = kind;
            npc.BuildVisual(seed);
            npc.BuildSituation(kind);
            npc.BuildPuddleAndRing();
            return npc;
        }

        public static WaterSprayerNPC Attach(Transform host, SideMissionKind kind = SideMissionKind.StreetHose)
        {
            if (host == null) return null;
            var npc = host.GetComponent<WaterSprayerNPC>();
            if (npc != null) return npc;
            npc = host.gameObject.AddComponent<WaterSprayerNPC>();
            npc.kind = kind;
            npc.BuildSituation(kind);
            npc.BuildPuddleAndRing();
            return npc;
        }

        void BuildVisual(int seed)
        {
            var rng = new System.Random(seed);
            var tint = new Color(0.85f, 0.55f, 0.30f);
            var prefabs = Resources.LoadAll<GameObject>("Characters/NPCs");
            CharacterRig rig;
            if (prefabs != null && prefabs.Length > 0)
            {
                var chosen = prefabs[rng.Next(prefabs.Length)];
                rig = CharacterRig.CreateFromPrefab(transform, "Sprayer_" + chosen.name, chosen, tint, true);
            }
            else
            {
                rig = CharacterRig.Create(transform, "npc", tint, true);
            }
            if (rig != null) rig.SetSpeed(0f);
        }

        float LocalGroundOffset(Vector3 localXZ)
        {
            Vector3 wp = transform.TransformPoint(new Vector3(localXZ.x, 0f, localXZ.z));
            var hits = Physics.RaycastAll(new Vector3(wp.x, transform.position.y + 0.8f, wp.z), Vector3.down, 3.0f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider is CharacterController) continue;
                if (h.point.y > transform.position.y + 0.45f) continue;
                if (h.point.y > bestY) bestY = h.point.y;
            }
            return bestY > float.MinValue ? (bestY - transform.position.y) : 0f;
        }

        void BuildSituation(SideMissionKind k)
        {
            switch (k)
            {
                case SideMissionKind.CarWashHose:
                    BuildCarWash();
                    break;
                case SideMissionKind.GardenOverwater:
                    BuildGardenOverwater();
                    break;
                case SideMissionKind.LeakingTap:
                    BuildLeakingTap();
                    break;
                case SideMissionKind.OverflowingBucket:
                    BuildOverflowingBucket();
                    break;
                case SideMissionKind.BrokenPipeLeak:
                    BuildBrokenPipeLeak();
                    break;
                case SideMissionKind.SoapOrChemSpill:
                    BuildSoapOrChemSpill();
                    break;
                case SideMissionKind.MeterValveLeak:
                    BuildMeterValveLeak();
                    break;
                default:
                    BuildStreetHose();
                    break;
            }
        }

        // 1. Realistic garden hose + brass nozzle + ground coil spraying the street
        void BuildStreetHose()
        {
            _puddleBaseScale = 2.0f;
            AddHoseWithNozzle(new Vector3(0.24f, 1.05f, 0.32f), Quaternion.Euler(78f, 0f, 0f), 0.32f);

            // Coiled hose loop resting on the sidewalk next to the NPC
            var rubberMat = Gfx.Mat(new Color(0.16f, 0.48f, 0.24f));
            for (int i = 0; i < 6; i++)
            {
                float ang = i * Mathf.PI / 3f;
                AddPart(PrimitiveType.Cylinder, "HoseCoil", transform,
                    new Vector3(0.45f + Mathf.Cos(ang) * 0.16f, 0.04f, 0.15f + Mathf.Sin(ang) * 0.16f),
                    new Vector3(0.12f, 0.04f, 0.12f), rubberMat);
            }

            AddDrops(16, new Vector3(0.24f, 1.12f, 0.56f),
                new Vector3(-0.20f, 0.12f, 0.85f), new Vector3(0.20f, 0.42f, 1.15f),
                new Color(0.45f, 0.82f, 1f), 0.10f);
        }

        // 2. Detailed parked sedan along the curb being washed with a running hose & soapy foam
        void BuildCarWash()
        {
            _puddleBaseScale = 2.5f;
            AddHoseWithNozzle(new Vector3(0.22f, 1.06f, 0.34f), Quaternion.Euler(84f, -10f, 0f), 0.34f);

            float carY = LocalGroundOffset(new Vector3(-0.15f, 0f, 2.35f));
            var carRoot = new GameObject("SideCar").transform;
            carRoot.SetParent(transform, false);
            carRoot.localPosition = new Vector3(-0.15f, carY, 2.35f);
            carRoot.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var paintMat = Gfx.Mat(new Color(0.86f, 0.20f, 0.18f));
            var glassMat = Gfx.Mat(new Color(0.22f, 0.38f, 0.52f));
            var tireMat = Gfx.Mat(new Color(0.12f, 0.12f, 0.14f));
            var rimMat = Gfx.Mat(new Color(0.76f, 0.78f, 0.82f));
            var bumperMat = Gfx.Mat(new Color(0.22f, 0.24f, 0.28f));
            var headMat = Gfx.UnlitMat(new Color(1f, 0.96f, 0.72f));
            var tailMat = Gfx.UnlitMat(new Color(0.92f, 0.15f, 0.12f));

            // Lower chassis, bumpers, cabin & windows
            AddPart(PrimitiveType.Cube, "Chassis", carRoot, new Vector3(0f, 0.44f, 0f), new Vector3(1.36f, 0.44f, 2.85f), paintMat);
            AddPart(PrimitiveType.Cube, "FrontBumper", carRoot, new Vector3(0f, 0.28f, 1.44f), new Vector3(1.38f, 0.16f, 0.14f), bumperMat);
            AddPart(PrimitiveType.Cube, "RearBumper", carRoot, new Vector3(0f, 0.28f, -1.44f), new Vector3(1.38f, 0.16f, 0.14f), bumperMat);
            AddPart(PrimitiveType.Cube, "Cabin", carRoot, new Vector3(0f, 0.84f, -0.08f), new Vector3(1.16f, 0.42f, 1.46f), paintMat);
            AddPart(PrimitiveType.Cube, "Windshield", carRoot, new Vector3(0f, 0.84f, 0.60f), new Vector3(1.06f, 0.32f, 0.18f), glassMat, Quaternion.Euler(-18f, 0f, 0f));
            AddPart(PrimitiveType.Cube, "RearGlass", carRoot, new Vector3(0f, 0.84f, -0.76f), new Vector3(1.06f, 0.32f, 0.16f), glassMat, Quaternion.Euler(18f, 0f, 0f));
            AddPart(PrimitiveType.Cube, "SideGlass", carRoot, new Vector3(0f, 0.84f, -0.08f), new Vector3(1.19f, 0.28f, 1.15f), glassMat);

            // Headlights & taillights
            AddPart(PrimitiveType.Cube, "HeadL", carRoot, new Vector3(-0.46f, 0.48f, 1.43f), new Vector3(0.24f, 0.12f, 0.06f), headMat);
            AddPart(PrimitiveType.Cube, "HeadR", carRoot, new Vector3(0.46f, 0.48f, 1.43f), new Vector3(0.24f, 0.12f, 0.06f), headMat);
            AddPart(PrimitiveType.Cube, "TailL", carRoot, new Vector3(-0.46f, 0.48f, -1.43f), new Vector3(0.24f, 0.12f, 0.06f), tailMat);
            AddPart(PrimitiveType.Cube, "TailR", carRoot, new Vector3(0.46f, 0.48f, -1.43f), new Vector3(0.24f, 0.12f, 0.06f), tailMat);

            // 4 Wheels + metallic rims
            float[] wx = { -0.66f, 0.66f };
            float[] wz = { -0.88f, 0.88f };
            for (int ix = 0; ix < 2; ix++)
                for (int iz = 0; iz < 2; iz++)
                {
                    AddPart(PrimitiveType.Cylinder, "Tire", carRoot, new Vector3(wx[ix], 0.24f, wz[iz]),
                        new Vector3(0.48f, 0.11f, 0.48f), tireMat, Quaternion.Euler(0f, 0f, 90f));
                    AddPart(PrimitiveType.Cylinder, "Rim", carRoot, new Vector3(wx[ix] * 1.03f, 0.24f, wz[iz]),
                        new Vector3(0.28f, 0.115f, 0.28f), rimMat, Quaternion.Euler(0f, 0f, 90f));
                }

            // Soap suds across the hood and roof
            var foamMat = Gfx.UnlitMat(new Color(0.95f, 0.99f, 1f));
            for (int i = 0; i < 8; i++)
            {
                var f = AddPart(PrimitiveType.Sphere, "Foam", carRoot,
                    new Vector3((i % 2 == 0 ? -0.28f : 0.26f), 0.68f + (i % 3) * 0.15f, -0.7f + i * 0.25f),
                    Vector3.one * (0.18f + (i % 2) * 0.06f), foamMat);
                _foam.Add(f.transform);
            }

            AddDrops(15, new Vector3(0.20f, 1.12f, 0.56f),
                new Vector3(-0.25f, 0.10f, 0.90f), new Vector3(0.10f, 0.35f, 1.25f),
                new Color(0.45f, 0.82f, 1f), 0.10f);

            // Bucket + yellow sponge appear after interaction
            var fixGrp = new GameObject("BucketFix");
            fixGrp.transform.SetParent(transform, false);
            fixGrp.transform.localPosition = new Vector3(0.65f, 0f, 0.72f);
            AddPart(PrimitiveType.Cylinder, "CleanBucket", fixGrp.transform, new Vector3(0f, 0.20f, 0f),
                new Vector3(0.38f, 0.20f, 0.38f), Gfx.Mat(new Color(0.14f, 0.56f, 0.92f)));
            AddPart(PrimitiveType.Cylinder, "BucketWater", fixGrp.transform, new Vector3(0f, 0.39f, 0f),
                new Vector3(0.34f, 0.02f, 0.34f), Gfx.UnlitMat(new Color(0.40f, 0.82f, 1f)));
            AddPart(PrimitiveType.Cube, "Sponge", fixGrp.transform, new Vector3(0.26f, 0.06f, 0.05f),
                new Vector3(0.16f, 0.09f, 0.12f), Gfx.Mat(new Color(0.98f, 0.82f, 0.14f)));
            fixGrp.SetActive(false);
            _fixProp = fixGrp.transform;
        }

        // 3. Raised brick flowerbed planter with bushes, blossoms, and overwatering hose
        void BuildGardenOverwater()
        {
            _puddleBaseScale = 2.15f;
            AddHoseWithNozzle(new Vector3(0.22f, 1.02f, 0.32f), Quaternion.Euler(94f, 0f, 0f), 0.30f);

            float py = LocalGroundOffset(new Vector3(0f, 0f, 1.45f));
            var bed = new GameObject("GardenBed").transform;
            bed.SetParent(transform, false);
            bed.localPosition = new Vector3(0f, py, 1.45f);

            var brickMat = Gfx.Mat(new Color(0.72f, 0.34f, 0.20f));
            var trimMat = Gfx.Mat(new Color(0.84f, 0.76f, 0.66f));
            var soilMat = Gfx.Mat(new Color(0.30f, 0.19f, 0.10f));
            var leafMat1 = Gfx.Mat(new Color(0.18f, 0.62f, 0.24f));
            var leafMat2 = Gfx.Mat(new Color(0.26f, 0.74f, 0.30f));

            AddPart(PrimitiveType.Cube, "PlanterBox", bed, new Vector3(0f, 0.24f, 0f), new Vector3(1.50f, 0.48f, 0.96f), brickMat);
            AddPart(PrimitiveType.Cube, "PlanterRim", bed, new Vector3(0f, 0.50f, 0f), new Vector3(1.58f, 0.07f, 1.04f), trimMat);
            AddPart(PrimitiveType.Cube, "Soil", bed, new Vector3(0f, 0.49f, 0f), new Vector3(1.36f, 0.09f, 0.82f), soilMat);

            // Shrubs & colorful flowers
            AddPart(PrimitiveType.Sphere, "BushL", bed, new Vector3(-0.36f, 0.82f, 0f), new Vector3(0.68f, 0.62f, 0.62f), leafMat1);
            AddPart(PrimitiveType.Sphere, "BushC", bed, new Vector3(0.06f, 0.92f, 0.04f), new Vector3(0.76f, 0.72f, 0.68f), leafMat2);
            AddPart(PrimitiveType.Sphere, "BushR", bed, new Vector3(0.42f, 0.78f, -0.05f), new Vector3(0.60f, 0.54f, 0.58f), leafMat1);

            Color[] flowerCols = { new Color(0.96f, 0.26f, 0.34f), new Color(1f, 0.80f, 0.12f), new Color(0.92f, 0.42f, 0.78f) };
            for (int i = 0; i < 6; i++)
            {
                AddPart(PrimitiveType.Sphere, "Flower" + i, bed,
                    new Vector3(-0.48f + i * 0.20f, 1.06f + (i % 2) * 0.10f, (i % 2 == 0 ? 0.14f : -0.14f)),
                    Vector3.one * 0.14f, Gfx.UnlitMat(flowerCols[i % flowerCols.Length]));
            }

            AddDrops(14, new Vector3(0.20f, 1.02f, 0.54f),
                new Vector3(-0.22f, 0.04f, 0.76f), new Vector3(0.14f, 0.26f, 1.04f),
                new Color(0.45f, 0.82f, 1f), 0.10f);
        }

        // 4. Cast-iron public standpipe faucet + stone catch basin + drain grate
        void BuildLeakingTap()
        {
            _puddleBaseScale = 1.75f;
            float gy = LocalGroundOffset(new Vector3(0f, 0f, 1.25f));
            var root = new GameObject("StandpipeTap").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, gy, 1.25f);

            var ironMat = Gfx.Mat(new Color(0.28f, 0.36f, 0.44f));
            var brassMat = Gfx.Mat(new Color(0.88f, 0.68f, 0.18f));
            var stoneMat = Gfx.Mat(new Color(0.62f, 0.64f, 0.68f));
            var grateMat = Gfx.Mat(new Color(0.16f, 0.18f, 0.20f));

            AddPart(PrimitiveType.Cube, "Plinth", root, new Vector3(0f, 0.06f, 0f), new Vector3(0.48f, 0.12f, 0.48f), stoneMat);
            AddPart(PrimitiveType.Cylinder, "Post", root, new Vector3(0f, 0.62f, -0.06f), new Vector3(0.16f, 0.56f, 0.16f), ironMat);
            AddPart(PrimitiveType.Cube, "Cap", root, new Vector3(0f, 1.18f, -0.06f), new Vector3(0.24f, 0.08f, 0.24f), ironMat);
            AddPart(PrimitiveType.Cylinder, "SpoutPipe", root, new Vector3(0f, 0.98f, 0.12f), new Vector3(0.08f, 0.18f, 0.08f), brassMat, Quaternion.Euler(90f, 0f, 0f));
            AddPart(PrimitiveType.Cylinder, "NozzleTip", root, new Vector3(0f, 0.92f, 0.28f), new Vector3(0.07f, 0.06f, 0.07f), brassMat);

            // Catch basin with grate bars on the ground under the spout
            AddPart(PrimitiveType.Cube, "Basin", root, new Vector3(0f, 0.05f, 0.36f), new Vector3(0.56f, 0.10f, 0.46f), stoneMat);
            AddPart(PrimitiveType.Cube, "Grate", root, new Vector3(0f, 0.105f, 0.36f), new Vector3(0.42f, 0.02f, 0.34f), grateMat);

            var handle = AddPart(PrimitiveType.Cube, "TapHandle", root, new Vector3(0f, 1.09f, 0.10f),
                new Vector3(0.28f, 0.05f, 0.07f), Gfx.Mat(new Color(0.86f, 0.20f, 0.18f)));
            _tapHandle = handle.transform;

            AddDrops(10, new Vector3(0f, gy + 0.86f, 1.53f),
                new Vector3(-0.04f, -0.45f, -0.02f), new Vector3(0.04f, -0.12f, 0.04f),
                new Color(0.40f, 0.80f, 1f), 0.09f);
        }

        // 5. Ribbed plastic barrel under an open wall pipe spigot overflowing onto the sidewalk
        void BuildOverflowingBucket()
        {
            _puddleBaseScale = 2.0f;
            float gy = LocalGroundOffset(new Vector3(0f, 0f, 1.32f));
            var root = new GameObject("OverflowBarrel").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, gy, 1.32f);

            var barrelMat = Gfx.Mat(new Color(0.14f, 0.50f, 0.86f));
            var hoopMat = Gfx.Mat(new Color(0.10f, 0.28f, 0.52f));
            var waterMat = Gfx.UnlitMat(new Color(0.36f, 0.80f, 1f));
            var pipeMat = Gfx.Mat(new Color(0.42f, 0.46f, 0.52f));

            AddPart(PrimitiveType.Cylinder, "Barrel", root, new Vector3(0f, 0.46f, 0f), new Vector3(0.76f, 0.46f, 0.76f), barrelMat);
            AddPart(PrimitiveType.Cylinder, "HoopTop", root, new Vector3(0f, 0.78f, 0f), new Vector3(0.80f, 0.04f, 0.80f), hoopMat);
            AddPart(PrimitiveType.Cylinder, "HoopBot", root, new Vector3(0f, 0.18f, 0f), new Vector3(0.80f, 0.04f, 0.80f), hoopMat);
            AddPart(PrimitiveType.Cylinder, "BarrelWater", root, new Vector3(0f, 0.90f, 0f), new Vector3(0.68f, 0.04f, 0.68f), waterMat);

            // Vertical standpipe + spigot feeding the barrel
            AddPart(PrimitiveType.Cylinder, "SupplyPost", root, new Vector3(-0.48f, 0.68f, -0.22f), new Vector3(0.10f, 0.68f, 0.10f), pipeMat);
            AddPart(PrimitiveType.Cylinder, "Spigot", root, new Vector3(-0.24f, 1.24f, -0.10f), new Vector3(0.07f, 0.28f, 0.07f), pipeMat, Quaternion.Euler(0f, 0f, 75f));
            var valve = AddPart(PrimitiveType.Cube, "SpigotHandle", root, new Vector3(-0.46f, 1.38f, -0.22f),
                new Vector3(0.24f, 0.05f, 0.06f), Gfx.Mat(new Color(0.90f, 0.22f, 0.18f)));
            _tapHandle = valve.transform;

            AddDrops(14, new Vector3(0f, gy + 0.90f, 1.32f),
                new Vector3(-0.48f, 0.10f, -0.48f), new Vector3(0.48f, 0.28f, 0.48f),
                new Color(0.42f, 0.82f, 1f), 0.09f);
        }

        // 6. Flanged roadside municipal pipe with concrete saddles spraying a leak jet
        void BuildBrokenPipeLeak()
        {
            _puddleBaseScale = 2.2f;
            float gy = LocalGroundOffset(new Vector3(0f, 0f, 1.45f));
            var root = new GameObject("RoadsidePipe").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, gy, 1.45f);

            var pipeMat = Gfx.Mat(new Color(0.30f, 0.42f, 0.54f));
            var flangeMat = Gfx.Mat(new Color(0.22f, 0.28f, 0.36f));
            var concreteMat = Gfx.Mat(new Color(0.64f, 0.65f, 0.66f));

            AddPart(PrimitiveType.Cylinder, "MainPipe", root, new Vector3(0f, 0.34f, 0f), new Vector3(0.26f, 0.95f, 0.26f), pipeMat, Quaternion.Euler(0f, 0f, 90f));
            AddPart(PrimitiveType.Cylinder, "FlangeL", root, new Vector3(-0.78f, 0.34f, 0f), new Vector3(0.38f, 0.06f, 0.38f), flangeMat, Quaternion.Euler(0f, 0f, 90f));
            AddPart(PrimitiveType.Cylinder, "FlangeR", root, new Vector3(0.78f, 0.34f, 0f), new Vector3(0.38f, 0.06f, 0.38f), flangeMat, Quaternion.Euler(0f, 0f, 90f));
            AddPart(PrimitiveType.Cube, "SaddleL", root, new Vector3(-0.56f, 0.16f, 0f), new Vector3(0.22f, 0.32f, 0.34f), concreteMat);
            AddPart(PrimitiveType.Cube, "SaddleR", root, new Vector3(0.56f, 0.16f, 0f), new Vector3(0.22f, 0.32f, 0.34f), concreteMat);

            // Dark leak seam visible before repair
            var crack = AddPart(PrimitiveType.Cube, "CrackSeam", root, new Vector3(0f, 0.45f, 0.04f), new Vector3(0.18f, 0.06f, 0.12f), Gfx.UnlitMat(new Color(0.08f, 0.10f, 0.14f)));
            _hideOnInteract.Add(crack);

            // Orange bolted repair sleeve snaps onto the crack when fixed
            var collar = AddPart(PrimitiveType.Cylinder, "RepairCollar", root, new Vector3(0f, 0.34f, 0f),
                new Vector3(0.33f, 0.24f, 0.33f), Gfx.Mat(new Color(0.95f, 0.60f, 0.10f)), Quaternion.Euler(0f, 0f, 90f));
            collar.SetActive(false);
            _fixProp = collar.transform;

            AddDrops(15, new Vector3(0f, gy + 0.46f, 1.45f),
                new Vector3(-0.35f, 0.65f, -0.15f), new Vector3(0.35f, 1.05f, 0.42f),
                new Color(0.45f, 0.84f, 1f), 0.10f);
        }

        // 7. Tipped detergent/chemical canister spilling foam toward a street drain grate
        void BuildSoapOrChemSpill()
        {
            _puddleBaseScale = 1.95f;
            float gy = LocalGroundOffset(new Vector3(0f, 0f, 1.35f));
            var root = new GameObject("ChemSpill").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, gy, 1.35f);

            var drumMat = Gfx.Mat(new Color(0.92f, 0.54f, 0.10f));
            var bandMat = Gfx.UnlitMat(new Color(0.98f, 0.86f, 0.20f));
            var grateMat = Gfx.Mat(new Color(0.18f, 0.20f, 0.22f));

            // Street drain grate next to the spill
            AddPart(PrimitiveType.Cube, "DrainFrame", root, new Vector3(0.55f, 0.03f, 0.15f), new Vector3(0.62f, 0.05f, 0.62f), Gfx.Mat(new Color(0.42f, 0.44f, 0.46f)));
            for (int b = -2; b <= 2; b++)
                AddPart(PrimitiveType.Cube, "DrainBar" + b, root, new Vector3(0.55f, 0.06f, 0.15f + b * 0.10f), new Vector3(0.48f, 0.02f, 0.04f), grateMat);

            // Tipped canister
            var drum = AddPart(PrimitiveType.Cylinder, "Drum", root, new Vector3(-0.22f, 0.34f, -0.05f),
                new Vector3(0.48f, 0.34f, 0.48f), drumMat, Quaternion.Euler(0f, 0f, -38f));
            var band = AddPart(PrimitiveType.Cylinder, "HazardBand", root, new Vector3(-0.20f, 0.36f, -0.05f),
                new Vector3(0.50f, 0.10f, 0.50f), bandMat, Quaternion.Euler(0f, 0f, -38f));
            _hideOnInteract.Add(drum);
            _hideOnInteract.Add(band);

            var foamMat = Gfx.UnlitMat(new Color(0.75f, 0.96f, 0.88f));
            for (int i = 0; i < 6; i++)
            {
                var f = AddPart(PrimitiveType.Sphere, "SpillFoam", root,
                    new Vector3(0.05f + i * 0.11f, 0.09f, (i % 2 == 0 ? 0.08f : 0.22f)),
                    Vector3.one * (0.18f + (i % 2) * 0.05f), foamMat);
                _foam.Add(f.transform);
            }

            AddDrops(12, new Vector3(0.05f, gy + 0.34f, 1.32f),
                new Vector3(0.10f, 0.08f, 0.22f), new Vector3(0.45f, 0.32f, 0.55f),
                new Color(0.65f, 0.95f, 0.82f), 0.10f);

            // Upright sealed green safety drum shown after interaction
            var sealedDrum = AddPart(PrimitiveType.Cylinder, "SealedDrum", root, new Vector3(-0.22f, 0.36f, -0.05f),
                new Vector3(0.46f, 0.36f, 0.46f), Gfx.Mat(new Color(0.15f, 0.66f, 0.36f)));
            sealedDrum.SetActive(false);
            _fixProp = sealedDrum.transform;
        }

        // 8. Municipal water meter cabinet with dial, copper pipe & red gate valve
        void BuildMeterValveLeak()
        {
            _puddleBaseScale = 1.85f;
            float gy = LocalGroundOffset(new Vector3(0f, 0f, 1.30f));
            var root = new GameObject("MeterBox").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, gy, 1.30f);

            var baseMat = Gfx.Mat(new Color(0.58f, 0.60f, 0.64f));
            var boxMat = Gfx.Mat(new Color(0.16f, 0.44f, 0.78f));
            var copperMat = Gfx.Mat(new Color(0.76f, 0.46f, 0.24f));
            var dialMat = Gfx.UnlitMat(new Color(0.96f, 0.98f, 1f));
            var redMat = Gfx.Mat(new Color(0.88f, 0.20f, 0.16f));

            AddPart(PrimitiveType.Cube, "ConcretePad", root, new Vector3(0f, 0.05f, 0f), new Vector3(0.72f, 0.10f, 0.52f), baseMat);
            AddPart(PrimitiveType.Cube, "Cabinet", root, new Vector3(-0.08f, 0.52f, 0f), new Vector3(0.46f, 0.84f, 0.34f), boxMat);
            AddPart(PrimitiveType.Cylinder, "MeterDial", root, new Vector3(-0.08f, 0.68f, -0.18f), new Vector3(0.28f, 0.03f, 0.28f), dialMat, Quaternion.Euler(90f, 0f, 0f));
            AddPart(PrimitiveType.Cube, "DialNeedle", root, new Vector3(-0.08f, 0.70f, -0.20f), new Vector3(0.03f, 0.12f, 0.02f), redMat, Quaternion.Euler(0f, 0f, 25f));
            AddPart(PrimitiveType.Cylinder, "CopperPipe", root, new Vector3(0.24f, 0.42f, 0f), new Vector3(0.09f, 0.24f, 0.09f), copperMat, Quaternion.Euler(0f, 0f, 90f));

            var valve = AddPart(PrimitiveType.Cylinder, "ValveWheel", root, new Vector3(0.32f, 0.54f, 0f),
                new Vector3(0.26f, 0.04f, 0.26f), redMat);
            _tapHandle = valve.transform;

            AddDrops(12, new Vector3(0.30f, gy + 0.44f, 1.32f),
                new Vector3(0.10f, 0.18f, -0.05f), new Vector3(0.38f, 0.45f, 0.30f),
                new Color(0.42f, 0.82f, 1f), 0.09f);
        }

        void AddHoseWithNozzle(Vector3 localPos, Quaternion localRot, float len)
        {
            var hose = AddPart(PrimitiveType.Cylinder, "Hose", transform, localPos,
                new Vector3(0.07f, len, 0.07f), Gfx.Mat(new Color(0.16f, 0.48f, 0.24f)), localRot);
            AddPart(PrimitiveType.Cylinder, "BrassNozzle", hose.transform, new Vector3(0f, 1.05f, 0f),
                new Vector3(0.9f, 0.22f, 0.9f), Gfx.Mat(new Color(0.90f, 0.72f, 0.22f)));
        }

        GameObject AddPart(PrimitiveType prim, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(prim);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Gfx.StripCollider(go);
            return go;
        }

        void AddDrops(int count, Vector3 origin, Vector3 minDir, Vector3 maxDir, Color col, float size)
        {
            var dropMat = Gfx.UnlitMat(col);
            for (int i = 0; i < count; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                d.name = "SprayDrop";
                d.transform.SetParent(transform, false);
                d.transform.localScale = Vector3.one * size;
                d.GetComponent<Renderer>().sharedMaterial = dropMat;
                Gfx.StripCollider(d);
                _drops.Add(d.transform);
                _dropVel.Add(Vector3.zero);
                _dropOrigin.Add(origin);
                _dropDirMin.Add(minDir);
                _dropDirMax.Add(maxDir);
                RespawnDrop(i, Random.value);
            }
        }

        void RespawnDrop(int i, float headStart = 0f)
        {
            Vector3 mn = _dropDirMin[i];
            Vector3 mx = _dropDirMax[i];
            Vector3 dir = new Vector3(
                Random.Range(mn.x, mx.x),
                Random.Range(mn.y, mx.y),
                Random.Range(mn.z, mx.z));
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();
            _dropVel[i] = dir * Random.Range(2.2f, 3.8f);
            _drops[i].localPosition = _dropOrigin[i] + _dropVel[i] * headStart * 0.40f;
        }

        void BuildPuddleAndRing()
        {
            float py = LocalGroundOffset(new Vector3(0f, 0f, 1.75f));
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "SprayPuddle";
            p.transform.SetParent(transform, false);
            p.transform.localPosition = new Vector3(0f, py + 0.015f, 1.75f);
            p.transform.localScale = new Vector3(_puddleBaseScale, 0.015f, _puddleBaseScale);
            Color puddleCol = kind == SideMissionKind.SoapOrChemSpill
                ? new Color(0.55f, 0.88f, 0.78f)
                : new Color(0.28f, 0.62f, 1f);
            p.GetComponent<Renderer>().sharedMaterial = Gfx.UnlitMat(puddleCol);
            Gfx.StripCollider(p);
            _puddle = p.transform;

            // Ground-level pulsing attention ring around the NPC until interacted
            var r = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            r.name = "InteractRing";
            r.transform.SetParent(transform, false);
            r.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            r.transform.localScale = new Vector3(2.2f, 0.012f, 2.2f);
            r.GetComponent<Renderer>().sharedMaterial = Gfx.UnlitMat(new Color(1f, 0.80f, 0.15f));
            Gfx.StripCollider(r);
            _ring = r.transform;
        }

        public void Interact(Vector3 playerPos)
        {
            if (interacted) return;
            interacted = true;
            foreach (var d in _drops)
                if (d != null) d.gameObject.SetActive(false);
            foreach (var f in _foam)
                if (f != null) f.gameObject.SetActive(false);
            foreach (var h in _hideOnInteract)
                if (h != null) h.SetActive(false);
            if (_ring != null) _ring.gameObject.SetActive(false);
            if (_tapHandle != null) _tapHandle.localRotation = Quaternion.Euler(0f, 90f, 0f);
            if (_fixProp != null) _fixProp.gameObject.SetActive(true);

            Vector3 look = playerPos - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(look.normalized);
        }

        void Update()
        {
            _t = Time.time;
            if (!interacted)
            {
                for (int i = 0; i < _drops.Count; i++)
                {
                    var v = _dropVel[i] + Physics.gravity * 0.65f * Time.deltaTime;
                    _dropVel[i] = v;
                    var d = _drops[i];
                    d.localPosition += v * Time.deltaTime;
                    if (d.localPosition.y < 0.03f) RespawnDrop(i);
                }

                if (_ring != null)
                {
                    float rs = 2.1f + Mathf.Sin(_t * 4f) * 0.22f;
                    _ring.localScale = new Vector3(rs, 0.012f, rs);
                }
            }

            if (_puddle != null)
            {
                float s = interacted
                    ? Mathf.Max(0.35f, _puddle.localScale.x - Time.deltaTime * 0.9f)
                    : _puddleBaseScale + Mathf.Sin(_t * 2.5f) * 0.18f;
                _puddle.localScale = new Vector3(s, 0.015f, s);
            }
        }
    }
}
