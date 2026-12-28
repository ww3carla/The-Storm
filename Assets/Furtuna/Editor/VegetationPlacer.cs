using System.Collections.Generic;
using System.IO;
using System.Linq;
using Furtuna.World;
using UnityEditor;
using UnityEngine;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Planteaza vegetatia pe teren dupa harta lumii. Meniu: Furtuna > Vegetatie.
    /// Rezultatul e determinist (aceeasi samanta = acelasi rezultat).
    /// </summary>
    public static class VegetationPlacer
    {
        const string PrefabRoot = "Assets/Furtuna/Prefabs/Vegetatie";
        const string GrassFolder = "Assets/Furtuna/Textures/Iarba";

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Locurile in care nu punem nimic mare (carari, pod, locuri din poveste).</summary>
        public static bool IsReserved(Vector2 p, float pathMargin)
        {
            if (WorldLayout.LakeFactor(p) < 1.12f) return true;
            if (WorldLayout.DistanceToAnyPath(p) < pathMargin) return true;
            if (Vector2.Distance(p, WorldLayout.Clearing) < WorldLayout.ClearingRadius * 0.85f) return true;
            if (Vector2.Distance(p, WorldLayout.Cabin) < 16f) return true;
            if (Vector2.Distance(p, WorldLayout.Crossroads) < 9f) return true;
            if (Vector2.Distance(p, WorldLayout.Bridge) < 8f) return true;
            if (Vector2.Distance(p, WorldLayout.WitchHut) < 10f) return true;
            if (Vector2.Distance(p, WorldLayout.RitualCircle) < 9f) return true;
            if (Vector2.Distance(p, WorldLayout.Start) < 8f) return true;
            if (Vector2.Distance(p, WorldLayout.ForesterCabin) < 11f) return true;
            if (Vector2.Distance(p, WorldLayout.Ruins) < WorldLayout.RuinsRadius) return true;
            if (Vector2.Distance(p, WorldLayout.FisherSpot) < 4f) return true;
            return false;
        }

        // ---------------------------------------------------------------- obiecte (pietre, buturugi, crengi)

        [MenuItem("Furtuna/Vegetatie/3. Imprastie pietre si lemne")]
        public static void ScatterPropsMenu() => ScatterProps(Terrain.activeTerrain, 1234);

        public static void ScatterProps(Terrain terrain, int seed)
        {
            var rnd = new System.Random(seed);
            var root = ResetGroup("Vegetatie/Pietre si lemne");

            var rocks = Load("rock_moss_set_");
            var boulder = Load("boulder_01");
            var stump = Load("tree_stump_01");
            var trunk = Load("dead_tree_trunk_02");
            var branches = Load("dry_branches_medium_01");

            int placed = 0;
            placed += Scatter(terrain, rnd, root, rocks, 170, 0.6f, 1.7f, 0.25f, 3.5f, p => RockWeight(terrain, p));
            placed += Scatter(terrain, rnd, root, boulder, 18, 1.2f, 2.4f, 0.35f, 5f, p => 0.15f + 0.8f * Smooth(14f, 30f, Steepness(terrain, p)));
            placed += Scatter(terrain, rnd, root, stump, 14, 0.8f, 1.2f, 0.05f, 4f, p => ForestWeight(terrain, p));
            placed += Scatter(terrain, rnd, root, trunk, 9, 0.8f, 1.1f, 0.15f, 5f, p => ForestWeight(terrain, p) * (1f - Smooth(12f, 20f, Steepness(terrain, p))));
            placed += Scatter(terrain, rnd, root, branches, 60, 0.7f, 1.3f, 0.02f, 2.5f, p => ForestWeight(terrain, p));
            Debug.Log($"[Furtuna] Am pus {placed} pietre, buturugi si crengi.");
        }

        static float Steepness(Terrain t, Vector2 p) => t.terrainData.GetSteepness(p.x / WorldLayout.Size, p.y / WorldLayout.Size);

        static float RockWeight(Terrain t, Vector2 p)
        {
            float w = 0.12f + 0.6f * Smooth(15f, 35f, Steepness(t, p));
            float ds = WorldLayout.DistanceToPolyline(p, WorldLayout.Stream);
            w += 0.6f * (1f - Smooth(4f, 9f, ds)) * Smooth(2.5f, 3.5f, ds);
            float lf = WorldLayout.LakeFactor(p);
            w += 0.5f * (1f - Smooth(1.15f, 1.6f, lf));
            return w;
        }

        static float ForestWeight(Terrain t, Vector2 p)
        {
            float slope = Steepness(t, p);
            float forest = Mathf.PerlinNoise(p.x * 0.02f + 3f, p.y * 0.02f + 8f);
            return (0.2f + 0.8f * forest) * (1f - Smooth(25f, 38f, slope));
        }

        static int Scatter(Terrain terrain, System.Random rnd, Transform parent, List<GameObject> prefabs, int count,
                           float minScale, float maxScale, float sink, float pathMargin, System.Func<Vector2, float> weight)
        {
            if (prefabs.Count == 0) return 0;
            int placed = 0, tries = 0;
            while (placed < count && tries < count * 60)
            {
                tries++;
                var p = new Vector2(4f + (float)rnd.NextDouble() * (WorldLayout.Size - 8f), 4f + (float)rnd.NextDouble() * (WorldLayout.Size - 8f));
                if (IsReserved(p, pathMargin)) continue;
                if (rnd.NextDouble() > weight(p)) continue;

                var prefab = prefabs[rnd.Next(prefabs.Count)];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                float s = Mathf.Lerp(minScale, maxScale, (float)rnd.NextDouble());
                var n = terrain.terrainData.GetInterpolatedNormal(p.x / WorldLayout.Size, p.y / WorldLayout.Size);
                float y = terrain.SampleHeight(new Vector3(p.x, 0, p.y)) + terrain.transform.position.y - sink * s;
                go.transform.position = new Vector3(p.x, y, p.y);
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, n, 0.6f)) * Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                go.transform.localScale = Vector3.one * s;
                placed++;
            }
            return placed;
        }

        // ---------------------------------------------------------------- iarba, ferigi, urzici (detalii de teren)

        [MenuItem("Furtuna/Vegetatie/4. Planteaza iarba si ferigile")]
        public static void PaintDetailsMenu() => PaintDetails(Terrain.activeTerrain, 99);

        public static void PaintDetails(Terrain terrain, int seed)
        {
            var td = terrain.terrainData;
            var protos = new List<DetailPrototype>();

            // 5 smocuri de iarba (texturi)
            var grassTex = Enumerable.Range(1, 5).Select(i => AssetDatabase.LoadAssetAtPath<Texture2D>($"{GrassFolder}/smoc_iarba_{i}.png")).Where(t => t != null).ToList();
            foreach (var tex in grassTex)
            {
                float aspect = (float)tex.width / tex.height;
                protos.Add(new DetailPrototype
                {
                    prototypeTexture = tex,
                    renderMode = DetailRenderMode.Grass,
                    usePrototypeMesh = false,
                    minHeight = 0.38f, maxHeight = 0.7f,
                    minWidth = 0.38f * aspect, maxWidth = 0.7f * aspect,
                    noiseSpread = 0.4f,
                    healthyColor = new Color(0.92f, 0.95f, 0.85f),
                    dryColor = new Color(0.85f, 0.78f, 0.6f),
                    useInstancing = false,
                });
            }
            int grassCount = protos.Count;

            // Ferigi si urzici (plase 3D, instantiate pe GPU)
            var fernMeshes = DetailPrefabs("fern_02_");
            var nettleMeshes = DetailPrefabs("nettle_plant_");
            foreach (var f in fernMeshes) protos.Add(MeshProto(f, 0.7f, 1.25f));
            int fernStart = grassCount, fernCount = fernMeshes.Count;
            foreach (var f in nettleMeshes) protos.Add(MeshProto(f, 0.8f, 1.2f));
            int nettleStart = fernStart + fernCount, nettleCount = nettleMeshes.Count;

            td.detailPrototypes = protos.ToArray();
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            int res = td.detailResolution;
            var layers = new int[protos.Count][,];
            for (int i = 0; i < layers.Length; i++) layers[i] = new int[res, res];

            var rnd = new System.Random(seed);
            float cell = WorldLayout.Size / res;
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                var p = new Vector2((xi + 0.5f) * cell, (zi + 0.5f) * cell);
                float nx = p.x / WorldLayout.Size, nz = p.y / WorldLayout.Size;
                float slope = td.GetSteepness(nx, nz);
                float lf = WorldLayout.LakeFactor(p);
                if (lf < 1.08f) continue;
                float dp = WorldLayout.DistanceToAnyPath(p);
                float ds = WorldLayout.DistanceToPolyline(p, WorldLayout.Stream);
                if (ds < WorldLayout.StreamWidth * 0.6f) continue;

                float noPath = Smooth(1.5f, 3.5f, dp);
                float flat = 1f - Smooth(22f, 34f, slope);
                float forest = Mathf.PerlinNoise(p.x * 0.02f + 3f, p.y * 0.02f + 8f);
                float clearing = 1f - Smooth(WorldLayout.ClearingRadius * 0.9f, WorldLayout.ClearingRadius * 1.4f, Vector2.Distance(p, WorldLayout.Clearing));

                // Iarba
                float grass = TerrainBuilder.GrassAmount(p, slope);
                float patches = 0.35f + 0.65f * Mathf.PerlinNoise(p.x * 0.18f + 7f, p.y * 0.18f + 3f);
                float g = grass * patches * 3.4f;
                if (g > 0.05f)
                {
                    int total = Mathf.FloorToInt(g + (float)rnd.NextDouble());
                    for (int k = 0; k < total; k++) layers[rnd.Next(grassCount)][zi, xi]++;
                }

                // Ferigi: la umbra, in padure, nu in poiana
                float fern = flat * noPath * Smooth(0.5f, 0.75f, forest) * (1f - clearing) * 0.25f;
                if (fernCount > 0 && rnd.NextDouble() < fern) layers[fernStart + rnd.Next(fernCount)][zi, xi] = 1;

                // Urzici: langa parau si langa cabana
                float nearStream = (1f - Smooth(4f, 10f, ds)) * Smooth(2.5f, 4f, ds);
                float nearCabin = 1f - Smooth(14f, 24f, Vector2.Distance(p, WorldLayout.Cabin));
                float nettle = noPath * Mathf.Max(nearStream, nearCabin * Smooth(10f, 14f, Vector2.Distance(p, WorldLayout.Cabin))) * 0.12f;
                if (nettleCount > 0 && rnd.NextDouble() < nettle) layers[nettleStart + rnd.Next(nettleCount)][zi, xi] = 1;
            }

            for (int i = 0; i < layers.Length; i++) td.SetDetailLayer(0, 0, i, layers[i]);

            td.wavingGrassStrength = 0.35f;
            td.wavingGrassAmount = 0.35f;
            td.wavingGrassSpeed = 0.4f;
            td.wavingGrassTint = new Color(0.9f, 0.9f, 0.85f);
            terrain.detailObjectDistance = 45f;
            terrain.detailObjectDensity = 1f;
            EditorUtility.SetDirty(td);
            Debug.Log($"[Furtuna] Iarba ({grassCount}), ferigi ({fernCount}) si urzici ({nettleCount}) plantate.");
        }

        static DetailPrototype MeshProto(GameObject prefab, float min, float max)
        {
            return new DetailPrototype
            {
                prototype = prefab,
                usePrototypeMesh = true,
                renderMode = DetailRenderMode.VertexLit,
                useInstancing = true,
                minHeight = min, maxHeight = max,
                minWidth = min, maxWidth = max,
                noiseSpread = 0.5f,
                healthyColor = Color.white,
                dryColor = new Color(0.9f, 0.85f, 0.7f),
            };
        }

        /// <summary>Terenul cere ca plasa sa fie pe obiectul radacina: facem prefaburi "_detaliu".</summary>
        static List<GameObject> DetailPrefabs(string prefix)
        {
            var result = new List<GameObject>();
            foreach (var src in Load(prefix).Where(p => !p.name.EndsWith("_detaliu")))
            {
                var mf = src.GetComponentInChildren<MeshFilter>();
                var mr = src.GetComponentInChildren<MeshRenderer>();
                if (mf == null || mr == null) continue;
                string path = $"{PrefabRoot}/Detalii/{src.name}_detaliu.prefab";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var go = new GameObject(src.name + "_detaliu");
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                go.transform.rotation = mf.transform.localRotation;
                var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
                Object.DestroyImmediate(go);
                result.Add(saved);
            }
            return result;
        }

        // ---------------------------------------------------------------- padurea (conifere BOTD)

        const string ConiferSource = "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs";
        const string TreeFolder = "Assets/Furtuna/Prefabs/Copaci";

        /// <summary>Variante proprii ale coniferelor, toate cu coliziune pe trunchi.</summary>
        public static Dictionary<string, GameObject> PrepareConifers()
        {
            Directory.CreateDirectory(TreeFolder);
            var result = new Dictionary<string, GameObject>();
            foreach (var kind in new[] { "Tall", "Medium", "Small", "Bare" })
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{ConiferSource}/PF Conifer {kind} BOTD URP.prefab");
                if (src == null) continue;
                string path = $"{TreeFolder}/Conifer_{kind}.prefab";
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                if (inst.GetComponent<Collider>() == null)
                {
                    var cc = inst.AddComponent<CapsuleCollider>();
                    cc.radius = 0.35f;
                    cc.height = 8f;
                    cc.center = new Vector3(0f, 4f, 0f);
                }
                result[kind] = PrefabUtility.SaveAsPrefabAsset(inst, path);
                Object.DestroyImmediate(inst);
            }
            return result;
        }

        [MenuItem("Furtuna/Vegetatie/5. Planteaza padurea")]
        public static void PlantForestMenu() => PlantForest(Terrain.activeTerrain, 7);

        public static void PlantForest(Terrain terrain, int seed)
        {
            var trees = PrepareConifers();
            if (trees.Count == 0) { Debug.LogError("[Furtuna] Nu gasesc coniferele BOTD."); return; }

            var kinds = new[] { "Tall", "Medium", "Small", "Bare" };
            var protos = new List<TreePrototype>();
            var index = new Dictionary<string, int>();
            foreach (var k in kinds)
            {
                if (!trees.ContainsKey(k)) continue;
                index[k] = protos.Count;
                protos.Add(new TreePrototype { prefab = trees[k], bendFactor = 0f, navMeshLod = 1 });
            }
            var td = terrain.terrainData;
            td.treeInstances = new TreeInstance[0];
            td.treePrototypes = protos.ToArray();

            var rnd = new System.Random(seed);
            var list = new List<TreeInstance>();
            float cell = 5.5f;
            int n = Mathf.FloorToInt(WorldLayout.Size / cell);
            for (int zi = 0; zi < n; zi++)
            for (int xi = 0; xi < n; xi++)
            {
                var p = new Vector2((xi + 0.15f + 0.7f * (float)rnd.NextDouble()) * cell, (zi + 0.15f + 0.7f * (float)rnd.NextDouble()) * cell);
                if (p.x < 2f || p.y < 2f || p.x > WorldLayout.Size - 2f || p.y > WorldLayout.Size - 2f) continue;
                float density = ForestDensity(terrain, p);
                if (rnd.NextDouble() > density) continue;

                // Copacii mici la marginea padurii, cei uscati rari
                string kind;
                double r = rnd.NextDouble();
                float edge = 1f - Smooth(0.35f, 0.7f, density);
                if (r < 0.07) kind = "Bare";
                else if (r < 0.07 + 0.25 + 0.3 * edge) kind = "Small";
                else if (r < 0.62 + 0.1 * edge) kind = "Medium";
                else kind = "Tall";
                if (!index.ContainsKey(kind)) kind = "Medium";

                float s = Mathf.Lerp(0.75f, 1.15f, (float)rnd.NextDouble());
                var ti = new TreeInstance
                {
                    prototypeIndex = index[kind],
                    position = new Vector3(p.x / WorldLayout.Size, 0f, p.y / WorldLayout.Size),
                    heightScale = s,
                    widthScale = s * Mathf.Lerp(0.9f, 1.1f, (float)rnd.NextDouble()),
                    rotation = (float)rnd.NextDouble() * Mathf.PI * 2f,
                    color = Color.Lerp(new Color(0.86f, 0.84f, 0.72f), new Color(0.72f, 0.74f, 0.6f), (float)rnd.NextDouble()),
                    lightmapColor = Color.white,
                };
                list.Add(ti);
            }
            td.SetTreeInstances(list.ToArray(), true);

            terrain.treeDistance = 600f;
            terrain.treeBillboardDistance = 70f;
            terrain.treeCrossFadeLength = 8f;
            terrain.treeMaximumFullLODCount = 60;
            terrain.GetComponent<TerrainCollider>().enabled = true;
            EditorUtility.SetDirty(td);

            // Vantul pentru copacii CTI
            if (GameObject.Find("Vant") == null)
            {
                var wz = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Forst/CTI Runtime Components/CTI Runtime Components URP 14plus/Prefabs/CTI Windzone URP.prefab");
                if (wz != null)
                {
                    var w = (GameObject)PrefabUtility.InstantiatePrefab(wz);
                    w.name = "Vant";
                    w.transform.rotation = Quaternion.Euler(0f, 60f, 0f);
                }
            }
            Debug.Log($"[Furtuna] Am plantat {list.Count} conifere.");
        }

        /// <summary>Cat de deasa e padurea intr-un punct (0..1).</summary>
        public static float ForestDensity(Terrain terrain, Vector2 p)
        {
            if (IsReserved(p, 5f)) return 0f;
            float lf = WorldLayout.LakeFactor(p);
            if (lf < 1.3f) return 0f;
            float ds = WorldLayout.DistanceToPolyline(p, WorldLayout.Stream);
            if (ds < WorldLayout.StreamWidth * 1.2f) return 0f;

            float slope = Steepness(terrain, p);
            float height = terrain.SampleHeight(new Vector3(p.x, 0, p.y));
            float forest = Mathf.PerlinNoise(p.x * 0.02f + 3f, p.y * 0.02f + 8f);
            float detail = Mathf.PerlinNoise(p.x * 0.08f + 13f, p.y * 0.08f + 1f);

            float d = Smooth(0.28f, 0.58f, forest) * 0.8f + 0.18f;
            d *= 0.7f + 0.6f * detail;
            d *= 1f - 0.8f * Smooth(0.45f, 0.7f, TerrainBuilder.GrassAmount(p, slope)); // pajistile raman deschise
            d *= 1f - 0.85f * Smooth(36f, 50f, slope);                                  // rari pe pantele abrupte
            d *= 1f - Smooth(68f, 88f, height);                                         // limita padurii pe munte
            d = Mathf.Max(d, 0.55f * Smooth(20f, 40f, height) * (1f - Smooth(40f, 52f, slope)) * (1f - Smooth(68f, 88f, height)) * (0.6f + 0.6f * detail)); // versantii impaduriti
            d *= Smooth(1.3f, 1.8f, lf);                                                // mal liber la lac

            // Inel de copaci in jurul poienii si in spatele cabanei
            float dc = Vector2.Distance(p, WorldLayout.Clearing);
            d = Mathf.Max(d, (1f - Smooth(WorldLayout.ClearingRadius + 4f, WorldLayout.ClearingRadius + 14f, dc)) * Smooth(WorldLayout.ClearingRadius, WorldLayout.ClearingRadius + 3f, dc) * 0.8f);
            return Mathf.Clamp01(d);
        }

        // ---------------------------------------------------------------- utilitare

        static List<GameObject> Load(string prefix)
        {
            return AssetDatabase.FindAssets("t:Prefab", new[] { PrefabRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetDirectoryName(p).Replace("\\", "/") == PrefabRoot && Path.GetFileName(p).StartsWith(prefix))
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .ToList();
        }

        static Transform ResetGroup(string path)
        {
            var names = path.Split('/');
            Transform parent = null;
            foreach (var n in names)
            {
                var existing = parent == null ? GameObject.Find("/" + n) : parent.Find(n)?.gameObject;
                if (existing == null) { existing = new GameObject(n); if (parent != null) existing.transform.SetParent(parent, false); }
                parent = existing.transform;
            }
            for (int i = parent.childCount - 1; i >= 0; i--) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            return parent;
        }
    }
}
