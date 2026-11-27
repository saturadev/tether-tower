using System.Collections.Generic;
using UnityEngine;

namespace Tether
{
    /// Small procedural meshes.
    public static class MeshKit
    {
        static Mesh torus, thinTorus, octa, quad, sphere, cube;

        public static Mesh Torus => torus ? torus : torus = MakeTorus(0.42f, 0.085f, 40, 12);
        public static Mesh ThinTorus => thinTorus ? thinTorus : thinTorus = MakeTorus(0.62f, 0.035f, 48, 8);
        public static Mesh Octa => octa ? octa : octa = MakeOcta();
        public static Mesh Quad => quad ? quad : quad = MakeQuad();
        public static Mesh Sphere => sphere ? sphere : sphere = Builtin(PrimitiveType.Sphere);
        public static Mesh Cube => cube ? cube : cube = Builtin(PrimitiveType.Cube);

        static Mesh Builtin(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);
            return m;
        }

        public static GameObject Obj(string name, Transform parent, Mesh mesh, Material mat, Vector3 lpos, Vector3 lscale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lpos;
            go.transform.localScale = lscale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static Mesh MakeTorus(float R, float r, int seg, int sides)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                for (int j = 0; j <= sides; j++)
                {
                    float b = j / (float)sides * Mathf.PI * 2f;
                    var nn = c * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    v.Add(c * R + nn * r); n.Add(nn); uv.Add(new Vector2(i / (float)seg, j / (float)sides));
                }
            }
            int w = sides + 1;
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < sides; j++)
            {
                int a0 = i * w + j, a1 = (i + 1) * w + j, a2 = a0 + 1, a3 = a1 + 1;
                tri.Add(a0); tri.Add(a2); tri.Add(a1);
                tri.Add(a1); tri.Add(a2); tri.Add(a3);
            }
            var m = new Mesh { name = "Torus" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh MakeOcta()
        {
            Vector3[] p = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            int[][] f = { new[] { 0, 4, 3 }, new[] { 0, 3, 5 }, new[] { 0, 5, 2 }, new[] { 0, 2, 4 }, new[] { 1, 3, 4 }, new[] { 1, 5, 3 }, new[] { 1, 2, 5 }, new[] { 1, 4, 2 } };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>(); var uv = new List<Vector2>();
            foreach (var t in f)
            {
                var a = p[t[0]]; var b = p[t[1]]; var c = p[t[2]];
                a.y *= 1.4f; b.y *= 1.4f; c.y *= 1.4f;
                var nn = Vector3.Cross(b - a, c - a).normalized;
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
                tri.Add(k); tri.Add(k + 2); tri.Add(k + 1);
            }
            var m = new Mesh { name = "Octa" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh MakeQuad()
        {
            var m = new Mesh { name = "Quad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateBounds();
            return m;
        }
    }
}
