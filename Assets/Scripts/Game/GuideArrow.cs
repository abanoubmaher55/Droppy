using System.Collections.Generic;
using UnityEngine;

namespace SaveWaterEG
{
    // One big yellow arrow lying on the road in front of the player, always
    // pointing down the route toward the fault. Recomputes the road path a few
    // times a second and turns smoothly, so it stays readable while walking.
    public class GuideArrow : MonoBehaviour
    {
        public Transform player;
        public RoadGraph graph;

        Transform _arrow;
        Material _mat;
        Vector3 _goal;
        bool _hasGoal;
        Vector3 _dir = Vector3.forward;
        float _timer;
        float _turn;

        public static GuideArrow Create(Transform parent)
        {
            var go = new GameObject("GuideArrow");
            if (parent != null) go.transform.SetParent(parent, false);
            var g = go.AddComponent<GuideArrow>();
            g._mat = Gfx.UnlitMat(new Color(1f, 0.84f, 0.08f));
            g._arrow = g.BuildArrow();
            g._arrow.gameObject.SetActive(false);
            return g;
        }

        Transform BuildArrow()
        {
            var root = new GameObject("arrow").transform;
            root.SetParent(transform, false);

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "shaft";
            shaft.transform.SetParent(root, false);
            shaft.transform.localPosition = new Vector3(0f, 0f, -0.5f);
            shaft.transform.localScale = new Vector3(1.0f, 0.10f, 2.6f);
            shaft.GetComponent<Renderer>().sharedMaterial = _mat;
            Gfx.StripCollider(shaft);

            for (int s = -1; s <= 1; s += 2)
            {
                var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                head.name = "head";
                head.transform.SetParent(root, false);
                head.transform.localPosition = new Vector3(s * 0.62f, 0f, 0.85f);
                head.transform.localRotation = Quaternion.Euler(0f, s * 45f, 0f);
                head.transform.localScale = new Vector3(1.0f, 0.10f, 2.0f);
                head.GetComponent<Renderer>().sharedMaterial = _mat;
                Gfx.StripCollider(head);
            }
            return root;
        }

        public void SetGoal(Vector3 worldGoal)
        {
            _goal = worldGoal;
            _hasGoal = true;
            _timer = 0f;
            if (_arrow != null) _arrow.gameObject.SetActive(true);
        }

        public void Hide()
        {
            _hasGoal = false;
            if (_arrow != null) _arrow.gameObject.SetActive(false);
        }

        void Recompute()
        {
            if (player == null || graph == null) return;

            Vector3 aim = _goal;
            var from = graph.Nearest(player.position);
            var to = graph.Nearest(_goal);
            var path = graph.Path(from, to);
            if (path != null && path.Count > 1)
            {
                aim = path[path.Count - 1].pos;
                for (int i = 1; i < path.Count; i++)
                {
                    if ((path[i].pos - player.position).sqrMagnitude > 9f) { aim = path[i].pos; break; }
                }
            }

            Vector3 d = aim - player.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.04f) _dir = d.normalized;
        }

        void LateUpdate()
        {
            if (!_hasGoal || _arrow == null || player == null) return;

            _timer -= Time.deltaTime;
            if (_timer <= 0f) { _timer = 0.3f; Recompute(); }

            Vector3 pos = player.position + _dir * 3.6f;
            pos.y = 0.16f;
            _arrow.position = pos;

            Quaternion want = Quaternion.LookRotation(_dir);
            _arrow.rotation = Quaternion.Slerp(_arrow.rotation, want, 10f * Time.deltaTime);

            _turn = 1f + Mathf.Sin(Time.time * 4f) * 0.06f;
            _arrow.localScale = new Vector3(_turn, 1f, _turn);
        }
    }
}
