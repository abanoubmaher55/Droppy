using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SaveWaterEG
{
    // Fixed top-down orthographic camera that frames the WHOLE city once, shown
    // in the HUD. Draws the route from the player to the fault as a dashed line
    // on top of the map view, plus a live blue dot for the player and a red dot
    // for the fault.
    public class MinimapRig : MonoBehaviour
    {
        public const int MarkerLayer = 8;   // unnamed user layer is fine
        const float DotY = 150f;            // dots float above the city, under the camera

        public Transform target;            // player
        public Transform faultDot;

        Camera _cam;
        Transform _playerDot;
        RoadGraph _graph;
        Vector3 _goal;
        Vector3 _center;
        bool _hasGoal;

        float _half = 70f;                  // world half-extent shown by the map
        RectTransform _view;                // the RawImage we draw the route on
        readonly List<RectTransform> _segs = new List<RectTransform>();
        float _timer;

        public static MinimapRig Create(RawImage view, Camera mainCam, RoadGraph graph, float halfExtent)
        {
            return Create(view, mainCam, graph, halfExtent, Vector3.zero);
        }

        public static MinimapRig Create(RawImage view, Camera mainCam, RoadGraph graph, float halfExtent, Vector3 center)
        {
            var go = new GameObject("MinimapRig");
            var rig = go.AddComponent<MinimapRig>();
            rig._graph = graph;
            rig._half = Mathf.Max(20f, halfExtent);
            rig._center = center;

            var camGo = new GameObject("MinimapCamera");
            camGo.transform.SetParent(go.transform, false);
            rig._cam = camGo.AddComponent<Camera>();
            rig._cam.orthographic = true;
            rig._cam.orthographicSize = rig._half;
            rig._cam.clearFlags = CameraClearFlags.SolidColor;
            rig._cam.backgroundColor = new Color(0.36f, 0.55f, 0.40f);
            rig._cam.nearClipPlane = 1f;
            rig._cam.farClipPlane = 500f;
            var rt = new RenderTexture(512, 512, 16);
            rig._cam.targetTexture = rt;
            rig._cam.cullingMask = ~(1 << 5); // everything except the UI layer

            // one fixed frame of the whole map: straight down from above the city centre
            rig._cam.transform.position = new Vector3(center.x, 260f, center.z);
            rig._cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            if (view != null)
            {
                view.texture = rt;
                view.color = Color.white;
                rig._view = view.rectTransform;
                rig.BuildLine(48);
                var drag = view.gameObject.AddComponent<MinimapOrbitDrag>();
                drag.followCam = mainCam != null ? mainCam.GetComponent<FollowCamera>() : null;
            }

            // main camera must NOT render the marker dots
            if (mainCam != null) mainCam.cullingMask = mainCam.cullingMask & ~(1 << MarkerLayer);

            float dotScale = Mathf.Max(1f, rig._half / 80f);
            rig._playerDot = MakeDot(new Color(0.15f, 0.45f, 1f), 3.2f * dotScale);
            rig.faultDot = MakeDot(new Color(1f, 0.15f, 0.1f), 4.2f * dotScale);
            rig.faultDot.gameObject.SetActive(false);
            return rig;
        }

        static Transform MakeDot(Color c, float size)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            d.name = "MinimapDot";
            d.transform.localScale = Vector3.one * size;
            d.GetComponent<Renderer>().sharedMaterial = Gfx.UnlitMat(c);
            Gfx.StripCollider(d);
            SetLayerRecursively(d, MarkerLayer);
            return d.transform;
        }

        public static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursively(c.gameObject, layer);
        }

        // ---- route line (drawn in the HUD over the map image) ----

        void BuildLine(int count)
        {
            if (_view == null) return;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("seg", typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_view, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                var img = go.AddComponent<Image>();
                img.color = new Color(1f, 0.86f, 0.15f, 0.95f);
                img.raycastTarget = false;
                go.SetActive(false);
                _segs.Add(rt);
            }
        }

        // world XZ -> local point inside the map image
        Vector2 ToLocal(Vector3 world)
        {
            float u = (world.x - _center.x + _half) / (2f * _half);
            float v = (world.z - _center.z + _half) / (2f * _half);
            return new Vector2((u - 0.5f) * _view.rect.width, (v - 0.5f) * _view.rect.height);
        }

        void RefreshRoute()
        {
            if (_view == null || _graph == null || target == null || !_hasGoal) return;

            int used = 0;
            var from = _graph.Nearest(target.position);
            var to = _graph.Nearest(_goal);
            var path = _graph.Path(from, to);
            if (path != null && path.Count > 1)
            {
                var prev = ToLocal(target.position);
                for (int i = 1; i < path.Count && used < _segs.Count; i++)
                {
                    var cur = ToLocal(path[i].pos);
                    var seg = _segs[used];
                    Vector2 d = cur - prev;
                    float len = d.magnitude;
                    if (len < 1f) { prev = cur; continue; }
                    seg.gameObject.SetActive(true);
                    seg.anchoredPosition = prev;
                    seg.sizeDelta = new Vector2(len, 3.5f);
                    seg.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    used++;
                    prev = cur;
                }
            }
            for (int i = used; i < _segs.Count; i++) _segs[i].gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (target != null)
            {
                var p = target.position;
                if (_playerDot != null) _playerDot.position = new Vector3(p.x, DotY, p.z);
            }

            _timer -= Time.deltaTime;
            if (_timer <= 0f) { _timer = 0.25f; RefreshRoute(); }
        }

        public void SetGoal(Vector3 pos)
        {
            _goal = pos;
            _hasGoal = true;
            if (faultDot != null)
            {
                faultDot.position = new Vector3(pos.x, DotY, pos.z);
                faultDot.gameObject.SetActive(true);
            }
            RefreshRoute();
        }

        // kept for older call sites
        public void SetFault(Vector3 pos) { SetGoal(pos); }

        public void ClearFault()
        {
            _hasGoal = false;
            if (faultDot != null) faultDot.gameObject.SetActive(false);
            for (int i = 0; i < _segs.Count; i++) _segs[i].gameObject.SetActive(false);
        }
    }

    // Allows dragging directly on the minimap to rotate the 3D camera around the player.
    public class MinimapOrbitDrag : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public FollowCamera followCam;

        public void OnPointerDown(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (followCam == null) followCam = Object.FindFirstObjectByType<FollowCamera>();
            if (followCam != null) followCam.AddOrbit(e.delta.x * 0.35f, -e.delta.y * 0.25f);
        }
    }
}
