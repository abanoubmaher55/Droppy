using System.Collections.Generic;
using UnityEngine;

namespace SaveWaterEG
{
    // Roadside NPC wasting water by spraying the street with a hose (Engineer level 3).
    // Stands on the sidewalk along the player's route, spraying animated water droplets
    // onto a puddle until the player interacts to advise them to save water.
    public class WaterSprayerNPC : MonoBehaviour
    {
        public bool interacted { get; private set; }

        readonly List<Transform> _drops = new List<Transform>();
        readonly List<Vector3> _dropVel = new List<Vector3>();
        Transform _puddle;
        Transform _ring;
        Vector3 _nozzleLocal = new Vector3(0.22f, 1.05f, 0.45f);
        float _t;

        public static WaterSprayerNPC Create(Vector3 pos, Vector3 faceDir, Transform parent, int seed = 777)
        {
            var go = new GameObject("WaterSprayerNPC");
            go.transform.position = pos;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.001f)
                go.transform.rotation = Quaternion.LookRotation(faceDir.normalized);
            if (parent != null) go.transform.SetParent(parent, true);

            var npc = go.AddComponent<WaterSprayerNPC>();
            npc.BuildVisual(seed);
            npc.BuildHoseAndSpray();
            npc.BuildPuddleAndRing();
            return npc;
        }

        // Turns a pedestrian that is already walking in the city into a water-waster:
        // hangs the hose, the spray, the puddle and the attention ring on that object.
        // No new character is created, and the walker keeps its own look.
        public static WaterSprayerNPC Attach(Transform host)
        {
            if (host == null) return null;
            var npc = host.GetComponent<WaterSprayerNPC>();
            if (npc != null) return npc;
            npc = host.gameObject.AddComponent<WaterSprayerNPC>();
            npc.BuildHoseAndSpray();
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

        void BuildHoseAndSpray()
        {
            // Simple hose/nozzle held in front of the NPC pointing toward the street
            var hoseMat = Gfx.Mat(new Color(0.18f, 0.45f, 0.25f));
            var hose = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hose.name = "Hose";
            hose.transform.SetParent(transform, false);
            hose.transform.localPosition = new Vector3(0.22f, 0.95f, 0.30f);
            hose.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
            hose.transform.localScale = new Vector3(0.08f, 0.28f, 0.08f);
            hose.GetComponent<Renderer>().sharedMaterial = hoseMat;
            Gfx.StripCollider(hose);

            var dropMat = Gfx.UnlitMat(new Color(0.45f, 0.80f, 1f));
            for (int i = 0; i < 14; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                d.name = "SprayDrop";
                d.transform.SetParent(transform, false);
                d.transform.localScale = Vector3.one * 0.12f;
                d.GetComponent<Renderer>().sharedMaterial = dropMat;
                Gfx.StripCollider(d);
                _drops.Add(d.transform);
                _dropVel.Add(Vector3.zero);
                RespawnDrop(i, Random.value);
            }
        }

        void RespawnDrop(int i, float headStart = 0f)
        {
            Vector3 dir = new Vector3(
                Random.Range(-0.22f, 0.22f),
                Random.Range(0.15f, 0.45f),
                Random.Range(0.85f, 1.15f)).normalized;
            _dropVel[i] = dir * Random.Range(3.2f, 4.8f);
            _drops[i].localPosition = _nozzleLocal + _dropVel[i] * headStart * 0.45f;
        }

        void BuildPuddleAndRing()
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "SprayPuddle";
            p.transform.SetParent(transform, false);
            p.transform.localPosition = new Vector3(0f, 0.04f, 2.2f);
            p.transform.localScale = new Vector3(2.0f, 0.03f, 2.0f);
            p.GetComponent<Renderer>().sharedMaterial = Gfx.UnlitMat(new Color(0.28f, 0.62f, 1f));
            Gfx.StripCollider(p);
            _puddle = p.transform;

            // Subtle pulsing attention ring around the NPC until interacted
            var r = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            r.name = "InteractRing";
            r.transform.SetParent(transform, false);
            r.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            r.transform.localScale = new Vector3(2.4f, 0.02f, 2.4f);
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
            if (_ring != null) _ring.gameObject.SetActive(false);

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
                    if (d.localPosition.y < 0.05f) RespawnDrop(i);
                }

                if (_ring != null)
                {
                    float rs = 2.3f + Mathf.Sin(_t * 4f) * 0.25f;
                    _ring.localScale = new Vector3(rs, 0.02f, rs);
                }
            }

            if (_puddle != null)
            {
                float s = interacted
                    ? Mathf.Max(0.4f, _puddle.localScale.x - Time.deltaTime * 0.9f)
                    : 2.0f + Mathf.Sin(_t * 2.5f) * 0.22f;
                _puddle.localScale = new Vector3(s, 0.03f, s);
            }
        }
    }
}
