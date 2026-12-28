using System.Collections.Generic;
using System.IO;
using Furtuna.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Construieste cladirile si locurile din poveste: cabana, coliba Ilincai, podul rupt,
    /// troita de la rascruce, debarcaderul, cercul ritualului si cercul de ciuperci.
    /// Meniu: Furtuna > Constructii.
    /// </summary>
    public static class BuildingBuilder
    {
        const string TexRoot = "Assets/Furtuna/Textures/Constructii";
        const string ModelRoot = "Assets/Furtuna/Models/Obiecte";
        const string MeshRoot = "Assets/Furtuna/Meshes/Constructii";
        const string MatRoot = "Assets/Furtuna/Materials/Constructii";

        static Terrain T => Terrain.activeTerrain;
        static float Ground(Vector2 p) => T.SampleHeight(new Vector3(p.x, 0, p.y)) + T.transform.position.y;
        static float Ground(Vector3 p) => T.SampleHeight(p) + T.transform.position.y;

        [MenuItem("Furtuna/Constructii/Construieste tot")]
        public static void BuildAll()
        {
            var root = ResetRoot("Constructii");
            AssetDatabase.DeleteAsset(MeshRoot); // plasele vechi se refac de la zero
            Directory.CreateDirectory(MeshRoot);
            Directory.CreateDirectory(MatRoot);
            AssetDatabase.Refresh();
            PrepareModels();
            BuildCabin(root);
            BuildWitchHut(root);
            BuildBridge(root);
            BuildWaysideCross(root);
            BuildPier(root);
            BuildRitualCircle(root);
            BuildMushroomRing(root);
            ClearVegetationAround();
            Debug.Log("[Furtuna] Constructiile sunt gata.");
        }

        // ================================================================ materiale

        static Material Mat(string id, float smoothness = 0.15f, float normalScale = 1f)
        {
            string path = $"{MatRoot}/{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            string dir = $"{TexRoot}/{id}";
            var nrmPath = $"{dir}/{id}_normal.jpg";
            var ni = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
            if (ni != null && ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{id}_diff.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath));
            m.SetFloat("_BumpScale", normalScale);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ColorMat(string name, Color c, float smoothness, bool transparent = false)
        {
            string path = $"{MatRoot}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetOverrideTag("RenderType", "Transparent");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================ utilitare

        static Transform ResetRoot(string name)
        {
            var go = GameObject.Find("/" + name);
            if (go != null) Object.DestroyImmediate(go);
            return new GameObject(name).transform;
        }

        static Transform Group(Transform parent, string name, Vector3 pos, float yaw)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.position = pos;
            g.rotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        static GameObject Part(Transform parent, string name, MeshKit kit, Material[] mats, bool collider)
        {
            if (kit.IsEmpty) return null;
            // Nume unic dupa calea in ierarhie (ex. Cabana_Usa_Canat), ca doua piese sa nu-si suprascrie plasa
            string fullName = name;
            for (var p = parent; p != null && p.name != "Constructii"; p = p.parent) fullName = p.name + "_" + fullName;
            string meshPath = $"{MeshRoot}/{fullName}.asset".Replace(" ", "_");
            var mesh = kit.Build(name);
            if (File.Exists(meshPath)) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        static void PrepareModels()
        {
            foreach (var dir in Directory.GetDirectories(ModelRoot))
            {
                string id = Path.GetFileName(dir);
                var imp = AssetImporter.GetAtPath($"{ModelRoot}/{id}/{id}.fbx") as ModelImporter;
                if (imp == null || imp.generateMeshLods) continue;
                imp.generateMeshLods = true;
                imp.maximumMeshLod = 4;
                imp.SaveAndReimport();
            }
        }

        /// <summary>Pune un model Poly Haven; optional cu collider cutie pe forma lui.</summary>
        static GameObject Prop(string id, Transform parent, Vector3 localPos, float yaw, Vector3 scale, bool collider = true, string name = null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{id}/{id}.fbx");
            if (model == null) { Debug.LogWarning($"[Furtuna] Lipseste modelul {id}"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = name ?? id;
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
            if (collider)
            {
                var b = new Bounds(); bool first = true;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                var bc = go.AddComponent<BoxCollider>();
                bc.center = go.transform.InverseTransformPoint(b.center);
                var ls = go.transform.lossyScale;
                var size = Quaternion.Inverse(go.transform.rotation) * b.size;
                bc.size = new Vector3(Mathf.Abs(size.x / ls.x), Mathf.Abs(size.y / ls.y), Mathf.Abs(size.z / ls.z));
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation;
            return go;
        }

        /// <summary>Recoloreaza un obiect (copie a materialului, ca originalul din FBX sa ramana neatins).</summary>
        static void Tint(GameObject go, Color multiply)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string path = $"{MatRoot}/{mats[i].name}_nuantat.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null)
                    {
                        m = new Material(mats[i]);
                        AssetDatabase.CreateAsset(m, path);
                    }
                    m.SetColor("_BaseColor", multiply);
                    EditorUtility.SetDirty(m);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        struct Opening
        {
            public float a0, a1, y0, y1;
            public Opening(float a0, float a1, float y0, float y1) { this.a0 = a0; this.a1 = a1; this.y0 = y0; this.y1 = y1; }
        }

        static List<Vector2> Subtract(float a, float b, float y0, float y1, List<Opening> holes)
        {
            var segs = new List<Vector2> { new Vector2(a, b) };
            foreach (var o in holes)
            {
                if (y1 <= o.y0 || y0 >= o.y1) continue;
                var next = new List<Vector2>();
                foreach (var s in segs)
                {
                    if (o.a1 <= s.x || o.a0 >= s.y) { next.Add(s); continue; }
                    if (o.a0 > s.x) next.Add(new Vector2(s.x, o.a0));
                    if (o.a1 < s.y) next.Add(new Vector2(o.a1, s.y));
                }
                segs = next;
            }
            segs.RemoveAll(s => s.y - s.x < 0.12f);
            return segs;
        }

        // Perete din barne orizontale. Pozitia "a" se masoara de la centrul peretelui.
        static void BeamWall(MeshKit k, int sub, Vector3 center, Vector3 dir, float length, float extend, float yStart, float yTop,
                             float h, float t, List<Opening> holes, System.Random rnd)
        {
            var rot = Quaternion.FromToRotation(Vector3.right, dir);
            for (float y = yStart; y + h <= yTop + 0.01f; y += h)
            {
                foreach (var seg in Subtract(-length / 2 - extend, length / 2 + extend, y, y + h, holes))
                {
                    float jitter = (float)(rnd.NextDouble() - 0.5) * 0.012f;
                    float thick = t + (float)(rnd.NextDouble() - 0.5) * 0.02f;
                    var c = center + dir * ((seg.x + seg.y) * 0.5f) + Vector3.up * (y + h * 0.5f + jitter);
                    k.Box(c, new Vector3(seg.y - seg.x, h * 0.97f, thick), rot, sub, 1.6f, new Vector2((float)rnd.NextDouble() * 5f, (float)rnd.NextDouble() * 5f));
                }
            }
        }

        // Perete din scanduri verticale (de la yBottom pana la linia acoperisului data de topAt)
        static void PlankWall(MeshKit k, int sub, Vector3 center, Vector3 dir, float length, float yBottom, System.Func<float, float> topAt,
                              float width, float t, List<Opening> holes, System.Random rnd, float tilt)
        {
            var baseRot = Quaternion.FromToRotation(Vector3.right, dir);
            for (float a = -length / 2 + width / 2; a <= length / 2 - width / 2 + 0.001f; a += width + 0.012f)
            {
                float top = topAt(a) + (float)(rnd.NextDouble() - 0.3) * 0.08f;
                // segmente verticale: scadem golurile care acopera aceasta scandura
                var parts = new List<Vector2> { new Vector2(yBottom, top) };
                foreach (var o in holes)
                {
                    if (a + width / 2 <= o.a0 || a - width / 2 >= o.a1) continue;
                    var next = new List<Vector2>();
                    foreach (var p in parts)
                    {
                        if (o.y1 <= p.x || o.y0 >= p.y) { next.Add(p); continue; }
                        if (o.y0 > p.x) next.Add(new Vector2(p.x, o.y0));
                        if (o.y1 < p.y) next.Add(new Vector2(o.y1, p.y));
                    }
                    parts = next;
                }
                foreach (var p in parts)
                {
                    if (p.y - p.x < 0.08f) continue;
                    var c = center + dir * a + Vector3.up * ((p.x + p.y) * 0.5f);
                    var rot = baseRot * Quaternion.Euler(0f, 0f, (float)(rnd.NextDouble() - 0.5) * tilt);
                    k.Box(c, new Vector3(width, p.y - p.x, t + (float)rnd.NextDouble() * 0.015f), rot, sub, 1.4f, new Vector2((float)rnd.NextDouble() * 5f, (float)rnd.NextDouble() * 5f));
                }
            }
        }

        // Acoperis in doua ape, coama pe axa X locala
        static void GableRoof(MeshKit k, int sub, float width, float depth, float wallTop, float ridge, float overhangSide, float overhangEave, float thick, float tile)
        {
            float half = depth / 2f;
            float angle = Mathf.Atan2(ridge - wallTop, half);
            float slopeLen = (half + overhangEave) / Mathf.Cos(angle);
            for (int side = -1; side <= 1; side += 2)
            {
                var dir = new Vector3(0f, -Mathf.Sin(angle), Mathf.Cos(angle) * side);
                var normal = new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle) * side);
                var c = new Vector3(0f, ridge, 0f) + dir * (slopeLen / 2f) + normal * (thick / 2f + 0.02f);
                var rot = Quaternion.LookRotation(dir, normal);
                k.Box(c, new Vector3(width + overhangSide * 2f, thick, slopeLen), rot, sub, tile);
            }
        }

        // ================================================================ cabana

        static void BuildCabin(Transform root)
        {
            var rnd = new System.Random(11);
            Vector2 c = WorldLayout.Cabin;
            Vector2 toPath = (new Vector2(112f, 244f) - c).normalized;
            float yaw = Mathf.Atan2(toPath.x, toPath.y) * Mathf.Rad2Deg + 180f; // fata (-Z local) spre carare
            var g = Group(root, "Cabana", new Vector3(c.x, Ground(c) + 0.35f, c.y), yaw);

            const float W = 7f, D = 5.5f, h = 0.24f, t = 0.22f;
            float Hw = 11 * h, Hr = Hw + 2.0f;
            var wood = Mat("weathered_brown_planks", 0.12f, 1.2f);
            var stone = Mat("rustic_stone_wall_02", 0.1f, 1.3f);
            var roof = Mat("roof_planks", 0.1f, 1.2f);
            var floor = Mat("wood_floor_worn", 0.25f);
            var bark = Mat("bark_brown_02", 0.1f, 1.3f);
            var glass = ColorMat("Geam", new Color(0.55f, 0.62f, 0.6f, 0.28f), 0.95f, true);

            // Golurile: usa si ferestrele (a = pozitia de-a lungul peretelui, y = inaltimea)
            var front = new List<Opening> { new Opening(-1.6f, -0.6f, 0f, 2.04f), new Opening(1.0f, 2.0f, 0.96f, 1.92f) };
            var back = new List<Opening> { new Opening(-0.5f, 0.5f, 0.96f, 1.68f) };
            var left = new List<Opening> { new Opening(-0.5f, 0.5f, 0.96f, 1.92f) };
            var right = new List<Opening>();

            var walls = new MeshKit(1);
            BeamWall(walls, 0, new Vector3(0, 0, -D / 2), Vector3.right, W, 0.22f, 0f, Hw, h, t, front, rnd);
            BeamWall(walls, 0, new Vector3(0, 0, D / 2), Vector3.left, W, 0.22f, 0f, Hw, h, t, back, rnd);
            BeamWall(walls, 0, new Vector3(-W / 2, 0, 0), Vector3.back, D, 0.22f, h / 2f, Hw + h / 2f, h, t, left, rnd);
            BeamWall(walls, 0, new Vector3(W / 2, 0, 0), Vector3.forward, D, 0.22f, h / 2f, Hw + h / 2f, h, t, right, rnd);
            // Frontoanele din scanduri verticale (peretii laterali)
            System.Func<float, float> gableTop = a => Hw + (Hr - Hw) * (1f - Mathf.Abs(a) / (D / 2f)) - 0.05f;
            PlankWall(walls, 0, new Vector3(-W / 2 - 0.05f, 0, 0), Vector3.back, D - 0.1f, Hw, gableTop, 0.22f, 0.04f, new List<Opening>(), rnd, 0f);
            PlankWall(walls, 0, new Vector3(W / 2 + 0.05f, 0, 0), Vector3.forward, D - 0.1f, Hw, gableTop, 0.22f, 0.04f, new List<Opening>(), rnd, 0f);
            // Grinzile tavanului si coama
            for (int i = -1; i <= 1; i++) walls.Box(new Vector3(i * 2.2f, Hw + 0.1f, 0), new Vector3(0.18f, 0.2f, D + 0.3f), Quaternion.identity, 0, 1.6f);
            walls.Box(new Vector3(0, Hr - 0.1f, 0), new Vector3(W + 0.9f, 0.2f, 0.2f), Quaternion.identity, 0, 1.6f);
            // Ramele ferestrelor
            void Frame(Vector3 center, Vector3 along, float w, float y0, float y1)
            {
                var r = Quaternion.FromToRotation(Vector3.right, along);
                walls.Box(center + Vector3.up * y0, new Vector3(w + 0.1f, 0.07f, t + 0.06f), r, 0, 1.6f);
                walls.Box(center + Vector3.up * y1, new Vector3(w + 0.1f, 0.07f, t + 0.06f), r, 0, 1.6f);
                walls.Box(center + along * (-w / 2) + Vector3.up * ((y0 + y1) / 2), new Vector3(0.07f, y1 - y0, t + 0.06f), r, 0, 1.6f);
                walls.Box(center + along * (w / 2) + Vector3.up * ((y0 + y1) / 2), new Vector3(0.07f, y1 - y0, t + 0.06f), r, 0, 1.6f);
                walls.Box(center + Vector3.up * ((y0 + y1) / 2), new Vector3(0.04f, y1 - y0, 0.05f), r, 0, 1.6f); // cruce in fereastra
            }
            Frame(new Vector3(1.5f, 0, -D / 2), Vector3.right, 1.0f, 0.96f, 1.92f);
            Frame(new Vector3(0f, 0, D / 2), Vector3.left, 1.0f, 0.96f, 1.68f);
            Frame(new Vector3(-W / 2, 0, 0f), Vector3.back, 1.0f, 0.96f, 1.92f);
            Part(g, "Pereti", walls, new[] { wood }, true);

            var roofKit = new MeshKit(1);
            GableRoof(roofKit, 0, W, D, Hw + 0.12f, Hr + 0.05f, 0.55f, 0.65f, 0.09f, 2.2f);
            Part(g, "Acoperis", roofKit, new[] { roof }, true);

            var stoneKit = new MeshKit(1);
            stoneKit.Box(new Vector3(0, -1.0f, 0), new Vector3(W + 0.5f, 2.0f, D + 0.5f), Quaternion.identity, 0, 2.0f); // temelia
            stoneKit.Box(new Vector3(-1.1f, -0.12f, -D / 2 - 0.55f), new Vector3(1.4f, 0.24f, 0.7f), Quaternion.identity, 0, 2.0f); // treapta
            stoneKit.Box(new Vector3(2.35f, 0.18f, 1.25f), new Vector3(1.3f, 0.36f, 1.5f), Quaternion.identity, 0, 2.0f); // vatra
            stoneKit.Box(new Vector3(3.05f, (Hr + 1.6f) / 2f, 1.25f), new Vector3(0.75f, Hr + 1.6f, 1.1f), Quaternion.identity, 0, 2.0f); // hornul
            Part(g, "Piatra", stoneKit, new[] { stone }, true);

            var floorKit = new MeshKit(1);
            floorKit.Box(new Vector3(0, -0.04f, 0), new Vector3(W - 0.1f, 0.08f, D - 0.1f), Quaternion.identity, 0, 2.0f);
            Part(g, "Podea", floorKit, new[] { floor }, true);

            // Usa (balama in stanga golului), separata ca sa poata fi animata
            var hinge = new GameObject("Usa").transform;
            hinge.SetParent(g, false);
            hinge.localPosition = new Vector3(-1.6f, 0f, -D / 2);
            var doorKit = new MeshKit(1);
            for (int i = 0; i < 5; i++) doorKit.Box(new Vector3(0.1f + i * 0.2f, 1.0f, 0f), new Vector3(0.19f, 2.0f, 0.06f), Quaternion.identity, 0, 1.4f, new Vector2(i * 0.37f, 0));
            doorKit.Box(new Vector3(0.5f, 0.4f, -0.05f), new Vector3(0.95f, 0.14f, 0.04f), Quaternion.identity, 0, 1.4f);
            doorKit.Box(new Vector3(0.5f, 1.6f, -0.05f), new Vector3(0.95f, 0.14f, 0.04f), Quaternion.identity, 0, 1.4f);
            Part(hinge, "Canat", doorKit, new[] { wood }, true);

            // Geamurile (lumina de la fereastra va fi pusa aici in faza 4)
            var glassKit = new MeshKit(1);
            glassKit.Box(new Vector3(1.5f, 1.44f, -D / 2), new Vector3(0.94f, 0.92f, 0.015f), Quaternion.identity, 0, 1f);
            glassKit.Box(new Vector3(0f, 1.32f, D / 2), new Vector3(0.94f, 0.68f, 0.015f), Quaternion.identity, 0, 1f);
            glassKit.Box(new Vector3(-W / 2, 1.44f, 0f), new Vector3(0.015f, 0.92f, 0.94f), Quaternion.identity, 0, 1f);
            var gl = Part(g, "Geamuri", glassKit, new[] { glass }, false);
            gl.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Mobila
            var inside = new GameObject("Mobila").transform;
            inside.SetParent(g, false);
            Prop("GothicBed_01", inside, new Vector3(-2.55f, 0f, 1.55f), 0f, Vector3.one, true, "Pat");
            Prop("WoodenTable_01", inside, new Vector3(-0.4f, 0f, 0.6f), 0f, new Vector3(1f, 1f, 1.35f), true, "Masa");
            Prop("WoodenChair_01", inside, new Vector3(-0.4f, 0f, -0.15f), 0f, Vector3.one * 0.46f, true, "Scaun");
            Prop("wooden_stool_02", inside, new Vector3(0.75f, 0f, 1.1f), 0f, Vector3.one * 2.5f, true, "Taburet");
            Prop("Rockingchair_01", inside, new Vector3(1.35f, 0f, 0.1f), -60f, Vector3.one, true, "Balansoar");
            Tint(Prop("Shelf_01", inside, new Vector3(0.9f, 0f, D / 2 - 0.3f), 180f, Vector3.one * 0.95f, true, "Raft"), new Color(0.42f, 0.33f, 0.24f));
            Tint(Prop("Barrel_01", inside, new Vector3(3.0f, 0f, -2.15f), 0f, Vector3.one, true, "Butoi"), new Color(0.5f, 0.36f, 0.3f));
            Prop("wooden_crate_01", inside, new Vector3(2.2f, 0f, -2.3f), 20f, Vector3.one, true, "Lada");
            Prop("wooden_bucket_02", inside, new Vector3(0.1f, 0f, -2.25f), 0f, Vector3.one, true, "Galeata");
            Prop("stone_fire_pit", inside, new Vector3(2.35f, 0.36f, 1.25f), 0f, Vector3.one * 0.72f, false, "Vatra_Foc");
            float tableTop = 0.55f * 1.35f;
            Prop("wicker_basket_01", inside, new Vector3(-0.95f, tableTop, 0.6f), 15f, Vector3.one, false, "Cos");
            Prop("wooden_bowl_01", inside, new Vector3(0.05f, tableTop, 0.7f), 0f, Vector3.one, false, "Castron");
            Prop("wooden_candlestick", inside, new Vector3(-0.35f, tableTop, 0.75f), 0f, Vector3.one, false, "Sfesnic");
            Prop("wooden_lantern_01", inside, new Vector3(-1.4f, 0f, -2.2f), 0f, Vector3.one, false, "Felinar");
        }

        // ================================================================ coliba Ilincai

        static void BuildWitchHut(Transform root)
        {
            var rnd = new System.Random(23);
            Vector2 c = WorldLayout.WitchHut;
            Vector2 toPath = (new Vector2(214f, 186f) - c).normalized;
            float yaw = Mathf.Atan2(toPath.x, toPath.y) * Mathf.Rad2Deg + 180f;
            const float W = 4.6f, D = 3.6f;
            float Hw = 2.0f, Hr = 3.95f;
            // Coliba sta pe cel mai jos colt, peretii coboara in pamant pe panta
            float yMin = float.MaxValue;
            var rotY = Quaternion.Euler(0, yaw, 0);
            foreach (var corner in new[] { new Vector3(-W / 2, 0, -D / 2), new Vector3(W / 2, 0, -D / 2), new Vector3(-W / 2, 0, D / 2), new Vector3(W / 2, 0, D / 2), Vector3.zero })
            {
                var w = rotY * corner + new Vector3(c.x, 0, c.y);
                yMin = Mathf.Min(yMin, Ground(w));
            }
            var g = Group(root, "Coliba Ilincai", new Vector3(c.x, yMin + 0.05f, c.y), yaw);

            var planks = Mat("old_planks_02", 0.08f, 1.4f);
            var bark = Mat("bark_brown_02", 0.08f, 1.3f);
            var reed = Mat("reed_roof_04", 0.05f, 1.6f);
            reed.SetColor("_BaseColor", new Color(0.78f, 0.66f, 0.5f));
            var stone = Mat("rustic_stone_wall_02", 0.1f, 1.3f);

            var front = new List<Opening> { new Opening(-0.45f, 0.45f, -1f, 1.75f) };
            var side = new List<Opening> { new Opening(-0.3f, 0.3f, 1.05f, 1.5f) };
            var none = new List<Opening>();
            System.Func<float, float> flat = a => Hw;
            System.Func<float, float> gable = a => Hw + (Hr - Hw) * (1f - Mathf.Abs(a) / (D / 2f)) - 0.08f;

            var kit = new MeshKit(1);
            PlankWall(kit, 0, new Vector3(0, 0, -D / 2), Vector3.right, W, -0.8f, flat, 0.21f, 0.05f, front, rnd, 2.5f);
            PlankWall(kit, 0, new Vector3(0, 0, D / 2), Vector3.left, W, -0.8f, flat, 0.21f, 0.05f, none, rnd, 2.5f);
            PlankWall(kit, 0, new Vector3(-W / 2, 0, 0), Vector3.back, D, -0.8f, gable, 0.21f, 0.05f, side, rnd, 2.5f);
            PlankWall(kit, 0, new Vector3(W / 2, 0, 0), Vector3.forward, D, -0.8f, gable, 0.21f, 0.05f, none, rnd, 2.5f);
            Part(g, "Pereti", kit, new[] { planks }, true);

            var frame = new MeshKit(1);
            foreach (var x in new[] { -W / 2, W / 2 })
            foreach (var z in new[] { -D / 2, D / 2 })
                frame.Box(new Vector3(x, (Hw - 0.8f) / 2f, z), new Vector3(0.17f, Hw + 0.8f, 0.17f), Quaternion.Euler(0, (float)rnd.NextDouble() * 20f, 0), 0, 1.5f);
            frame.Box(new Vector3(0, Hw + 0.05f, -D / 2), new Vector3(W + 0.2f, 0.15f, 0.15f), Quaternion.Euler(0, 0, 1.5f), 0, 1.5f);
            frame.Box(new Vector3(0, Hw + 0.05f, D / 2), new Vector3(W + 0.2f, 0.15f, 0.15f), Quaternion.Euler(0, 0, -1f), 0, 1.5f);
            frame.Box(new Vector3(0, Hr - 0.05f, 0), new Vector3(W + 0.6f, 0.16f, 0.16f), Quaternion.Euler(0, 0, 2.5f), 0, 1.5f);
            frame.Box(new Vector3(-0.53f, 0.9f, -D / 2), new Vector3(0.1f, 1.9f, 0.12f), Quaternion.identity, 0, 1.5f);
            frame.Box(new Vector3(0.53f, 0.9f, -D / 2), new Vector3(0.1f, 1.9f, 0.12f), Quaternion.identity, 0, 1.5f);
            Part(g, "Stalpi", frame, new[] { bark }, true);

            // Acoperisul de stuf: gros, abrupt si putin stramb
            var roofRoot = new GameObject("Acoperis_stuf").transform;
            roofRoot.SetParent(g, false);
            roofRoot.localRotation = Quaternion.Euler(0f, 0f, 2.5f);
            var roofKit = new MeshKit(1);
            GableRoof(roofKit, 0, W, D, Hw, Hr, 0.45f, 0.6f, 0.32f, 1.6f);
            Part(roofRoot, "Stuf", roofKit, new[] { reed }, true);

            var door = new GameObject("Usa").transform;
            door.SetParent(g, false);
            door.localPosition = new Vector3(-0.45f, 0f, -D / 2 - 0.02f);
            door.localRotation = Quaternion.Euler(0f, -35f, 0f); // intredeschisa
            var dk = new MeshKit(1);
            for (int i = 0; i < 4; i++) dk.Box(new Vector3(0.11f + i * 0.225f, 0.87f, 0f), new Vector3(0.21f, 1.72f + (float)rnd.NextDouble() * 0.06f, 0.05f), Quaternion.identity, 0, 1.4f, new Vector2(i * 0.41f, 0));
            Part(door, "Canat", dk, new[] { planks }, true);

            var inside = new GameObject("Mobila").transform;
            inside.SetParent(g, false);
            Prop("GothicCabinet_01", inside, new Vector3(0.9f, 0f, D / 2 - 0.55f), 180f, Vector3.one * 0.8f, true, "Dulap");
            Prop("wooden_stool_02", inside, new Vector3(-1.3f, 0f, 0.1f), 30f, Vector3.one * 2.5f, true, "Taburet");
            Prop("wicker_basket_01", inside, new Vector3(-1.3f, 0.45f, 0.1f), 0f, Vector3.one, false, "Cos_ierburi");
            Tint(Prop("Barrel_01", inside, new Vector3(-1.75f, 0f, 1.2f), 0f, Vector3.one * 0.9f, true, "Butoi"), new Color(0.5f, 0.36f, 0.3f));
            Prop("wooden_bucket_02", inside, new Vector3(1.75f, 0f, -1.25f), 0f, Vector3.one, true, "Galeata");
            Prop("wooden_bowl_01", inside, new Vector3(-0.6f, 0f, 1.2f), 0f, Vector3.one, false, "Castron");
            Prop("wooden_candlestick", inside, new Vector3(1.9f, 0f, 1.3f), 0f, Vector3.one, false, "Sfesnic_1");
            Prop("wooden_candlestick", inside, new Vector3(-1.9f, 0f, -1.3f), 0f, Vector3.one, false, "Sfesnic_2");

            // Vatra de afara, in fata colibei
            Vector3 firePos = new Vector3(1.6f, 0f, -D / 2 - 2.4f);
            var fw = g.TransformPoint(firePos);
            Prop("stone_fire_pit", g, new Vector3(firePos.x, Ground(fw) - g.position.y, firePos.z), 0f, Vector3.one * 0.8f, false, "Vatra_afara");
        }

        // ================================================================ podul rupt

        static void BuildBridge(Transform root)
        {
            var rnd = new System.Random(5);
            // Directia podului = directia cararii prin punctul podului
            Vector2 a = new Vector2(120f, 80f), b = new Vector2(122f, 125f);
            Vector2 dir2 = (b - a).normalized;
            float yaw = Mathf.Atan2(dir2.x, dir2.y) * Mathf.Rad2Deg; // +Z local = de-a lungul podului
            const float L = 8f, Wd = 1.8f;
            Vector2 p0 = WorldLayout.Bridge - dir2 * (L / 2 - 0.6f), p1 = WorldLayout.Bridge + dir2 * (L / 2 - 0.6f);
            float deck = Mathf.Max(Ground(p0), Ground(p1)) + 0.25f;
            var g = Group(root, "Podul rupt", new Vector3(WorldLayout.Bridge.x, deck, WorldLayout.Bridge.y), yaw);

            var bark = Mat("bark_brown_02", 0.08f, 1.3f);
            var planks = Mat("weathered_brown_planks", 0.1f, 1.2f);

            var beams = new MeshKit(1);
            beams.Box(new Vector3(-0.65f, -0.2f, 0), new Vector3(0.3f, 0.3f, L + 0.6f), Quaternion.identity, 0, 1.8f);
            beams.Box(new Vector3(0.65f, -0.2f, 0), new Vector3(0.3f, 0.3f, L + 0.6f), Quaternion.identity, 0, 1.8f);
            // Stalpi si balustrada (rupta pe o parte)
            for (int i = 0; i <= 4; i++)
            {
                float z = -L / 2 + i * (L / 4);
                foreach (var x in new[] { -0.85f, 0.85f })
                {
                    if (x > 0 && i == 2) continue;
                    beams.Box(new Vector3(x, 0.45f, z), new Vector3(0.12f, 1.1f, 0.12f), Quaternion.identity, 0, 1.5f);
                }
            }
            beams.Box(new Vector3(-0.85f, 0.95f, 0), new Vector3(0.09f, 0.09f, L), Quaternion.identity, 0, 1.5f);
            beams.Box(new Vector3(0.85f, 0.95f, -L / 4 - 0.5f), new Vector3(0.09f, 0.09f, L / 2 - 1f), Quaternion.identity, 0, 1.5f);
            beams.Box(new Vector3(0.85f, 0.7f, L / 4 + 0.3f), new Vector3(0.09f, 0.09f, L / 2 - 0.6f), Quaternion.Euler(14f, 0, 0), 0, 1.5f); // balustrada cazuta
            // Picioarele de la capete, in albie
            foreach (var z in new[] { -L / 2 + 0.3f, L / 2 - 0.3f })
            foreach (var x in new[] { -0.65f, 0.65f })
                beams.Box(new Vector3(x, -1.0f, z), new Vector3(0.22f, 1.6f, 0.22f), Quaternion.identity, 0, 1.5f);
            Part(g, "Grinzi", beams, new[] { bark }, true);

            // Scandurile podelei: lipsesc 4 la mijloc (misiunea cu podul rupt)
            var deckKit = new MeshKit(1);
            int count = Mathf.FloorToInt(L / 0.27f);
            var missing = new HashSet<int> { count / 2 - 2, count / 2 - 1, count / 2, count / 2 + 1 };
            for (int i = 0; i < count; i++)
            {
                if (missing.Contains(i)) continue;
                float z = -L / 2 + 0.135f + i * 0.27f;
                var rot = Quaternion.Euler((float)(rnd.NextDouble() - 0.5) * 2f, (float)(rnd.NextDouble() - 0.5) * 3f, 0f);
                deckKit.Box(new Vector3(0, 0f, z), new Vector3(Wd + (float)(rnd.NextDouble() - 0.5) * 0.15f, 0.06f, 0.25f), rot, 0, 1.6f, new Vector2((float)rnd.NextDouble() * 5, 0));
            }
            // O scandura rupta atarna spre apa
            deckKit.Box(new Vector3(0.35f, -0.35f, L / 2 - (count / 2 + 2) * 0.27f + 0.3f), new Vector3(0.9f, 0.06f, 0.25f), Quaternion.Euler(0, 10f, -38f), 0, 1.6f);
            Part(g, "Scanduri", deckKit, new[] { planks }, true);

            // Scandurile de reparat (ascunse; se activeaza cand jucatorul aduce scandurile)
            var repair = new GameObject("Scanduri_Reparate").transform;
            repair.SetParent(g, false);
            int k = 0;
            foreach (int i in missing)
            {
                float z = -L / 2 + 0.135f + i * 0.27f;
                var kit = new MeshKit(1);
                kit.Box(Vector3.zero, new Vector3(Wd, 0.06f, 0.25f), Quaternion.identity, 0, 1.6f, new Vector2(k * 0.7f, 0));
                var p = Part(repair, $"Scandura_{++k}", kit, new[] { planks }, true);
                p.transform.localPosition = new Vector3(0, 0, z);
            }
            repair.gameObject.SetActive(false);
        }

        // ================================================================ troita de la rascruce

        static void BuildWaysideCross(Transform root)
        {
            Vector2 pos = WorldLayout.Crossroads + new Vector2(5f, -4f);
            Vector2 look = (WorldLayout.Crossroads - pos).normalized;
            float yaw = Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg;
            var g = Group(root, "Troita", new Vector3(pos.x, Ground(pos) - 0.3f, pos.y), yaw);
            var wood = Mat("weathered_brown_planks", 0.1f, 1.2f);
            var roof = Mat("roof_planks", 0.1f, 1.2f);
            var stone = Mat("rustic_stone_wall_02", 0.1f, 1.3f);

            var k = new MeshKit(1);
            k.Box(new Vector3(0, 1.75f, 0), new Vector3(0.2f, 3.5f, 0.2f), Quaternion.identity, 0, 1.4f);
            k.Box(new Vector3(0, 2.55f, 0.02f), new Vector3(1.4f, 0.17f, 0.15f), Quaternion.identity, 0, 1.4f);
            k.Box(new Vector3(0, 1.4f, 0.02f), new Vector3(0.7f, 0.12f, 0.12f), Quaternion.Euler(0, 0, -18f), 0, 1.4f);
            Part(g, "Cruce", k, new[] { wood }, true);

            var r = new MeshKit(1);
            // Doua ape: fiecare scandura coboara de la coama (y = 3.5) spre exterior
            float half = 0.75f / 2f, ang = 28f * Mathf.Deg2Rad;
            r.Box(new Vector3(0, 3.5f - half * Mathf.Sin(ang), half * Mathf.Cos(ang)), new Vector3(1.7f, 0.05f, 0.75f), Quaternion.Euler(28f, 0, 0), 0, 1.6f);
            r.Box(new Vector3(0, 3.5f - half * Mathf.Sin(ang), -half * Mathf.Cos(ang)), new Vector3(1.7f, 0.05f, 0.75f), Quaternion.Euler(-28f, 0, 0), 0, 1.6f);
            Part(g, "Acoperis", r, new[] { roof }, false);

            var s = new MeshKit(1);
            s.Box(new Vector3(0, 0.15f, 0), new Vector3(0.8f, 0.6f, 0.8f), Quaternion.Euler(0, 12f, 0), 0, 1.5f);
            Part(g, "Soclu", s, new[] { stone }, true);
        }

        // ================================================================ debarcaderul

        static void BuildPier(Transform root)
        {
            // Capatul de mal al modelului e la +Z (~7 m); il intoarcem cu fata spre lac (spre est)
            var g = Group(root, "Debarcader", new Vector3(186.5f, WorldLayout.WaterLevel + 0.75f - 2.63f, 155f), -90f);
            Prop("modular_wooden_pier", g, Vector3.zero, 0f, Vector3.one, false, "Pier");
            // Collidere simple pentru podea
            var col = new GameObject("Podea_collider");
            col.transform.SetParent(g, false);
            var bc = col.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 2.63f, -3f);
            bc.size = new Vector3(2.4f, 0.12f, 19f);
        }

        // ================================================================ cercul ritualului

        static void BuildRitualCircle(Transform root)
        {
            var rnd = new System.Random(66);
            Vector2 c = WorldLayout.RitualCircle;
            var g = Group(root, "Cercul ritualului", new Vector3(c.x, Ground(c), c.y), 0f);
            var bark = Mat("bark_brown_02", 0.08f, 1.3f);

            // Stalpul de care e legat Andrei
            var k = new MeshKit(1);
            k.Box(new Vector3(0, 1.0f, 0), new Vector3(0.26f, 2.6f, 0.26f), Quaternion.Euler(2f, 15f, -3f), 0, 1.5f);
            Part(g, "Stalp", k, new[] { bark }, true);

            // 13 lumanari in cerc si 7 pietre
            var candles = new GameObject("Lumanari").transform;
            candles.SetParent(g, false);
            for (int i = 0; i < 13; i++)
            {
                float ang = i / 13f * Mathf.PI * 2f;
                Vector3 local = new Vector3(Mathf.Cos(ang) * 3.2f, 0f, Mathf.Sin(ang) * 3.2f);
                var w = g.TransformPoint(local);
                Prop("wooden_candlestick", candles, new Vector3(local.x, Ground(w) - g.position.y, local.z), (float)rnd.NextDouble() * 360f, Vector3.one * 1.2f, false, $"Lumanare_{i + 1}");
            }
            var rocks = AssetDatabase.FindAssets("rock_moss_set_01_rock t:Prefab", new[] { "Assets/Furtuna/Prefabs/Vegetatie" });
            for (int i = 0; i < 7; i++)
            {
                float ang = (i + 0.5f) / 7f * Mathf.PI * 2f;
                Vector3 local = new Vector3(Mathf.Cos(ang) * 4.3f, 0f, Mathf.Sin(ang) * 4.3f);
                var w = g.TransformPoint(local);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(rocks[i % rocks.Length]));
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
                go.name = $"Piatra_{i + 1}";
                go.transform.localPosition = new Vector3(local.x, Ground(w) - g.position.y - 0.1f, local.z);
                go.transform.localRotation = Quaternion.Euler(-80f + (float)rnd.NextDouble() * 15f, (float)rnd.NextDouble() * 360f, 0f);
                go.transform.localScale = Vector3.one * 0.45f;
            }
        }

        // ================================================================ cercul de ciuperci (poiana ielelor)

        static Mesh MushroomMesh()
        {
            string path = $"{MeshRoot}/Ciuperca.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            // Profilul (raza, inaltime) rotit in jurul axei: picior + palarie
            var stem = new[] { new Vector2(0.012f, 0f), new Vector2(0.011f, 0.05f), new Vector2(0.009f, 0.085f), new Vector2(0f, 0.09f) };
            var cap = new[] { new Vector2(0.012f, 0.075f), new Vector2(0.045f, 0.072f), new Vector2(0.05f, 0.08f), new Vector2(0.043f, 0.1f), new Vector2(0.025f, 0.115f), new Vector2(0f, 0.12f) };
            var verts = new List<Vector3>();
            var tris0 = new List<int>();
            var tris1 = new List<int>();
            void Lathe(Vector2[] prof, List<int> tris)
            {
                int seg = 14, b = verts.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    foreach (var p in prof) verts.Add(new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x));
                }
                int n = prof.Length;
                for (int s = 0; s < seg; s++)
                for (int i = 0; i < n - 1; i++)
                {
                    int i0 = b + s * n + i, i1 = b + (s + 1) * n + i;
                    tris.Add(i0); tris.Add(i0 + 1); tris.Add(i1);
                    tris.Add(i1); tris.Add(i0 + 1); tris.Add(i1 + 1);
                }
            }
            Lathe(stem, tris0);
            Lathe(cap, tris1);
            var m = new Mesh { name = "Ciuperca" };
            m.SetVertices(verts);
            m.subMeshCount = 2;
            m.SetTriangles(tris0, 0);
            m.SetTriangles(tris1, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void BuildMushroomRing(Transform root)
        {
            var rnd = new System.Random(3);
            Vector2 c = WorldLayout.Clearing;
            var g = Group(root, "Cercul de ciuperci", new Vector3(c.x, Ground(c), c.y), 0f);
            var mesh = MushroomMesh();
            var stem = ColorMat("Ciuperca_picior", new Color(0.86f, 0.82f, 0.72f), 0.3f);
            var cap = ColorMat("Ciuperca_palarie", new Color(0.62f, 0.42f, 0.26f), 0.4f);
            for (int i = 0; i < 46; i++)
            {
                float ang = i / 46f * Mathf.PI * 2f + (float)(rnd.NextDouble() - 0.5) * 0.08f;
                float r = 6f + (float)(rnd.NextDouble() - 0.5) * 0.7f;
                Vector3 local = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                var w = g.TransformPoint(local);
                var go = new GameObject($"Ciuperca_{i + 1}");
                go.transform.SetParent(g, false);
                go.transform.localPosition = new Vector3(local.x, Ground(w) - g.position.y - 0.005f, local.z);
                go.transform.localRotation = Quaternion.Euler((float)(rnd.NextDouble() - 0.5) * 16f, (float)rnd.NextDouble() * 360f, (float)(rnd.NextDouble() - 0.5) * 16f);
                go.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 2.3f, (float)rnd.NextDouble());
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { stem, cap };
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ================================================================ curatenie in jurul constructiilor

        /// <summary>Scoate copacii, pietrele si iarba care ar intra in cladiri.</summary>
        static void ClearVegetationAround()
        {
            var td = T.terrainData;
            var spots = new[] { (WorldLayout.Cabin, 9f), (WorldLayout.WitchHut, 6.5f), (WorldLayout.Bridge, 5f), (WorldLayout.RitualCircle, 6f), (new Vector2(193f, 155f), 7f) };
            var kept = new List<TreeInstance>();
            foreach (var ti in td.treeInstances)
            {
                var p = new Vector2(ti.position.x * WorldLayout.Size, ti.position.z * WorldLayout.Size);
                bool remove = false;
                foreach (var s in spots) if (Vector2.Distance(p, s.Item1) < s.Item2 + 2f) remove = true;
                if (!remove) kept.Add(ti);
            }
            td.SetTreeInstances(kept.ToArray(), true);

            var props = GameObject.Find("/Vegetatie/Pietre si lemne");
            if (props != null)
            {
                for (int i = props.transform.childCount - 1; i >= 0; i--)
                {
                    var ch = props.transform.GetChild(i);
                    var p = new Vector2(ch.position.x, ch.position.z);
                    foreach (var s in spots) if (Vector2.Distance(p, s.Item1) < s.Item2) { Object.DestroyImmediate(ch.gameObject); break; }
                }
            }

            int res = td.detailResolution;
            float cell = WorldLayout.Size / res;
            for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
            {
                var map = td.GetDetailLayer(0, 0, res, res, layer);
                foreach (var s in spots)
                {
                    float r = s.Item2 - 1.5f;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt((s.Item1.x - r) / cell)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((s.Item1.x + r) / cell));
                    int z0 = Mathf.Max(0, Mathf.FloorToInt((s.Item1.y - r) / cell)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((s.Item1.y + r) / cell));
                    for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        if (Vector2.Distance(new Vector2((x + 0.5f) * cell, (z + 0.5f) * cell), s.Item1) < r) map[z, x] = 0;
                }
                // Inelul de ciuperci: fara iarba pe banda inelului
                Vector2 cl = WorldLayout.Clearing;
                for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float d = Vector2.Distance(new Vector2((x + 0.5f) * cell, (z + 0.5f) * cell), cl);
                    if (d > 5.1f && d < 6.9f) map[z, x] = 0;
                }
                td.SetDetailLayer(0, 0, layer, map);
            }

            // "Cercul zanelor": pamant mai inchis (frunze/noroi) pe inel
            int ar = td.alphamapResolution;
            float acell = WorldLayout.Size / ar;
            var alpha = td.GetAlphamaps(0, 0, ar, ar);
            int layers = td.alphamapLayers;
            for (int z = 0; z < ar; z++)
            for (int x = 0; x < ar; x++)
            {
                float d = Vector2.Distance(new Vector2((x + 0.5f) * acell, (z + 0.5f) * acell), WorldLayout.Clearing);
                float k = 1f - Mathf.Clamp01(Mathf.Abs(d - 6f) / 1.1f);
                if (k <= 0f) continue;
                k = k * k * (3f - 2f * k) * 0.85f;
                for (int l = 0; l < layers; l++) alpha[z, x, l] *= 1f - k;
                alpha[z, x, 1] += k * 0.55f; // frunze
                alpha[z, x, 2] += k * 0.45f; // noroi
            }
            td.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(td);
        }
    
        // ================================================================ adaugiri dupa playtest

        [MenuItem("Furtuna/Constructii/Adaugiri (cabana padurarului, ruine, pescar)")]
        public static void BuildExtras()
        {
            var rootGo = GameObject.Find("/Constructii");
            var root = rootGo != null ? rootGo.transform : new GameObject("Constructii").transform;
            foreach (var n in new[] { "Cabana_Padurar", "Ruine_Cetate", "Pescar" })
            {
                var old = root.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            Directory.CreateDirectory(MeshRoot);
            Directory.CreateDirectory(MatRoot);
            BuildForesterCabin(root);
            BuildRuins(root);
            BuildFisher(root);
            Debug.Log("[Furtuna] Adaugirile sunt gata.");
        }

        static void BuildForesterCabin(Transform root)
        {
            var rnd = new System.Random(31);
            Vector2 c = WorldLayout.ForesterCabin;
            Vector2 toPath = (new Vector2(118f, 62f) - c).normalized;
            float yaw = Mathf.Atan2(toPath.x, toPath.y) * Mathf.Rad2Deg + 180f; // fata (-Z local) spre carare
            var g = Group(root, "Cabana_Padurar", new Vector3(c.x, Ground(c) + 0.3f, c.y), yaw);

            const float W = 5.2f, D = 4.2f, h = 0.24f, t = 0.22f;
            float Hw = 10 * h, Hr = Hw + 1.7f;
            var wood = Mat("weathered_brown_planks", 0.12f, 1.2f);
            var stone = Mat("rustic_stone_wall_02", 0.1f, 1.3f);
            var roof = Mat("roof_planks", 0.1f, 1.2f);
            var glass = ColorMat("Geam", new Color(0.55f, 0.62f, 0.6f, 0.28f), 0.95f, true);

            var front = new List<Opening> { new Opening(-0.5f, 0.5f, 0f, 2.04f), new Opening(1.2f, 2.0f, 0.96f, 1.68f) };
            var walls = new MeshKit(1);
            BeamWall(walls, 0, new Vector3(0, 0, -D / 2), Vector3.right, W, 0.22f, 0f, Hw, h, t, front, rnd);
            BeamWall(walls, 0, new Vector3(0, 0, D / 2), Vector3.left, W, 0.22f, 0f, Hw, h, t, new List<Opening>(), rnd);
            BeamWall(walls, 0, new Vector3(-W / 2, 0, 0), Vector3.back, D, 0.22f, h / 2f, Hw + h / 2f, h, t, new List<Opening> { new Opening(-0.4f, 0.4f, 0.96f, 1.68f) }, rnd);
            BeamWall(walls, 0, new Vector3(W / 2, 0, 0), Vector3.forward, D, 0.22f, h / 2f, Hw + h / 2f, h, t, new List<Opening>(), rnd);
            System.Func<float, float> gableTop = a => Hw + (Hr - Hw) * (1f - Mathf.Abs(a) / (D / 2f)) - 0.05f;
            PlankWall(walls, 0, new Vector3(-W / 2 - 0.05f, 0, 0), Vector3.back, D - 0.1f, Hw, gableTop, 0.22f, 0.04f, new List<Opening>(), rnd, 0f);
            PlankWall(walls, 0, new Vector3(W / 2 + 0.05f, 0, 0), Vector3.forward, D - 0.1f, Hw, gableTop, 0.22f, 0.04f, new List<Opening>(), rnd, 0f);
            walls.Box(new Vector3(0, Hr - 0.1f, 0), new Vector3(W + 0.9f, 0.2f, 0.2f), Quaternion.identity, 0, 1.6f);
            // Prispa: doi stalpi si o streasina in fata usii
            walls.Box(new Vector3(-1.3f, 1.2f, -D / 2 - 1.1f), new Vector3(0.16f, 2.4f, 0.16f), Quaternion.identity, 0, 1.6f);
            walls.Box(new Vector3(1.3f, 1.2f, -D / 2 - 1.1f), new Vector3(0.16f, 2.4f, 0.16f), Quaternion.identity, 0, 1.6f);
            walls.Box(new Vector3(0f, 0.05f, -D / 2 - 0.6f), new Vector3(3.2f, 0.1f, 1.3f), Quaternion.identity, 0, 1.6f);
            Part(g, "Pereti", walls, new[] { wood }, true);

            // Usa deschisa spre interior (Vasile te primeste oricand)
            var hinge = new GameObject("Usa").transform;
            hinge.SetParent(g, false);
            hinge.localPosition = new Vector3(-0.5f, 0f, -D / 2 + 0.12f);
            hinge.localRotation = Quaternion.Euler(0f, -100f, 0f);
            var doorKit = new MeshKit(1);
            for (int i = 0; i < 5; i++) doorKit.Box(new Vector3(0.1f + i * 0.2f, 1.0f, 0f), new Vector3(0.19f, 2.0f, 0.06f), Quaternion.identity, 0, 1.4f, new Vector2(i * 0.37f, 0));
            doorKit.Box(new Vector3(0.5f, 0.4f, 0.05f), new Vector3(0.95f, 0.14f, 0.04f), Quaternion.identity, 0, 1.4f);
            doorKit.Box(new Vector3(0.5f, 1.6f, 0.05f), new Vector3(0.95f, 0.14f, 0.04f), Quaternion.identity, 0, 1.4f);
            Part(hinge, "Canat", doorKit, new[] { wood }, true);

            var floorKit = new MeshKit(1);
            floorKit.Box(new Vector3(0, -0.04f, 0), new Vector3(W - 0.1f, 0.08f, D - 0.1f), Quaternion.identity, 0, 2.0f);
            Part(g, "Podea", floorKit, new[] { Mat("wood_floor_worn", 0.25f) }, true);

            // Inauntru: fotoliul lui Vasile langa vatra, masa, patul, lampa
            var inside = new GameObject("Mobila").transform;
            inside.SetParent(g, false);
            Prop("Rockingchair_01", inside, new Vector3(0.9f, 0f, 0.55f), 200f, Vector3.one, true, "Balansoar");
            Prop("WoodenTable_01", inside, new Vector3(-1.3f, 0f, 0.9f), 90f, Vector3.one, true, "Masa");
            Prop("wooden_stool_02", inside, new Vector3(-1.3f, 0f, 0.0f), 0f, Vector3.one * 2.5f, true, "Taburet");
            Prop("wooden_candlestick", inside, new Vector3(-1.3f, 0.55f, 1.0f), 0f, Vector3.one, false, "Sfesnic");
            Tint(Prop("Shelf_01", inside, new Vector3(-W / 2 + 0.3f, 0f, -0.9f), 90f, Vector3.one * 0.8f, true, "Raft"), new Color(0.42f, 0.33f, 0.24f));
            Prop("wooden_crate_01", inside, new Vector3(1.9f, 0f, -1.4f), 10f, Vector3.one * 0.8f, true, "Lada");
            Prop("stone_fire_pit", inside, new Vector3(W / 2 - 0.55f, 0f, D / 2 - 0.65f), 0f, Vector3.one * 0.55f, false, "Vatra");
            var fire = new GameObject("Lumina_Vatra").AddComponent<Light>();
            fire.transform.SetParent(g, false);
            fire.transform.localPosition = new Vector3(W / 2 - 0.9f, 0.6f, D / 2 - 1.0f);
            fire.type = LightType.Point; fire.range = 5f; fire.intensity = 2.5f; fire.color = new Color(1f, 0.5f, 0.2f); fire.shadows = LightShadows.Soft;

            // Puncte pentru drumul lui Vasile spre fotoliu
            var seat = new GameObject("Loc_Vasile").transform; seat.SetParent(g, false);
            seat.localPosition = new Vector3(0.9f, 0f, 0.55f); seat.localRotation = Quaternion.Euler(0f, 200f, 0f);
            var inDoor = new GameObject("Usa_Interior").transform; inDoor.SetParent(g, false);
            inDoor.localPosition = new Vector3(0f, 0f, -D / 2 + 0.7f);
            var outDoor = new GameObject("Usa_Exterior").transform; outDoor.SetParent(g, false);
            outDoor.localPosition = new Vector3(0f, 0f, -D / 2 - 2.2f);

            var roofKit = new MeshKit(1);
            GableRoof(roofKit, 0, W, D, Hw + 0.12f, Hr + 0.05f, 0.5f, 0.6f, 0.09f, 2.2f);
            var porchRoof = Quaternion.Euler(-14f, 0f, 0f);
            roofKit.Box(new Vector3(0f, 2.5f, -D / 2 - 0.75f), new Vector3(3.4f, 0.07f, 1.6f), porchRoof, 0, 2.2f);
            Part(g, "Acoperis", roofKit, new[] { roof }, true);

            var stoneKit = new MeshKit(1);
            stoneKit.Box(new Vector3(0, -1.0f, 0), new Vector3(W + 0.4f, 2.0f, D + 0.4f), Quaternion.identity, 0, 2.0f);
            stoneKit.Box(new Vector3(-0.2f, -0.6f, -D / 2 - 0.6f), new Vector3(3.2f, 1.2f, 1.3f), Quaternion.identity, 0, 2.0f);
            stoneKit.Box(new Vector3(W / 2 - 0.5f, (Hr + 1.4f) / 2f, D / 2 - 0.6f), new Vector3(0.6f, Hr + 1.4f, 0.6f), Quaternion.identity, 0, 2.0f);
            Part(g, "Piatra", stoneKit, new[] { stone }, true);

            var glassKit = new MeshKit(1);
            glassKit.Box(new Vector3(1.6f, 1.32f, -D / 2), new Vector3(0.78f, 0.7f, 0.015f), Quaternion.identity, 0, 1f);
            glassKit.Box(new Vector3(-W / 2, 1.32f, 0f), new Vector3(0.015f, 0.7f, 0.78f), Quaternion.identity, 0, 1f);
            var gl = Part(g, "Geamuri", glassKit, new[] { glass }, false);
            gl.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Lumina calda la fereastra: cineva a lasat lampa aprinsa
            var lampLight = new GameObject("Lumina_Fereastra").AddComponent<Light>();
            lampLight.transform.SetParent(g, false);
            lampLight.transform.localPosition = new Vector3(1.2f, 1.5f, -D / 2 + 0.8f);
            lampLight.type = LightType.Point; lampLight.range = 6f; lampLight.intensity = 2.2f; lampLight.color = new Color(1f, 0.62f, 0.3f);
            lampLight.shadows = LightShadows.None;

            // Uneltele padurarului, afara
            var tools = new GameObject("Unelte").transform;
            tools.SetParent(g, false);
            Prop("painted_wooden_bench", tools, new Vector3(1.6f, 0.1f, -D / 2 - 0.6f), 0f, Vector3.one, true, "Banca");
            Prop("vintage_oil_lamp", tools, new Vector3(1.0f, 0.55f, -D / 2 - 0.6f), 0f, Vector3.one, false, "Lampa");
            Prop("hatchet", tools, new Vector3(2.0f, 0.55f, -D / 2 - 0.55f), 70f, Vector3.one, false, "Barda");
            Prop("wooden_picnic_table", tools, new Vector3(-3.6f, 0f, -2.6f), 15f, Vector3.one, true, "Masa_Lucru");
            Prop("handsaw_wood", tools, new Vector3(-3.6f, 0.78f, -2.5f), 40f, Vector3.one, false, "Fierastrau");
            Prop("wooden_hammer_01", tools, new Vector3(-3.3f, 0.78f, -2.9f), -20f, Vector3.one, false, "Ciocan");
            Prop("wooden_ladder", tools, new Vector3(W / 2 + 1.05f, 0f, -0.6f), 90f, Vector3.one, true, "Scara"); // scara dubla, sta singura
            Prop("wooden_axe", tools, new Vector3(-W / 2 - 0.4f, 0f, -1.4f), 30f, Vector3.one, false, "Topor");
            Prop("wooden_crate_02", tools, new Vector3(-W / 2 - 0.7f, 0f, 1.2f), 10f, Vector3.one, true, "Lada");
            Prop("wooden_bucket_01", tools, new Vector3(-0.9f, 0.1f, -D / 2 - 0.7f), 0f, Vector3.one, true, "Galeata");
        }

        static Material FortMat(string kind)
        {
            string dir = $"{ModelRoot}/modular_fort_01/textures";
            string path = $"{MatRoot}/Fort_{kind}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            string nrm = $"{dir}/modular_fort_01_{kind}_nor_gl_1k.png";
            var ni = AssetImporter.GetAtPath(nrm) as TextureImporter;
            if (ni != null && ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/modular_fort_01_{kind}_diff_1k.png"));
            m.SetColor("_BaseColor", new Color(0.72f, 0.74f, 0.7f)); // piatra veche, intunecata de ploaie
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrm));
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildRuins(Transform root)
        {
            Vector2 c = WorldLayout.Ruins;
            var g = Group(root, "Ruine_Cetate", new Vector3(c.x, Ground(c) - 0.5f, c.y), 20f);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/modular_fort_01/modular_fort_01.fbx");
            if (model == null) { Debug.LogWarning("[Furtuna] Lipseste modular_fort_01"); return; }
            var fort = (GameObject)PrefabUtility.InstantiatePrefab(model);
            fort.name = "Cetatea";
            fort.transform.SetParent(g, false);
            const float S = 0.68f;
            fort.transform.localScale = fort.transform.localScale * S;
            fort.transform.localPosition = new Vector3(2.75f * S, 0f, 1.3f * S);
            PrefabUtility.UnpackPrefabInstance(fort, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Cetate in ruina: lipsesc cateva bucati de zid
            foreach (var missing in new[] { "wall_thick_straight_01", "wall_thin_straight_04", "wall_walkway_straight_01", "wall_thin_corner_03", "wall_walkway_corner_02" })
            {
                var tr = fort.transform.Find("modular_fort_01_" + missing);
                if (tr != null) Object.DestroyImmediate(tr.gameObject);
            }
            // Fiecare bucata de zid se aseaza pe teren (dealul urca spre vest)
            foreach (Transform piece in fort.transform)
            {
                var rs = piece.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var pb = rs[0].bounds; foreach (var r2 in rs) pb.Encapsulate(r2.bounds);
                float low = Mathf.Min(Mathf.Min(Ground(new Vector3(pb.min.x, 0, pb.min.z)), Ground(new Vector3(pb.max.x, 0, pb.max.z))),
                                      Mathf.Min(Ground(new Vector3(pb.min.x, 0, pb.max.z)), Ground(new Vector3(pb.max.x, 0, pb.min.z))));
                piece.position += Vector3.up * (low - 0.35f - pb.min.y);
            }
            var trim = FortMat("trim"); var wall = FortMat("wall"); var plaster = FortMat("plaster");
            foreach (var r in fort.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    mats[i] = n.Contains("trim") ? trim : n.Contains("plaster") ? plaster : wall;
                }
                r.sharedMaterials = mats;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && r.GetComponent<Collider>() == null) r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }

            // Cufarul cu cheia, in curtea cetatii
            var chestSpot = new Vector3(3f, 0f, -6.5f);
            var chestWorld = g.TransformPoint(chestSpot);
            chestSpot.y = Ground(chestWorld) - g.position.y;
            var chest = Prop("treasure_chest", g, chestSpot, 200f, Vector3.one, true, "Cufar");
            Prop("gothic_statue", g, chestSpot + new Vector3(-3.5f, 0f, 2.5f), 160f, Vector3.one, true, "Statuie");

            var key = new GameObject("Cheia");
            key.transform.SetParent(g, false);
            key.transform.localPosition = chestSpot + new Vector3(0f, 1.05f, 0f);
            var gold = ColorMat("Cheie_Alama", new Color(0.78f, 0.6f, 0.28f), 0.7f);
            gold.SetFloat("_Metallic", 0.85f);
            void Piece(PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler)
            {
                var p = GameObject.CreatePrimitive(type);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(key.transform, false);
                p.transform.localPosition = pos; p.transform.localScale = scale; p.transform.localRotation = Quaternion.Euler(euler);
                p.GetComponent<MeshRenderer>().sharedMaterial = gold;
            }
            Piece(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.035f, 0.13f, 0.035f), new Vector3(0f, 0f, 90f));
            Piece(PrimitiveType.Cylinder, new Vector3(-0.16f, 0f, 0f), new Vector3(0.1f, 0.012f, 0.1f), new Vector3(90f, 0f, 0f));
            Piece(PrimitiveType.Cube, new Vector3(0.11f, -0.035f, 0f), new Vector3(0.025f, 0.06f, 0.012f), Vector3.zero);
            Piece(PrimitiveType.Cube, new Vector3(0.07f, -0.03f, 0f), new Vector3(0.02f, 0.045f, 0.012f), Vector3.zero);
            var sc = key.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 0.35f;
            var glow = new GameObject("Licarire").AddComponent<Light>();
            glow.transform.SetParent(key.transform, false);
            glow.type = LightType.Point; glow.range = 2.5f; glow.intensity = 1.2f; glow.color = new Color(1f, 0.8f, 0.45f); glow.shadows = LightShadows.None;
            var pk = key.AddComponent<Furtuna.Interactiuni.Pickup>();
            pk.Item = "cheie"; pk.DisplayName = "cheia cabanei"; pk.Prompt = "Ia cheia";

            // Puncte de patrulare pentru lupul din ruine
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2f + 0.4f;
                var wp = new GameObject("Patrula_Ruine_" + (i + 1)).transform;
                wp.SetParent(g, false);
                Vector3 local = new Vector3(Mathf.Cos(a) * 9f, 0f, Mathf.Sin(a) * 6f - 2f);
                Vector3 w = g.TransformPoint(local);
                wp.position = new Vector3(w.x, Ground(w), w.z);
            }
        }

        static void BuildFisher(Transform root)
        {
            var g = Group(root, "Pescar", Vector3.zero, 0f);
            float deck = WorldLayout.WaterLevel + 0.75f;
            Vector2 f = WorldLayout.FisherSpot;
            Prop("wooden_bucket_01", g, new Vector3(f.x + 0.9f, Ground(f), f.y - 1.1f), 0f, Vector3.one, true, "Galeata_Pesti");
            Prop("wooden_crate_02", g, new Vector3(f.x - 1.2f, Ground(f), f.y + 1.3f), 25f, Vector3.one, true, "Lada_Pescar");
            var lamp = Prop("vintage_oil_lamp", g, new Vector3(f.x - 1.2f, Ground(f) + 0.62f, f.y + 1.3f), 0f, Vector3.one, false, "Felinar_Pescar");
            var l = new GameObject("Lumina_Pescar").AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.position = new Vector3(f.x - 1.2f, Ground(f) + 1.1f, f.y + 1.3f);
            l.type = LightType.Point; l.range = 7f; l.intensity = 2.5f; l.color = new Color(1f, 0.66f, 0.32f); l.shadows = LightShadows.None;

            // Locul de pescuit, la capatul pontonului
            var spot = new GameObject("Loc_Pescuit");
            spot.transform.SetParent(g, false);
            spot.transform.position = new Vector3(197.5f, deck + 0.6f, 155f);
            var bc = spot.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(2.2f, 1.4f, 2.4f);
            var fs = spot.AddComponent<Furtuna.Interactiuni.FishingSpot>();
            fs.Prompt = "Pescuieste";
            var bob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(bob.GetComponent<Collider>());
            bob.name = "Pluta";
            bob.transform.SetParent(spot.transform, false);
            bob.transform.position = new Vector3(201.5f, WorldLayout.WaterLevel + 0.03f, 155.4f);
            bob.transform.localScale = Vector3.one * 0.12f;
            bob.GetComponent<MeshRenderer>().sharedMaterial = ColorMat("Pluta_Rosie", new Color(0.8f, 0.12f, 0.08f), 0.5f);
            fs.Bobber = bob.transform;
        }
    }
}
