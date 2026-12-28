using System.Collections.Generic;
using System.IO;
using Furtuna.World;
using UnityEditor;
using UnityEngine;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Construieste suprafata Lacului Negru si a paraului. Meniu: Furtuna > Teren > 3. Construieste apa.
    /// </summary>
    public static class WaterBuilder
    {
        const string MeshFolder = "Assets/Furtuna/Meshes";
        const string MaterialFolder = "Assets/Furtuna/Materials";

        [MenuItem("Furtuna/Teren/3. Construieste apa")]
        public static void BuildMenu() => Build(Terrain.activeTerrain);

        public static void Build(Terrain terrain)
        {
            Directory.CreateDirectory(MeshFolder);
            var lakeMat = GetMaterial("Apa_Lac", new Vector4(1f, 0.3f, 0, 0), 0.35f, 0.5f);
            var streamMat = GetMaterial("Apa_Parau", new Vector4(1f, 0.25f, 0, 0), 0.9f, 1.8f);
            streamMat.SetFloat("_DepthDistance", 1.2f);
            streamMat.SetFloat("_Clarity", 0.9f);
            streamMat.SetFloat("_FoamDistance", 0.2f);
            streamMat.SetFloat("_EdgeFade", 0.35f);
            lakeMat.SetFloat("_EdgeFade", 0.12f);

            var root = GameObject.Find("Apa") ?? new GameObject("Apa");
            for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            var sky = root.GetComponent<SkyReflection>() ?? root.AddComponent<SkyReflection>();
            if (sky.Sky == null) sky.Sky = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Furtuna/Skies/kloppenheim_06_4k.hdr");
            sky.Apply();

            CreateObject("Lacul Negru", BuildLakeMesh(), lakeMat, root.transform);
            CreateObject("Parau", BuildStreamMesh(terrain), streamMat, root.transform);
            Debug.Log("[Furtuna] Apa a fost construita.");
        }

        static Material GetMaterial(string name, Vector4 flow, float waveScale, float waveSpeed)
        {
            Directory.CreateDirectory(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Furtuna/Water"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("Furtuna/Water");
            m.SetVector("_FlowDirection", flow);
            m.SetFloat("_WaveScale", waveScale);
            m.SetFloat("_WaveSpeed", waveSpeed);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void CreateObject(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            Undo.RegisterCreatedObjectUndo(go, "Apa");
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // Grila de 1.5 m peste elipsa lacului, putin mai mare decat malul
        static Mesh BuildLakeMesh()
        {
            Vector2 c = WorldLayout.LakeCenter, r = WorldLayout.LakeRadius * 1.25f;
            float cell = 1.5f;
            int nx = Mathf.CeilToInt(r.x * 2f / cell), nz = Mathf.CeilToInt(r.y * 2f / cell);
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                float wx = c.x - r.x + x * cell, wz = c.y - r.y + z * cell;
                verts.Add(new Vector3(wx, WorldLayout.WaterLevel, wz));
                uvs.Add(new Vector2(wx, wz));
            }
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                var center = new Vector2(c.x - r.x + (x + 0.5f) * cell, c.y - r.y + (z + 0.5f) * cell);
                if (WorldLayout.LakeFactor(center) > 1.22f) continue;
                int i = z * (nx + 1) + x;
                tris.Add(i); tris.Add(i + nx + 1); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + nx + 1); tris.Add(i + nx + 2);
            }
            var mesh = new Mesh { name = "LaculNegru" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, "LaculNegru");
        }

        // Panglica de apa care urmeaza albia paraului si coboara mereu spre lac
        static Mesh BuildStreamMesh(Terrain terrain)
        {
            var pts = new List<Vector2>();
            var line = WorldLayout.Stream;
            for (int i = 0; i < line.Length - 1; i++)
            {
                float len = Vector2.Distance(line[i], line[i + 1]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / 1.5f));
                for (int s = 0; s < steps; s++) pts.Add(Vector2.Lerp(line[i], line[i + 1], s / (float)steps));
            }
            pts.Add(line[line.Length - 1]);

            // Mai lata decat albia: malurile o acopera, iar linia apei apare acolo unde le intersecteaza
            float halfWidth = WorldLayout.StreamWidth * 0.7f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float level = float.MaxValue;
            float dist = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 dir = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                Vector2 side = new Vector2(-dir.y, dir.x);
                float bed = terrain.SampleHeight(new Vector3(pts[i].x, 0, pts[i].y)) + terrain.transform.position.y;
                level = Mathf.Min(level, bed + 0.5f);
                level = Mathf.Max(level, WorldLayout.WaterLevel);
                if (i > 0) dist += Vector2.Distance(pts[i], pts[i - 1]);
                Vector2 l = pts[i] + side * halfWidth, r = pts[i] - side * halfWidth;
                verts.Add(new Vector3(l.x, level, l.y));
                verts.Add(new Vector3(r.x, level, r.y));
                uvs.Add(new Vector2(0, dist));
                uvs.Add(new Vector2(1, dist));
                if (i > 0)
                {
                    int b = (i - 1) * 2;
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                }
            }
            var mesh = new Mesh { name = "Parau" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, "Parau");
        }
    }
}
