using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Transforma modelele Poly Haven in prefaburi gata de folosit (materiale URP, LOD, collidere)
    /// si decupeaza smocurile de iarba pentru teren. Meniu: Furtuna > Vegetatie.
    /// </summary>
    public static class VegetationPrefabBuilder
    {
        const string ModelRoot = "Assets/Furtuna/Models/Vegetatie";
        const string PrefabRoot = "Assets/Furtuna/Prefabs/Vegetatie";
        const string MaterialRoot = "Assets/Furtuna/Materials/Vegetatie";
        const string GrassFolder = "Assets/Furtuna/Textures/Iarba";

        // Modele cu frunze transparente (alpha clip, vizibile din ambele parti)
        static readonly HashSet<string> Foliage = new HashSet<string> { "fern_02", "nettle_plant", "dry_branches_medium_01" };
        // Modele pe care jucatorul nu trebuie sa le traverseze
        static readonly HashSet<string> Solid = new HashSet<string> { "rock_moss_set_01", "rock_moss_set_02", "boulder_01", "tree_stump_01", "dead_tree_trunk_02" };

        [MenuItem("Furtuna/Vegetatie/1. Pregateste modelele")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(PrefabRoot);
            Directory.CreateDirectory(MaterialRoot);
            foreach (var dir in Directory.GetDirectories(ModelRoot))
            {
                string id = Path.GetFileName(dir);
                string fbx = $"{ModelRoot}/{id}/{id}.fbx";
                if (!File.Exists(fbx)) continue;
                var mat = BuildMaterial(id, $"{ModelRoot}/{id}/textures");
                BuildPrefabs(id, fbx, mat);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Furtuna] Prefaburile de vegetatie sunt gata.");
        }

        // ---------------------------------------------------------------- materiale

        static string Find(string folder, params string[] patterns)
        {
            if (!Directory.Exists(folder)) return null;
            foreach (var p in patterns)
            {
                var f = Directory.GetFiles(folder, p).FirstOrDefault(x => !x.EndsWith(".meta"));
                if (f != null) return f.Replace("\\", "/");
            }
            return null;
        }

        static Material BuildMaterial(string id, string texFolder)
        {
            string diff = Find(texFolder, "*_diff_*.jpg", "*_diff_*.png");
            string alpha = Find(texFolder, "*_alpha_*.png", "*_alpha_*.jpg");
            string normal = Find(texFolder, "*_nor_gl_*.jpg", "*_nor_gl_*.png", "*_nor_gl_*.exr");
            bool foliage = Foliage.Contains(id);

            if (normal != null)
            {
                var ni = (TextureImporter)AssetImporter.GetAtPath(normal);
                if (ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
            }

            // Pentru plante: combinam culoarea cu transparenta intr-o singura textura RGBA
            string baseMap = diff;
            if (foliage && diff != null && alpha != null)
            {
                baseMap = $"{texFolder}/{id}_baseRGBA.png";
                if (!File.Exists(baseMap))
                {
                    var c = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    c.LoadImage(File.ReadAllBytes(diff));
                    var a = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                    a.LoadImage(File.ReadAllBytes(alpha));
                    if (a.width != c.width) a = Resize(a, c.width, c.height);
                    var cp = c.GetPixels32();
                    var ap = a.GetPixels32();
                    for (int i = 0; i < cp.Length; i++) cp[i].a = ap[i].r;
                    var o = new Texture2D(c.width, c.height, TextureFormat.RGBA32, true);
                    o.SetPixels32(cp);
                    o.Apply();
                    File.WriteAllBytes(baseMap, o.EncodeToPNG());
                    AssetDatabase.ImportAsset(baseMap);
                }
                var bi = (TextureImporter)AssetImporter.GetAtPath(baseMap);
                bi.alphaIsTransparency = true;
                bi.mipMapsPreserveCoverage = true;
                bi.alphaTestReferenceValue = 0.5f;
                bi.SaveAndReimport();
            }

            string matPath = $"{MaterialRoot}/{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            if (baseMap != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
            m.SetColor("_BaseColor", Color.white);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", foliage ? 0.3f : 0.18f);
            m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;

            if (foliage)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.45f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.SetOverrideTag("RenderType", "TransparentCutout");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Resize(Texture2D src, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return dst;
        }

        // ---------------------------------------------------------------- prefaburi

        static void BuildPrefabs(string id, string fbxPath, Material mat)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var children = model.transform.Cast<Transform>().ToList();
            bool hasLods = children.Count > 1 && children.Any(c => c.name.EndsWith("_LOD1"));

            var imp = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
            if (imp.generateMeshLods == hasLods) { imp.generateMeshLods = !hasLods; imp.SaveAndReimport(); model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath); children = model.transform.Cast<Transform>().ToList(); }

            if (hasLods || children.Count == 0)
            {
                SavePrefab(id, model, children, mat, hasLods);
            }
            else
            {
                foreach (var child in children)
                    SavePrefab(child.name.Replace("_LOD0", ""), model, new List<Transform> { child }, mat, false);
            }
        }

        static void SavePrefab(string name, GameObject model, List<Transform> parts, Material mat, bool lodGroup)
        {
            string id = model.name;
            var root = new GameObject(name);
            var renderersPerLod = new List<Renderer[]>();

            if (parts.Count == 0)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.transform.SetParent(root.transform, false);
                inst.transform.localPosition = Vector3.zero;
            }
            else
            {
                foreach (var part in parts.OrderBy(p => p.name))
                {
                    var copy = Object.Instantiate(part.gameObject, root.transform);
                    copy.name = part.name;
                    copy.transform.localPosition = Vector3.zero;
                    copy.transform.localRotation = part.localRotation;
                    renderersPerLod.Add(copy.GetComponentsInChildren<Renderer>());
                }
            }

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                r.shadowCastingMode = Foliage.Contains(id) ? ShadowCastingMode.On : ShadowCastingMode.On;
            }

            if (lodGroup)
            {
                var lg = root.AddComponent<LODGroup>();
                float[] heights = { 0.4f, 0.15f, 0.05f, 0.01f };
                var lods = new LOD[renderersPerLod.Count];
                for (int i = 0; i < lods.Length; i++) lods[i] = new LOD(heights[Mathf.Min(i, heights.Length - 1)], renderersPerLod[i]);
                lg.SetLODs(lods);
                lg.RecalculateBounds();
            }

            if (Solid.Contains(id))
            {
                // Coliziunea sta pe obiectul care are plasa (aceeasi rotatie si forma ca piatra vizibila).
                // La modelele cu LOD folosim un LOD mai simplu (LOD1), suficient de precis si mai rapid.
                var filters = root.GetComponentsInChildren<MeshFilter>();
                var mf = filters.Length > 1 ? filters[1] : filters[0];
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }

            GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(root));

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/{name}.prefab");
            Object.DestroyImmediate(root);
        }

        // ---------------------------------------------------------------- iarba

        [MenuItem("Furtuna/Vegetatie/2. Decupeaza smocurile de iarba")]
        public static void CutGrassMenu()
        {
            string temp = System.Environment.GetEnvironmentVariable("TEMP");
            CutGrass(Path.Combine(temp, "grass_medium_01_Diffuse.png"), Path.Combine(temp, "grass_medium_01_Alpha.png"));
        }

        /// <summary>
        /// Textura grass_medium_01 are in partea de jos 5 smocuri de iarba fotografiate.
        /// Le decupam (dreptunghiuri aproximative, apoi strangem pe transparenta).
        /// </summary>
        public static void CutGrass(string diffusePath, string alphaPath)
        {
            Directory.CreateDirectory(GrassFolder);
            var c = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            c.LoadImage(File.ReadAllBytes(diffusePath));
            var a = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            a.LoadImage(File.ReadAllBytes(alphaPath));
            int W = c.width, H = c.height;
            float s = W / 1024f;

            // Dreptunghiuri in coordonate de imagine 1024 (x0, y0 sus, x1, y1 jos)
            int[][] rects =
            {
                new[] { 195, 760, 505, 897 },
                new[] { 595, 770, 845, 895 },
                new[] { 20, 885, 205, 998 },
                new[] { 245, 914, 510, 1006 },
                new[] { 580, 885, 810, 1015 },
            };

            var cp = c.GetPixels32();
            var ap = a.GetPixels32();
            for (int k = 0; k < rects.Length; k++)
            {
                int x0 = Mathf.RoundToInt(rects[k][0] * s), x1 = Mathf.RoundToInt(rects[k][2] * s);
                int yTop = Mathf.RoundToInt(rects[k][1] * s), yBot = Mathf.RoundToInt(rects[k][3] * s);
                int ty0 = H - yBot, ty1 = H - yTop; // textura are originea jos

                // Strangem dreptunghiul pe pixelii vizibili
                int minX = x1, maxX = x0, minY = ty1, maxY = ty0;
                for (int y = ty0; y < ty1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (ap[y * W + x].r > 40)
                    {
                        minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                    }
                }
                int w = maxX - minX + 1, h = maxY - minY + 1;
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int src = (minY + y) * W + (minX + x);
                    var col = cp[src];
                    col.a = ap[src].r;
                    px[y * w + x] = col;
                }
                // Extindem culoarea sub pixelii transparenti, ca marginile sa nu iasa negre in mipmap-uri
                Dilate(px, w, h, 4);

                var o = new Texture2D(w, h, TextureFormat.RGBA32, false);
                o.SetPixels32(px);
                o.Apply();
                string outPath = $"{GrassFolder}/smoc_iarba_{k + 1}.png";
                File.WriteAllBytes(outPath, o.EncodeToPNG());
                AssetDatabase.ImportAsset(outPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
                ti.alphaIsTransparency = true;
                ti.mipMapsPreserveCoverage = true;
                ti.alphaTestReferenceValue = 0.5f;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
                Debug.Log($"[Furtuna] Smoc {k + 1}: {w}x{h}px");
            }
        }

        static void Dilate(Color32[] px, int w, int h, int passes)
        {
            var valid = new bool[px.Length];
            for (int i = 0; i < px.Length; i++) valid[i] = px[i].a > 40;
            for (int p = 0; p < passes; p++)
            {
                var copy = (Color32[])px.Clone();
                var was = (bool[])valid.Clone();
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (was[i]) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                        int j = yy * w + xx;
                        if (!was[j]) continue;
                        r += copy[j].r; g += copy[j].g; b += copy[j].b; n++;
                    }
                    if (n > 0) { px[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), copy[i].a); valid[i] = true; }
                }
            }
        }
    }
}
