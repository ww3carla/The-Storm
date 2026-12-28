using System.IO;
using Furtuna.World;
using UnityEditor;
using UnityEngine;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Genereaza relieful si texturile terenului dupa harta din WorldLayout.
    /// Meniu: Furtuna > Teren.
    /// </summary>
    public static class TerrainBuilder
    {
        const string LayerFolder = "Assets/Furtuna/Terrain/Layers";
        const string TextureFolder = "Assets/Furtuna/Textures/Terrain";

        // Ordinea straturilor de textura pe teren
        static readonly string[] LayerIds = { "forest_ground_04", "forest_leaves_02", "brown_mud_leaves_01", "rocky_trail", "rock_face_03", "mossy_rock", "leafy_grass" };
        static readonly float[] LayerTile = { 4f, 6f, 3.5f, 4f, 12f, 6f, 3f };
        const int Ground = 0, Leaves = 1, Mud = 2, Trail = 3, Rock = 4, Moss = 5, Grass = 6;

        /// <summary>Cata iarba creste intr-un punct (0..1). Aceeasi formula ca la plantarea smocurilor.</summary>
        public static float GrassAmount(Vector2 p, float slope)
        {
            float flat = 1f - Smooth(22f, 34f, slope);
            float noPath = Smooth(1.5f, 3.5f, WorldLayout.DistanceToAnyPath(p));
            float forest = Mathf.PerlinNoise(p.x * 0.02f + 3f, p.y * 0.02f + 8f);
            float meadow = Mathf.PerlinNoise(p.x * 0.045f + 31f, p.y * 0.045f + 12f);
            float clearing = 1f - Smooth(WorldLayout.ClearingRadius * 0.9f, WorldLayout.ClearingRadius * 1.4f, Vector2.Distance(p, WorldLayout.Clearing));
            float shore = 1f - Smooth(1.1f, 1.3f, WorldLayout.LakeFactor(p));
            float grass = flat * noPath * (0.25f + 0.75f * Smooth(0.4f, 0.65f, meadow)) * (1f - 0.6f * forest);
            grass = Mathf.Max(grass, clearing * 0.9f);
            return grass * (1f - shore * 0.7f);
        }

        /// <summary>Harta de rugozitate pentru teren URP: R metal, G ocluzie, B inaltime, A luciu.</summary>
        public static void BuildMaskMap(string id)
        {
            string dir = $"{TextureFolder}/{id}";
            foreach (var f in new[] { "_normal.jpg", "_arm.jpg", "_diff.jpg" })
            {
                var imp = AssetImporter.GetAtPath($"{dir}/{id}{f}") as TextureImporter;
                if (imp == null) continue;
                imp.maxTextureSize = 2048;
                if (f == "_normal.jpg") imp.textureType = TextureImporterType.NormalMap;
                if (f == "_arm.jpg") imp.sRGBTexture = false;
                imp.SaveAndReimport();
            }
            var arm = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            arm.LoadImage(File.ReadAllBytes($"{dir}/{id}_arm.jpg"));
            var a = arm.GetPixels32();
            var o = new Color32[a.Length];
            for (int i = 0; i < a.Length; i++) o[i] = new Color32(a[i].b, a[i].r, 128, (byte)(255 - a[i].g));
            var mask = new Texture2D(arm.width, arm.height, TextureFormat.RGBA32, false, true);
            mask.SetPixels32(o);
            mask.Apply();
            string maskPath = $"{dir}/{id}_mask.png";
            File.WriteAllBytes(maskPath, mask.EncodeToPNG());
            AssetDatabase.ImportAsset(maskPath);
            var mi = (TextureImporter)AssetImporter.GetAtPath(maskPath);
            mi.sRGBTexture = false;
            mi.maxTextureSize = 2048;
            mi.SaveAndReimport();
        }

        [MenuItem("Furtuna/Teren/1. Genereaza relieful")]
        public static void GenerateHeightsMenu() => GenerateHeights(FindTerrain());

        [MenuItem("Furtuna/Teren/2. Picteaza texturile")]
        public static void PaintTexturesMenu() => PaintTextures(FindTerrain());

        static Terrain FindTerrain()
        {
            var t = Terrain.activeTerrain != null ? Terrain.activeTerrain : Object.FindAnyObjectByType<Terrain>();
            if (t == null) throw new System.Exception("Nu exista niciun teren in scena.");
            return t;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // ---------------------------------------------------------------- relief

        public static void GenerateHeights(Terrain terrain)
        {
            var td = terrain.terrainData;
            int res = td.heightmapResolution;
            float step = WorldLayout.Size / (res - 1);
            var h = new float[res, res]; // in metri, [z, x]

            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = xi * step, z = zi * step;
                var p = new Vector2(x, z);

                // Dealuri line de padure
                float y = 13f
                        + (Mathf.PerlinNoise(x * 0.012f + 3.1f, z * 0.012f + 7.7f) - 0.5f) * 6f
                        + (Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 5f) - 0.5f) * 1.2f;

                // Munti pe margini (sudul, de unde porneste jucatorul, e mai jos)
                y += Mountain(x, 40f, x, z) + Mountain(WorldLayout.Size - x, 48f, x, z)
                   + Mountain(z, 14f, x, z) + Mountain(WorldLayout.Size - z, 55f, x, z);

                // Dealul cabanei
                float dc = Vector2.Distance(p, WorldLayout.Cabin);
                y += WorldLayout.CabinHill * (1f - Smooth(8f, 34f, dc));

                h[zi, xi] = y;
            }

            // Profilul albiei: coboara continuu de la munte pana in lac
            float streamLen = WorldLayout.PolylineLength(WorldLayout.Stream);
            int profileN = Mathf.CeilToInt(streamLen / 1f) + 1;
            var profile = new float[profileN];
            float running = float.MaxValue;
            for (int k = 0; k < profileN; k++)
            {
                float s = Mathf.Min(k * 1f, streamLen);
                Vector2 sp = WorldLayout.PointAlongPolyline(WorldLayout.Stream, s);
                running = Mathf.Min(running, Sample(h, res, step, sp) - WorldLayout.StreamDepth);
                profile[k] = running;
            }
            // Ultimii 25 m coboara lin pana sub nivelul lacului
            for (int k = 0; k < profileN; k++)
            {
                float s = k * 1f;
                float blend = Smooth(streamLen - 25f, streamLen, s);
                profile[k] = Mathf.Min(profile[k], Mathf.Lerp(profile[k], WorldLayout.WaterLevel - 0.6f, blend));
            }

            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = xi * step, z = zi * step;
                var p = new Vector2(x, z);
                float y = h[zi, xi];

                // Paraul
                float arc;
                float ds = WorldLayout.ClosestOnPolyline(p, WorldLayout.Stream, out arc);
                if (ds < WorldLayout.StreamWidth * 2.5f)
                {
                    float bed = profile[Mathf.Clamp(Mathf.RoundToInt(arc), 0, profileN - 1)];
                    float k = 1f - Smooth(WorldLayout.StreamWidth * 0.25f, WorldLayout.StreamWidth * 1.4f, ds);
                    y = Mathf.Min(y, Mathf.Lerp(y, bed, k));
                }

                // Lacul
                float lf = WorldLayout.LakeFactor(p);
                if (lf < 1.45f)
                {
                    float noise = (Mathf.PerlinNoise(x * 0.08f, z * 0.08f) - 0.5f) * 0.8f;
                    float inside = WorldLayout.LakeBed + noise + (WorldLayout.WaterLevel - 0.3f - WorldLayout.LakeBed) * Smooth(0.3f, 1f, lf);
                    if (lf <= 1f) y = inside;
                    else
                    {
                        float shore = WorldLayout.WaterLevel + 0.35f + (lf - 1f) * 3f;
                        y = Mathf.Lerp(shore, y, Smooth(1f, 1.45f, lf));
                    }
                }
                else if (ds > WorldLayout.StreamWidth * 2f)
                {
                    // Nicio groapa in afara lacului si a paraului care sa se umple cu apa
                    y = Mathf.Max(y, WorldLayout.WaterLevel + 0.8f);
                }

                h[zi, xi] = y;
            }

            // Netezire pentru carari, poiana si dealul cabanei
            var blurred = Blur(h, res, Mathf.RoundToInt(6f / step));
            float cabinTop = Sample(blurred, res, step, WorldLayout.Cabin);
            float clearingLevel = Sample(blurred, res, step, WorldLayout.Clearing);

            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                var p = new Vector2(xi * step, zi * step);
                if (WorldLayout.LakeFactor(p) < 1.05f) continue;

                float ds = WorldLayout.DistanceToPolyline(p, WorldLayout.Stream);
                float dp = WorldLayout.DistanceToAnyPath(p);
                float pathW = (1f - Smooth(3f, 8f, dp)) * Smooth(WorldLayout.StreamWidth * 1.2f, WorldLayout.StreamWidth * 2.2f, ds);
                float y = Mathf.Lerp(h[zi, xi], blurred[zi, xi], pathW);

                float dcl = Vector2.Distance(p, WorldLayout.Clearing);
                y = Mathf.Lerp(y, clearingLevel, 1f - Smooth(WorldLayout.ClearingRadius * 0.7f, WorldLayout.ClearingRadius * 1.3f, dcl));

                float dc = Vector2.Distance(p, WorldLayout.Cabin);
                y = Mathf.Lerp(y, cabinTop, 1f - Smooth(10f, 16f, dc));

                h[zi, xi] = y;
            }

            CarveTrail(h, res, step, WorldLayout.CabinTrail);

            var norm = new float[res, res];
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
                norm[zi, xi] = Mathf.Clamp01(h[zi, xi] / WorldLayout.MaxHeight);

            Undo.RegisterCompleteObjectUndo(td, "Genereaza relieful");
            td.SetHeights(0, 0, norm);
            EditorUtility.SetDirty(td);
            Debug.Log("[Furtuna] Relieful a fost generat.");
        }

        /// <summary>
        /// Taie in teren o carare cu panta constanta de la primul la ultimul punct al poliliniei
        /// (urcusul serpuit din poiana pana la cabana: fara stanci verticale, se poate merge pe ea).
        /// </summary>
        static void CarveTrail(float[,] h, int res, float step, Vector2[] trail)
        {
            float len = WorldLayout.PolylineLength(trail);
            float h0 = Sample(h, res, step, trail[0]);
            float h1 = Sample(h, res, step, trail[trail.Length - 1]);
            var src = (float[,])h.Clone();
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                var p = new Vector2(xi * step, zi * step);
                float arc;
                float d = WorldLayout.ClosestOnPolyline(p, trail, out arc);
                if (d > 9f) continue;
                float target = Mathf.Lerp(h0, h1, Mathf.Clamp01(arc / len));
                float w = 1f - Smooth(2.5f, 9f, d);
                h[zi, xi] = Mathf.Lerp(src[zi, xi], target, w);
            }
        }

        static float Mountain(float distToEdge, float amplitude, float x, float z)
        {
            // Marginea muntilor nu e dreapta: o deplasam cu zgomot, ca sa apara vai si creste
            float wobble = (Mathf.PerlinNoise(x * 0.018f + 70f, z * 0.018f + 33f) - 0.5f) * 50f;
            float t = 1f - Smooth(0f, 85f, distToEdge + wobble);
            if (t <= 0f) return 0f;
            float massif = 0.35f + 1.1f * Mathf.PerlinNoise(x * 0.011f + 40f, z * 0.011f + 17f);
            float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.04f + 5f, z * 0.04f + 9f) * 2f - 1f);
            return amplitude * Mathf.Pow(t, 1.8f) * massif + ridge * ridge * 9f * t;
        }

        static float[,] Blur(float[,] src, int res, int radius)
        {
            var tmp = new float[res, res];
            var dst = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float s = 0; int n = 0;
                for (int k = -radius; k <= radius; k++) { int xx = x + k; if (xx < 0 || xx >= res) continue; s += src[z, xx]; n++; }
                tmp[z, x] = s / n;
            }
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float s = 0; int n = 0;
                for (int k = -radius; k <= radius; k++) { int zz = z + k; if (zz < 0 || zz >= res) continue; s += tmp[zz, x]; n++; }
                dst[z, x] = s / n;
            }
            return dst;
        }

        static float Sample(float[,] h, int res, float step, Vector2 p)
        {
            int xi = Mathf.Clamp(Mathf.RoundToInt(p.x / step), 0, res - 1);
            int zi = Mathf.Clamp(Mathf.RoundToInt(p.y / step), 0, res - 1);
            return h[zi, xi];
        }

        // ---------------------------------------------------------------- texturi

        public static void PaintTextures(Terrain terrain)
        {
            var td = terrain.terrainData;
            Undo.RegisterCompleteObjectUndo(td, "Picteaza texturile");
            td.terrainLayers = CreateLayers();

            int res = td.alphamapResolution;
            int n = LayerIds.Length;
            var maps = new float[res, res, n];
            var w = new float[n];

            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float nx = (xi + 0.5f) / res, nz = (zi + 0.5f) / res;
                var p = new Vector2(nx * WorldLayout.Size, nz * WorldLayout.Size);
                float slope = td.GetSteepness(nx, nz);
                float height = td.GetInterpolatedHeight(nx, nz);

                float rock = Smooth(30f, 42f, slope);
                float moss = Smooth(17f, 28f, slope) * (1f - rock);

                float lf = WorldLayout.LakeFactor(p);
                float ds = WorldLayout.DistanceToPolyline(p, WorldLayout.Stream);
                float mud = Mathf.Max(1f - Smooth(1.0f, 1.35f, lf), 1f - Smooth(WorldLayout.StreamWidth * 0.8f, WorldLayout.StreamWidth * 2f, ds));
                mud = Mathf.Max(mud, 1f - Smooth(WorldLayout.WaterLevel + 0.3f, WorldLayout.WaterLevel + 1.5f, height));

                float edgeNoise = (Mathf.PerlinNoise(p.x * 0.3f, p.y * 0.3f) - 0.5f) * 1.2f;
                float trail = 1f - Smooth(1.2f, 2.8f, WorldLayout.DistanceToAnyPath(p) + edgeNoise);
                trail = Mathf.Max(trail, 1f - Smooth(5f, 7f, Vector2.Distance(p, WorldLayout.Crossroads) + edgeNoise));

                float leaves = 0.75f * Smooth(0.55f, 0.72f, Mathf.PerlinNoise(p.x * 0.035f + 9f, p.y * 0.035f + 2f));
                float clearing = 1f - Smooth(WorldLayout.ClearingRadius * 0.6f, WorldLayout.ClearingRadius, Vector2.Distance(p, WorldLayout.Clearing));
                leaves *= 1f - clearing;

                for (int i = 0; i < n; i++) w[i] = 0f;
                float remaining = 1f;
                w[Rock] = rock; remaining -= rock;
                w[Moss] = moss * remaining; remaining -= w[Moss];
                w[Trail] = trail * remaining; remaining -= w[Trail];
                w[Mud] = mud * remaining; remaining -= w[Mud];
                w[Grass] = Smooth(0.15f, 0.6f, GrassAmount(p, slope)) * 0.9f * remaining; remaining -= w[Grass];
                w[Leaves] = leaves * remaining; remaining -= w[Leaves];
                w[Ground] = Mathf.Max(0f, remaining);

                float sum = 0f;
                for (int i = 0; i < n; i++) sum += w[i];
                for (int i = 0; i < n; i++) maps[zi, xi, i] = w[i] / sum;
            }

            td.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(td);
            Debug.Log("[Furtuna] Texturile terenului au fost pictate.");
        }

        static TerrainLayer[] CreateLayers()
        {
            Directory.CreateDirectory(LayerFolder);
            var layers = new TerrainLayer[LayerIds.Length];
            for (int i = 0; i < LayerIds.Length; i++)
            {
                string id = LayerIds[i];
                string path = $"{LayerFolder}/{id}.terrainlayer";
                var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                if (layer == null)
                {
                    layer = new TerrainLayer();
                    AssetDatabase.CreateAsset(layer, path);
                }
                layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{id}/{id}_diff.jpg");
                layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{id}/{id}_normal.jpg");
                layer.maskMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{id}/{id}_mask.png");
                layer.normalScale = 1f;
                // Solul uscat nu straluceste: limitam luciul (canalul A al hartii de rugozitate)
                layer.maskMapRemapMin = new Vector4(0f, 0f, 0f, 0f);
                layer.maskMapRemapMax = new Vector4(1f, 1f, 1f, 0.3f);
                layer.smoothness = 0.1f;
                layer.tileSize = new Vector2(LayerTile[i], LayerTile[i]);
                EditorUtility.SetDirty(layer);
                layers[i] = layer;
            }
            AssetDatabase.SaveAssets();
            return layers;
        }
    }
}
