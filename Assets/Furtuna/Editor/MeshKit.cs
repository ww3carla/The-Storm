using System.Collections.Generic;
using UnityEngine;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Construieste plase din cutii (barne, scanduri, pietre) cu UV in metri,
    /// ca texturile sa aiba aceeasi marime pe toate piesele. O sub-plasa pe material.
    /// </summary>
    public class MeshKit
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<List<int>> _tris = new List<List<int>>();

        public MeshKit(int materialCount)
        {
            for (int i = 0; i < materialCount; i++) _tris.Add(new List<int>());
        }

        static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };

        /// <summary>Cutie cu centrul c, dimensiunile s, rotatia r. UV: o textura la fiecare "tile" metri, fibra pe latura lunga.</summary>
        public void Box(Vector3 c, Vector3 s, Quaternion r, int sub, float tile, Vector2 uvOffset = default)
        {
            for (int k = 0; k < 3; k++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int i = (k + 1) % 3, j = (k + 2) % 3;
                int ua = s[i] >= s[j] ? i : j;
                int va = ua == i ? j : i;
                Vector3 n = r * (Axes[k] * sign);
                Vector3 fc = c + r * (Axes[k] * (s[k] * 0.5f * sign));
                Vector3 U = r * (Axes[ua] * (s[ua] * 0.5f));
                Vector3 V = r * (Axes[va] * (s[va] * 0.5f));
                Vector3 p0 = fc - U - V, p1 = fc + U - V, p2 = fc + U + V, p3 = fc - U + V;
                float uMax = s[ua] / tile, vMax = s[va] / tile;
                Quad(p0, p1, p2, p3, n, sub,
                     uvOffset + new Vector2(0, 0), uvOffset + new Vector2(uMax, 0),
                     uvOffset + new Vector2(uMax, vMax), uvOffset + new Vector2(0, vMax));
            }
        }

        public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, int sub, Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3)
        {
            int b = _v.Count;
            _v.Add(p0); _v.Add(p1); _v.Add(p2); _v.Add(p3);
            _n.Add(n); _n.Add(n); _n.Add(n); _n.Add(n);
            _uv.Add(t0); _uv.Add(t1); _uv.Add(t2); _uv.Add(t3);
            bool front = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) > 0f;
            var t = _tris[sub];
            if (front) { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
            else { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
        }

        /// <summary>Triunghi (pentru frontoane).</summary>
        public void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 n, int sub, float tile)
        {
            int b = _v.Count;
            _v.Add(p0); _v.Add(p1); _v.Add(p2);
            _n.Add(n); _n.Add(n); _n.Add(n);
            Vector3 right = Vector3.Cross(Vector3.up, n).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            _uv.Add(new Vector2(Vector3.Dot(p0, right), p0.y) / tile);
            _uv.Add(new Vector2(Vector3.Dot(p1, right), p1.y) / tile);
            _uv.Add(new Vector2(Vector3.Dot(p2, right), p2.y) / tile);
            bool front = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) > 0f;
            var t = _tris[sub];
            if (front) { t.Add(b); t.Add(b + 1); t.Add(b + 2); }
            else { t.Add(b); t.Add(b + 2); t.Add(b + 1); }
        }

        public bool IsEmpty => _v.Count == 0;

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetUVs(0, _uv);
            m.subMeshCount = _tris.Count;
            for (int i = 0; i < _tris.Count; i++) m.SetTriangles(_tris[i], i);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
