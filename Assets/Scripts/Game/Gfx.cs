using UnityEngine;

namespace SaveWaterEG
{
    // Material helpers that are safe in the built-in render pipeline.
    // Every lookup goes through Shader.Find with fallbacks so nothing renders pink.
    public static class Gfx
    {
        static Shader _lit;
        static Shader _unlit;

        public static Shader Lit()
        {
            if (_lit == null)
            {
                _lit = Shader.Find("Standard");
                if (_lit == null) _lit = Shader.Find("Mobile/Diffuse");
                if (_lit == null) _lit = Shader.Find("Legacy Shaders/Diffuse");
                if (_lit == null) _lit = Shader.Find("Unlit/Color");
            }
            return _lit;
        }

        public static Shader Unlit()
        {
            if (_unlit == null)
            {
                _unlit = Shader.Find("Unlit/Color");
                if (_unlit == null) _unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (_unlit == null) _unlit = Shader.Find("Sprites/Default");
            }
            return _unlit;
        }

        public static Material Mat(Color c)
        {
            var m = new Material(Lit());
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        public static Material UnlitMat(Color c)
        {
            var m = new Material(Unlit());
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        // Builds a crisp extruded 3D arrow mesh pointing along +Z.
        public static Mesh CreateArrowMesh(float shaftWidth, float shaftLength, float headWidth, float headLength, float height)
        {
            float sw = shaftWidth * 0.5f;
            float hw = headWidth * 0.5f;
            float total = shaftLength + headLength;
            float zTail = -total * 0.5f;
            float zShoulder = zTail + shaftLength;
            float zTip = zTail + total;

            Vector2[] poly =
            {
                new Vector2(0f, zTip),
                new Vector2(hw, zShoulder),
                new Vector2(sw, zShoulder),
                new Vector2(sw, zTail),
                new Vector2(-sw, zTail),
                new Vector2(-sw, zShoulder),
                new Vector2(-hw, zShoulder),
            };

            int n = poly.Length;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            // Top face (y = height)
            int topStart = verts.Count;
            for (int i = 0; i < n; i++) verts.Add(new Vector3(poly[i].x, height, poly[i].y));
            tris.Add(topStart + 0); tris.Add(topStart + 1); tris.Add(topStart + 6);
            tris.Add(topStart + 2); tris.Add(topStart + 3); tris.Add(topStart + 4);
            tris.Add(topStart + 2); tris.Add(topStart + 4); tris.Add(topStart + 5);

            // Bottom face (y = 0)
            int botStart = verts.Count;
            for (int i = 0; i < n; i++) verts.Add(new Vector3(poly[i].x, 0f, poly[i].y));
            tris.Add(botStart + 0); tris.Add(botStart + 6); tris.Add(botStart + 1);
            tris.Add(botStart + 2); tris.Add(botStart + 4); tris.Add(botStart + 3);
            tris.Add(botStart + 2); tris.Add(botStart + 5); tris.Add(botStart + 4);

            // Side walls (flat-shaded per edge)
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                int s = verts.Count;
                verts.Add(new Vector3(poly[i].x, 0f, poly[i].y));
                verts.Add(new Vector3(poly[j].x, 0f, poly[j].y));
                verts.Add(new Vector3(poly[j].x, height, poly[j].y));
                verts.Add(new Vector3(poly[i].x, height, poly[i].y));
                tris.Add(s + 0); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s + 0); tris.Add(s + 2); tris.Add(s + 3);
            }

            var mesh = new Mesh { name = "SWG_Arrow3D" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Makes a colored primitive with the lit material.
        public static GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color color, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (parent != null) go.transform.SetParent(parent, true);
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = Mat(color);
            return go;
        }

        // Removes the auto collider primitives come with (we add our own where needed).
        public static void StripCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
        }
    }
}
