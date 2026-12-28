using System.Collections.Generic;
using System.IO;
using System.Linq;
using Furtuna.Atmosfera;
using Furtuna.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Construieste atmosfera: cer dinamic, ciclul apus-noapte, ploaie, ceata, fulgere,
    /// focuri, lumanari si luminile din cladiri. Meniu: Furtuna > Atmosfera.
    /// </summary>
    public static class AtmosphereBuilder
    {
        const string TexFolder = "Assets/Furtuna/Textures/Particule";
        const string MatFolder = "Assets/Furtuna/Materials/Particule";
        const string PrefabFolder = "Assets/Furtuna/Prefabs/Efecte";

        [MenuItem("Furtuna/Atmosfera/Construieste atmosfera")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(TexFolder);
            Directory.CreateDirectory(MatFolder);
            Directory.CreateDirectory(PrefabFolder);

            var tex = new Dictionary<string, Texture2D>
            {
                ["soft"] = MakeTexture("particula_moale", 128, SoftDot),
                ["smoke"] = MakeTexture("particula_fum", 256, Smoke),
                ["flame"] = MakeTexture("particula_flacara", 128, Flame),
                ["streak"] = MakeTexture("particula_ploaie", 64, Streak),
            };
            var mFlame = ParticleMat("Flacara", tex["flame"], additive: true, lit: false, soft: true, softFar: 0.12f);
            mFlame.SetColor("_BaseColor", new Color(3f, 2.1f, 1.3f, 1f)); // HDR: flacara e mai luminoasa decat ce lumineaza
            var mSpark = ParticleMat("Scantei", tex["soft"], additive: true, lit: false, soft: false);
            var mSmoke = ParticleMat("Fum", tex["smoke"], additive: false, lit: true, soft: true, softFar: 0.8f);
            var mFog = ParticleMat("Ceata", tex["smoke"], additive: false, lit: true, soft: true, softFar: 3f);
            var mRain = ParticleMat("Ploaie", tex["streak"], additive: false, lit: false, soft: false);
            var mSplash = ParticleMat("Stropi", tex["soft"], additive: false, lit: false, soft: false);

            var firePrefab = BuildFirePrefab(mFlame, mSpark, mSmoke);
            var candlePrefab = BuildCandlePrefab(mFlame);

            var old = GameObject.Find("/Atmosfera");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Atmosfera");

            // Cerul dinamic
            var sky = SkyMaterial();

            // Fulgerul: o lumina directionala separata, fara umbre, stinsa
            var lightningGo = new GameObject("Fulger");
            lightningGo.transform.SetParent(root.transform, false);
            var lightning = lightningGo.AddComponent<Light>();
            lightning.type = LightType.Directional;
            lightning.color = new Color(0.75f, 0.8f, 1f);
            lightning.shadows = LightShadows.None;
            lightning.intensity = 0f;
            lightning.enabled = false;

            // Ploaia (urmeaza camera) si ceata
            var cam = Camera.main;
            foreach (var n in new[] { "Ploaie", "Ceata_Padure" }) { var o = cam.transform.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            var rain = BuildRain(root.transform, mRain, mSplash);
            var rainFollow = rain.gameObject.AddComponent<FollowCamera>();
            rainFollow.Offset = new Vector3(0f, 14f, 0f);
            rainFollow.Lead = 6f;
            var forestFog = BuildFog(root.transform, "Ceata_Padure", cam.transform.position, new Vector3(70f, 2f, 70f), 7f, 0.07f, mFog);
            var fogFollow = forestFog.gameObject.AddComponent<FollowCamera>();
            fogFollow.Offset = new Vector3(0f, -1.2f, 0f);
            fogFollow.Lead = 10f;
            var fogs = new List<ParticleSystem>
            {
                BuildFog(root.transform, "Ceata_Lac", new Vector3(WorldLayout.LakeCenter.x, WorldLayout.WaterLevel + 0.6f, WorldLayout.LakeCenter.y), new Vector3(85f, 1.5f, 70f), 5f, 0.14f, mFog),
                BuildFog(root.transform, "Ceata_Poiana", Ground(WorldLayout.Clearing) + Vector3.up * 0.6f, new Vector3(45f, 1.2f, 45f), 4f, 0.2f, mFog),
                forestFog,
            };

            // Vremea
            var weather = root.AddComponent<Weather>();
            weather.Rain = rain;
            weather.FogSystems = fogs.ToArray();
            weather.Wind = Object.FindAnyObjectByType<WindZone>();
            weather.LightningLight = lightning;
            weather.Terrain = Terrain.activeTerrain;
            weather.WaterMaterials = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Furtuna/Materials/Apa_Lac.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Furtuna/Materials/Apa_Parau.mat"),
            };
            weather.WetRoots = new[] { GameObject.Find("/Constructii")?.transform, GameObject.Find("/Vegetatie/Pietre si lemne")?.transform };

            // Timpul
            var tod = root.AddComponent<TimeOfDay>();
            tod.Sun = GameObject.Find("Soare").GetComponent<Light>();
            tod.Skybox = sky;
            tod.Weather = weather;
            tod.WaterReflection = Object.FindAnyObjectByType<SkyReflection>();
            tod.DuskCube = Cube("kloppenheim_06_4k");
            tod.NightCube = Cube("kloppenheim_02_2k");
            tod.StormCube = Cube("overcast_soil_puresky_2k");
            tod.Apply();

            PlaceFiresAndCandles(firePrefab, candlePrefab);
            Debug.Log("[Furtuna] Atmosfera e gata.");
        }

        static Vector3 Ground(Vector2 p) => new Vector3(p.x, Terrain.activeTerrain.SampleHeight(new Vector3(p.x, 0, p.y)), p.y);
        static Cubemap Cube(string name) => AssetDatabase.LoadAssetAtPath<Cubemap>($"Assets/Furtuna/Skies/{name}.hdr");

        // ================================================================ texturi procedurale

        delegate Color Pixel(float x, float y);

        static Texture2D MakeTexture(string name, int size, Pixel f)
        {
            string path = $"{TexFolder}/{name}.png";
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color SoftDot(float x, float y)
        {
            float r = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - r);
            return new Color(1, 1, 1, a * a * (3 - 2 * a));
        }

        static Color Smoke(float x, float y)
        {
            float r = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
            float n = Mathf.PerlinNoise(x * 5f + 3f, y * 5f + 7f) * 0.6f + Mathf.PerlinNoise(x * 11f + 1f, y * 11f + 9f) * 0.4f;
            float a = Mathf.Clamp01(1f - r) * Mathf.Lerp(0.35f, 1f, n);
            a = a * a * (3 - 2 * a);
            return new Color(1, 1, 1, a);
        }

        static Color Flame(float x, float y)
        {
            // lacrima: lata jos, ascutita sus
            float cx = x - 0.5f;
            float width = Mathf.Lerp(0.42f, 0.02f, Mathf.Pow(y, 0.9f)) * Mathf.Clamp01(y * 6f);
            float d = Mathf.Abs(cx) / Mathf.Max(width, 0.001f);
            float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01((1f - y) * 1.5f);
            a = a * a * (3 - 2 * a);
            float core = Mathf.Clamp01(1f - d * 1.6f) * Mathf.Clamp01(1f - y * 1.4f);
            return new Color(1f, Mathf.Lerp(0.85f, 1f, core), Mathf.Lerp(0.6f, 0.95f, core), a);
        }

        static Color Streak(float x, float y)
        {
            float a = Mathf.Exp(-Mathf.Pow((x - 0.5f) * 9f, 2f)) * Mathf.Sin(y * Mathf.PI);
            return new Color(1, 1, 1, a);
        }

        // ================================================================ materiale

        static Material ParticleMat(string name, Texture2D tex, bool additive, bool lit, bool soft, float softFar = 1.2f)
        {
            string path = $"{MatFolder}/{name}.mat";
            var shader = Shader.Find(lit ? "Universal Render Pipeline/Particles/Simple Lit" : "Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            if (soft)
            {
                m.SetFloat("_SoftParticlesEnabled", 1f);
                m.SetFloat("_SoftParticlesNearFadeDistance", 0f);
                m.SetFloat("_SoftParticlesFarFadeDistance", softFar);
                m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / softFar, 0f, 0f));
                m.EnableKeyword("_SOFTPARTICLES_ON");
            }
            if (lit) m.SetFloat("_ReceiveShadows", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SkyMaterial()
        {
            string path = "Assets/Furtuna/Materials/Cer_Dinamic.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Furtuna/SkyboxBlend")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_SkyDusk", Cube("kloppenheim_06_4k"));
            m.SetTexture("_SkyNight", Cube("kloppenheim_02_2k"));
            m.SetTexture("_SkyStorm", Cube("overcast_soil_puresky_2k"));
            RenderSettings.skybox = m;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================ sisteme de particule

        static ParticleSystem NewSystem(string name, Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Gradient Grad(params (float t, Color c)[] keys)
        {
            var g = new Gradient();
            g.SetKeys(keys.Select(k => new GradientColorKey(k.c, k.t)).ToArray(), keys.Select(k => new GradientAlphaKey(k.c.a, k.t)).ToArray());
            return g;
        }

        static GameObject BuildFirePrefab(Material flame, Material spark, Material smoke)
        {
            var root = new GameObject("Foc");

            var fl = NewSystem("Flacari", root.transform, new Vector3(0f, 0.18f, 0f), flame);
            var main = fl.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            main.maxParticles = 120;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = fl.emission; em.rateOverTime = 55f;
            var sh = fl.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 4f; sh.radius = 0.22f; sh.rotation = new Vector3(-90f, 0, 0);
            var col = fl.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1f, 0.8f, 0.45f, 0f)), (0.1f, new Color(1f, 0.65f, 0.28f, 1f)), (0.55f, new Color(0.95f, 0.32f, 0.06f, 0.75f)), (1f, new Color(0.35f, 0.05f, 0.01f, 0f)));
            var sol = fl.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var fr = fl.GetComponent<ParticleSystemRenderer>();
            fr.renderMode = ParticleSystemRenderMode.Stretch;
            fr.lengthScale = 1.3f;
            fr.velocityScale = 0.12f;
            var noise = fl.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 1.6f; noise.scrollSpeed = 1f;
            fl.GetComponent<ParticleSystemRenderer>().sortingFudge = 2f;

            var sp = NewSystem("Scantei", root.transform, new Vector3(0, 0.2f, 0), spark);
            main = sp.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.startColor = new Color(1f, 0.6f, 0.2f, 1f);
            main.gravityModifier = -0.05f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            em = sp.emission; em.rateOverTime = 7f;
            sh = sp.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.2f; sh.rotation = new Vector3(-90f, 0, 0);
            col = sp.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1f, 0.8f, 0.4f, 1f)), (0.7f, new Color(1f, 0.4f, 0.1f, 0.8f)), (1f, new Color(0.6f, 0.1f, 0f, 0f)));
            noise = sp.noise; noise.enabled = true; noise.strength = 0.9f; noise.frequency = 1.2f;

            var sm = NewSystem("Fum", root.transform, new Vector3(0, 0.55f, 0), smoke);
            main = sm.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.22f, 0.21f, 0.2f, 0.4f);
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            em = sm.emission; em.rateOverTime = 6f;
            sh = sm.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.2f; sh.rotation = new Vector3(-90f, 0, 0);
            col = sm.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1, 1, 1, 0f)), (0.15f, new Color(1, 1, 1, 0.8f)), (1f, new Color(1, 1, 1, 0f)));
            sol = sm.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 4f));
            var rol = sm.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            noise = sm.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.5f;

            var lg = new GameObject("Lumina_Foc");
            lg.transform.SetParent(root.transform, false);
            lg.transform.localPosition = new Vector3(0, 0.45f, 0);
            var light = lg.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.25f);
            light.range = 10f;
            light.intensity = 3f;
            light.shadows = LightShadows.Soft;
            var fk = lg.AddComponent<FireFlicker>();
            fk.BaseIntensity = 3f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/Foc.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildCandlePrefab(Material flame)
        {
            var root = new GameObject("Flacara_Lumanare");
            var ps = NewSystem("Flacara", root.transform, Vector3.zero, flame);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.05f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 20;
            var em = ps.emission; em.rateOverTime = 14f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.002f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1f, 0.9f, 0.6f, 0f)), (0.2f, new Color(1f, 0.8f, 0.45f, 1f)), (1f, new Color(1f, 0.45f, 0.1f, 0f)));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.02f; noise.frequency = 3f;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/Flacara_Lumanare.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static ParticleSystem BuildRain(Transform parent, Material rainMat, Material splashMat)
        {
            var rain = NewSystem("Ploaie", parent, Vector3.zero, rainMat);
            rain.transform.position = Camera.main.transform.position + new Vector3(0f, 14f, 0f);
            rain.transform.rotation = Quaternion.identity;
            var main = rain.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = 1.4f;
            main.startSpeed = 22f;
            main.startSize = 0.022f;
            main.startColor = new Color(0.78f, 0.82f, 0.88f, 0.35f);
            main.maxParticles = 9000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            var em = rain.emission; em.rateOverTime = 5500f;
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(50f, 50f, 0.5f); sh.rotation = new Vector3(90f, 0f, 0f);
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 1f;
            r.velocityScale = 0.025f;
            var c = rain.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.World;
            c.mode = ParticleSystemCollisionMode.Collision3D;
            c.quality = ParticleSystemCollisionQuality.Low;
            c.lifetimeLoss = 1f;
            c.bounce = 0f;

            var splash = NewSystem("Stropi", rain.transform, Vector3.zero, splashMat);
            var sm = splash.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            sm.startColor = new Color(0.8f, 0.85f, 0.9f, 0.35f);
            sm.gravityModifier = 1f;
            sm.maxParticles = 6000;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var se = splash.emission; se.rateOverTime = 0f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 3) });
            var ss = splash.shape; ss.shapeType = ParticleSystemShapeType.Hemisphere; ss.radius = 0.03f; ss.rotation = new Vector3(-90f, 0, 0);
            var sub = rain.subEmitters; sub.enabled = true; sub.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
            return rain;
        }

        static ParticleSystem BuildFog(Transform parent, string name, Vector3 pos, Vector3 box, float rate, float alpha, Material mat)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var ps = NewSystem(name, parent, Vector3.zero, mat);
            ps.transform.position = pos;
            ps.transform.rotation = Quaternion.identity;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(8f, 16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.82f, 0.84f, 0.88f, alpha);
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1, 1, 1, 0f)), (0.25f, new Color(1, 1, 1, 1f)), (0.75f, new Color(1, 1, 1, 1f)), (1f, new Color(1, 1, 1, 0f)));
            var rol = ps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.View;
            r.maxParticleSize = 3f;
            return ps;
        }

        // ================================================================ focuri si lumanari

        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject AddPrefab(GameObject prefab, Transform parent, Vector3 worldPos, string name, float scale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static Light AddLight(Transform parent, string name, Vector3 worldPos, Color color, float range, float intensity, LightShadows shadows, float flicker)
        {
            // Reconstruirea nu trebuie sa dubleze luminile: stergem lumina veche cu acelasi nume
            for (int i = parent.childCount - 1; i >= 0; i--)
                if (parent.GetChild(i).name == name && parent.GetChild(i).GetComponent<Light>() != null)
                    Object.DestroyImmediate(parent.GetChild(i).gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows;
            if (flicker > 0f)
            {
                var f = go.AddComponent<FireFlicker>();
                f.BaseIntensity = intensity;
                f.Amount = flicker;
                f.Wobble = 0.02f;
            }
            return l;
        }

        static void PlaceFiresAndCandles(GameObject fire, GameObject candle)
        {
            var warm = new Color(1f, 0.62f, 0.32f);

            // Focul din vatra cabanei: stins la inceput (il aprinde jucatorul)
            var cabin = GameObject.Find("/Constructii/Cabana");
            var hearth = cabin.transform.Find("Mobila/Vatra_Foc");
            var hb = RendererBounds(hearth.gameObject);
            var hearthFire = AddPrefab(fire, cabin.transform, new Vector3(hb.center.x, hb.min.y + 0.05f, hb.center.z), "Foc_Vatra", 0.7f);
            hearthFire.SetActive(false);

            // Felinarul aprins din cabana (lumina se vede pe fereastra)
            var lantern = cabin.transform.Find("Mobila/Felinar");
            var lb = RendererBounds(lantern.gameObject);
            AddPrefab(candle, lantern, lb.center - Vector3.up * 0.05f, "Flacara");
            AddLight(cabin.transform, "Lumina_Felinar", lb.center + Vector3.up * 0.1f, warm, 8f, 1.6f, LightShadows.Soft, 0.12f);

            // Sfesnicul de pe masa
            var candleObj = cabin.transform.Find("Mobila/Sfesnic");
            var cb = RendererBounds(candleObj.gameObject);
            AddPrefab(candle, candleObj, new Vector3(cb.center.x, cb.max.y + 0.012f, cb.center.z), "Flacara");
            AddLight(cabin.transform, "Lumina_Lumanare", new Vector3(cb.center.x, cb.max.y + 0.1f, cb.center.z), warm, 3.5f, 0.5f, LightShadows.None, 0.25f);

            // Coliba Ilincai: doua lumanari inauntru, focul de afara aprins
            var hut = GameObject.Find("/Constructii/Coliba Ilincai");
            foreach (var n in new[] { "Mobila/Sfesnic_1", "Mobila/Sfesnic_2" })
            {
                var s = hut.transform.Find(n);
                var b = RendererBounds(s.gameObject);
                AddPrefab(candle, s, new Vector3(b.center.x, b.max.y + 0.012f, b.center.z), "Flacara");
            }
            AddLight(hut.transform, "Lumina_Interior", hut.transform.TransformPoint(new Vector3(0f, 1.4f, 0.3f)), warm, 5f, 0.9f, LightShadows.Soft, 0.2f);
            var outside = hut.transform.Find("Vatra_afara");
            var ob = RendererBounds(outside.gameObject);
            AddPrefab(fire, hut.transform, new Vector3(ob.center.x, ob.min.y + 0.05f, ob.center.z), "Foc_Afara", 0.85f);

            // Cercul ritualului: 13 flacari si o singura lumina in mijloc (performanta)
            var ritual = GameObject.Find("/Constructii/Cercul ritualului");
            var lit = new GameObject("Lumanari_Aprinse").transform;
            lit.SetParent(ritual.transform, false);
            foreach (Transform c in ritual.transform.Find("Lumanari"))
            {
                var b = RendererBounds(c.gameObject);
                AddPrefab(candle, lit, new Vector3(b.center.x, b.max.y + 0.012f, b.center.z), "Flacara_" + c.name);
            }
            AddLight(lit, "Lumina_Ritual", ritual.transform.position + Vector3.up * 0.7f, warm, 8f, 2.2f, LightShadows.Soft, 0.18f);
        }
    }
}
