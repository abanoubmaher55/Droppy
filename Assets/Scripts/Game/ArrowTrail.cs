using System.Collections.Generic;
using UnityEngine;

namespace SaveWaterEG
{
    // Pooled 3D yellow arrows laid on the road as breadcrumbs toward the fault.
    // Each arrow is two boxes (shaft + V head), unlit, gently bobbing.
    public class ArrowTrail : MonoBehaviour
    {
        const int Pool = 20;
        readonly List<Transform> _arrows = new List<Transform>();
        Material _mat;
        Material _outlineMat;
        Mesh _mesh;
        float _t;

        public static ArrowTrail Create(Transform parent)
        {
            var go = new GameObject("ArrowTrail");
            if (parent != null) go.transform.SetParent(parent, false);
            var a = go.AddComponent<ArrowTrail>();
            a._mat = Gfx.UnlitMat(new Color(1f, 0.86f, 0.04f));
            a._outlineMat = Gfx.UnlitMat(new Color(0.55f, 0.34f, 0.02f));
            a._mesh = Gfx.CreateArrowMesh(0.52f, 1.05f, 1.45f, 1.0f, 0.12f);
            for (int i = 0; i < Pool; i++)
            {
                var ar = a.BuildArrow();
                ar.gameObject.SetActive(false);
                a._arrows.Add(ar);
            }
            return a;
        }

        Transform BuildArrow()
        {
            var root = new GameObject("Arrow").transform;
            root.SetParent(transform, false);

            var outline = new GameObject("outline", typeof(MeshFilter), typeof(MeshRenderer));
            outline.transform.SetParent(root, false);
            outline.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            outline.transform.localScale = new Vector3(1.12f, 0.7f, 1.08f);
            outline.GetComponent<MeshFilter>().sharedMesh = _mesh;
            outline.GetComponent<MeshRenderer>().sharedMaterial = _outlineMat;

            var body = new GameObject("body", typeof(MeshFilter), typeof(MeshRenderer));
            body.transform.SetParent(root, false);
            body.GetComponent<MeshFilter>().sharedMesh = _mesh;
            body.GetComponent<MeshRenderer>().sharedMaterial = _mat;

            return root;
        }

        // Lays arrows along the path points (world positions, player first).
        public void SetPath(List<Vector3> points)
        {
            int ai = 0;
            if (points != null && points.Count > 1)
            {
                for (int i = 1; i < points.Count && ai < Pool; i++, ai++)
                {
                    var a = _arrows[ai];
                    a.gameObject.SetActive(true);
                    Vector3 p = points[i]; p.y = 0.22f;
                    a.position = p;
                    Vector3 look = points[i] - points[i - 1]; look.y = 0;
                    if (look.sqrMagnitude > 0.01f) a.rotation = Quaternion.LookRotation(look);
                }
            }
            for (int i = ai; i < Pool; i++) _arrows[i].gameObject.SetActive(false);
        }

        public void ClearTrail()
        {
            foreach (var a in _arrows) a.gameObject.SetActive(false);
        }

        void Update()
        {
            _t = Time.time;
            float k = 1f + Mathf.Sin(_t * 5f) * 0.08f;
            foreach (var a in _arrows)
                if (a.gameObject.activeSelf) a.localScale = Vector3.one * k;
        }
    }
}
