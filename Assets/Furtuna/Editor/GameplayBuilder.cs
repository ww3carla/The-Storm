using System.Collections.Generic;
using System.Linq;
using Furtuna.Atmosfera;
using Furtuna.Inamici;
using Furtuna.Interactiuni;
using Furtuna.Joc;
using Furtuna.Player;
using Furtuna.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Pune povestea in scena: regizorul, misiunile, obiectele de adunat, torta,
    /// ritualul, ielele si pricoliciul, si leaga referintele intre ele. Meniu: Furtuna > Joc.
    /// </summary>
    public static class GameplayBuilder
    {
        static Terrain T => Terrain.activeTerrain;
        static Vector3 Ground(Vector2 p) => new Vector3(p.x, T.SampleHeight(new Vector3(p.x, 0, p.y)) + T.transform.position.y, p.y);
        static Vector3 NavGround(Vector2 p) => NavMesh.SamplePosition(Ground(p), out var h, 6f, NavMesh.AllAreas) ? h.position : Ground(p);

        static GameObject Find(string path)
        {
            var parts = path.Trim('/').Split('/');
            var root = GameObject.Find("/" + parts[0]);
            if (root == null) return null;
            Transform t = root.transform;
            for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
            return t != null ? t.gameObject : null;
        }

        static Transform Marker(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(pos, rot);
            return g;
        }

        // ---------------------------------------------------------------- obiecte de adunat

        static Material Mat(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        static GameObject PickupObject(Transform parent, string name, Vector3 pos, string item, string display, Color glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos + Vector3.up * 0.35f;
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.55f;
            col.isTrigger = true; // nu blocheaza mersul, dar raza E il gaseste
            var p = go.AddComponent<Pickup>();
            p.Item = item; p.DisplayName = display;
            var lg = new GameObject("Stralucire");
            lg.transform.SetParent(go.transform, false);
            lg.transform.localPosition = Vector3.up * 0.3f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = glow; l.range = 2.2f; l.intensity = 0.8f; l.shadows = LightShadows.None;
            return go;
        }

        static void AddBox(Transform parent, Vector3 localPos, Vector3 size, Vector3 euler, Material m)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.localPosition = localPos;
            b.transform.localRotation = Quaternion.Euler(euler);
            b.transform.localScale = size;
            b.GetComponent<MeshRenderer>().sharedMaterial = m;
        }

        static GameObject Plank(Transform parent, int i, Vector2 p)
        {
            var go = PickupObject(parent, $"Scandura_{i}", Ground(p), "scandura", "scandura", new Color(1f, 0.85f, 0.6f));
            AddBox(go.transform, Vector3.zero, new Vector3(1.2f, 0.04f, 0.22f), new Vector3(0, 0, 12f), Mat("Assets/Furtuna/Materials/Constructii/weathered_brown_planks.mat"));
            go.GetComponent<Pickup>().Float = false;
            return go;
        }

        static GameObject Herb(Transform parent, int i, Vector2 p, string display)
        {
            var go = PickupObject(parent, $"Iarba_{i}", Ground(p), "iarba", display, new Color(0.55f, 1f, 0.6f));
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Furtuna/Prefabs/Vegetatie/nettle_plant_small_a.prefab");
            if (src != null)
            {
                var plant = (GameObject)PrefabUtility.InstantiatePrefab(src, go.transform);
                plant.transform.localPosition = Vector3.down * 0.3f;
                plant.transform.localScale = Vector3.one * 0.9f;
                foreach (var c in plant.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }
            go.GetComponent<Pickup>().Float = false;
            return go;
        }

        static GameObject Toy(Transform parent, Vector3 pos)
        {
            var go = PickupObject(parent, "Calutul_lui_Mihai", pos, "calut", "calutul lui Mihai", new Color(0.6f, 0.75f, 1f));
            var m = Mat("Assets/Furtuna/Materials/Constructii/weathered_brown_planks.mat");
            var root = new GameObject("Calut").transform;
            root.SetParent(go.transform, false);
            root.localScale = Vector3.one * 0.9f;
            AddBox(root, new Vector3(0, 0.12f, 0), new Vector3(0.26f, 0.09f, 0.09f), Vector3.zero, m);        // corp
            AddBox(root, new Vector3(0.14f, 0.2f, 0), new Vector3(0.06f, 0.14f, 0.06f), new Vector3(0, 0, -20f), m); // gat
            AddBox(root, new Vector3(0.19f, 0.27f, 0), new Vector3(0.1f, 0.06f, 0.06f), Vector3.zero, m);     // cap
            foreach (var x in new[] { -0.09f, 0.09f })
            foreach (var z in new[] { -0.03f, 0.03f })
                AddBox(root, new Vector3(x, 0.04f, z), new Vector3(0.03f, 0.1f, 0.03f), Vector3.zero, m);    // picioare
            AddBox(root, new Vector3(0f, 0.0f, 0f), new Vector3(0.32f, 0.02f, 0.12f), Vector3.zero, m);      // talpa balansoar
            return go;
        }

        static ParticleSystem SmokeBurst(Transform parent, string name, Color color, int count, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.startColor = color;
            main.gravityModifier = -0.05f;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat("Assets/Furtuna/Materials/Particule/Fum.mat");
            return ps;
        }

        static Vector2 Shore(Vector2 towards, float lf)
        {
            Vector2 c = WorldLayout.LakeCenter, d = (towards - c).normalized;
            for (float r = 5f; r < 90f; r += 0.25f) if (WorldLayout.LakeFactor(c + d * r) >= lf) return c + d * r;
            return towards;
        }

        // ---------------------------------------------------------------- constructie

        [MenuItem("Furtuna/Joc/Construieste povestea")]
        public static void Build()
        {
            var old = GameObject.Find("/Poveste");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Poveste").transform;

            var player = GameObject.Find("/Andrei");
            var weather = Object.FindAnyObjectByType<Weather>();
            var clock = Object.FindAnyObjectByType<TimeOfDay>();

            // Regizorul
            root.gameObject.AddComponent<Furtuna.UI.ControlsHelp>();
            var story = root.gameObject.AddComponent<Story>();
            story.Weather = weather;
            story.Clock = clock;
            var wiring = root.gameObject.AddComponent<StoryWiring>();

            // Personajele
            var vasile = Find("/Personaje/Vasile (padurarul)").GetComponent<NpcDialogue>();
            var ilincaGo = Find("/Personaje/Ilinca (batrana)");
            var ilinca = ilincaGo.GetComponent<NpcDialogue>();
            var mihaiGo = Find("/Personaje/Mihai (fantoma)");
            wiring.Vasile = vasile;
            wiring.Ilinca = ilinca;
            wiring.Mihai = mihaiGo.GetComponent<Dissolve>();
            wiring.MihaiAnimator = mihaiGo.GetComponentInChildren<Animator>();

            var hut = Find("/Constructii/Coliba Ilincai").transform;
            wiring.IlincaHutSpot = Marker(root, "Ilinca_la_coliba", hut.TransformPoint(new Vector3(1.0f, 0f, -3.2f)), Quaternion.LookRotation(-hut.forward));
            wiring.IlincaHutSpot.position = NavGround(new Vector2(wiring.IlincaHutSpot.position.x, wiring.IlincaHutSpot.position.z));

            // Scandurile (marginea padurii, inainte de pod)
            var items = new GameObject("Obiecte").transform;
            items.SetParent(root, false);
            wiring.Planks = new[] { Plank(items, 1, new Vector2(146f, 58f)), Plank(items, 2, new Vector2(112f, 74f)), Plank(items, 3, new Vector2(134f, 92f)) };

            // Ierburile (pe malurile lacului)
            wiring.Herbs = new[]
            {
                Herb(items, 1, Shore(new Vector2(170f, 125f), 1.3f), "matraguna"),
                Herb(items, 2, Shore(new Vector2(225f, 105f), 1.3f), "pelin"),
                Herb(items, 3, Shore(new Vector2(262f, 150f), 1.3f), "avrameasca"),
            };

            // Caluțul lui Mihai, in namol langa apa
            var mihaiPos = new Vector2(mihaiGo.transform.position.x, mihaiGo.transform.position.z);
            var toyPos = Shore(mihaiPos + (mihaiPos - WorldLayout.LakeCenter).normalized * -3f, 1.06f);
            wiring.Toy = Toy(items, Ground(toyPos));

            // Podul si torta
            wiring.BridgeRepair = Find("/Constructii/Podul rupt/Scanduri_Reparate");
            var fire = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Furtuna/Prefabs/Efecte/Foc.prefab");
            var hand = player.GetComponentInChildren<Animator>()?.GetBoneTransform(HumanBodyBones.LeftHand);
            var oldTorch = player.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Torta");
            if (oldTorch != null) Object.DestroyImmediate(oldTorch.gameObject);
            var torch = new GameObject("Torta");
            torch.transform.SetParent(hand != null ? hand : player.transform, false);
            torch.transform.localPosition = new Vector3(0f, 0.08f, 0.04f);
            torch.transform.localRotation = Quaternion.identity;
            AddBox(torch.transform, new Vector3(0, 0.15f, 0), new Vector3(0.04f, 0.5f, 0.04f), Vector3.zero, Mat("Assets/Furtuna/Materials/Constructii/bark_brown_02.mat"));
            var torchFire = (GameObject)PrefabUtility.InstantiatePrefab(fire, torch.transform);
            torchFire.transform.localPosition = new Vector3(0, 0.42f, 0);
            torchFire.transform.localScale = Vector3.one * 0.25f;
            var tl = torchFire.GetComponentInChildren<Light>();
            if (tl != null) { tl.range = 9f; tl.shadows = LightShadows.None; var ff = tl.GetComponent<FireFlicker>(); if (ff != null) ff.BaseIntensity = 2.2f; }
            torchFire.AddComponent<FireRegistry>();
            var torchComp = torch.AddComponent<Furtuna.Player.Torch>();
            torchComp.Fire = torchFire;
            wiring.Torch = torch;

            // Vatra cabanei
            wiring.Hearth = Find("/Constructii/Cabana/Vatra_Interactiune").GetComponent<FireLighter>();

            // Locuri: rascrucea si ambuscada (carare spre poiana)
            wiring.CrossroadsPoint = Marker(root, "Rascruce", Ground(WorldLayout.Crossroads), Quaternion.identity);
            wiring.AmbushPoint = Marker(root, "Ambuscada", Ground(new Vector2(136f, 184f)), Quaternion.identity);

            // Ritualul
            var circle = Find("/Constructii/Cercul ritualului").transform;
            Vector2 c2 = new Vector2(circle.position.x, circle.position.z);
            Vector2 dir = (WorldLayout.Crossroads - c2).normalized;
            var ritual = circle.gameObject.GetComponent<RitualSequence>() ?? circle.gameObject.AddComponent<RitualSequence>();
            foreach (var n in new[] { "Loc_Andrei", "Loc_Vrajitoare", "Loc_Scapare", "Fum_Ritual" }) { var o = circle.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            Vector3 face = new Vector3(dir.x, 0, dir.y);
            ritual.PlayerSpot = Marker(circle, "Loc_Andrei", NavGround(c2 + dir * 0.55f), Quaternion.LookRotation(face));
            ritual.WitchSpot = Marker(circle, "Loc_Vrajitoare", NavGround(c2 + dir * 2.8f), Quaternion.LookRotation(-face));
            ritual.EscapeSpot = Marker(circle, "Loc_Scapare", NavGround(c2 + dir * 7f), Quaternion.LookRotation(face));
            ritual.Ilinca = ilincaGo.transform;
            ritual.IlincaModel = ilincaGo.transform.Find("Model").gameObject;
            ritual.WitchModel = ilincaGo.transform.Find("Forma_Vrajitoare").gameObject;
            var candles = circle.Find("Lumanari_Aprinse").gameObject;
            ritual.Candles = candles;
            ritual.RitualLight = candles.GetComponentInChildren<Light>(true);
            candles.SetActive(false);
            ritual.Smoke = SmokeBurst(circle, "Fum_Ritual", new Color(0.25f, 0.22f, 0.3f, 0.8f), 45, 1.6f);
            ritual.Mihai = wiring.Mihai;
            wiring.Ritual = ritual;

            // Pricoliciul
            var pric = BuildPricolici(root, weather);

            // Ielele
            var ieleRoot = Find("/Personaje/Ielele");
            var guard = ieleRoot.GetComponent<IeleGuard>() ?? ieleRoot.AddComponent<IeleGuard>();
            guard.Weather = weather;
            guard.IeleRenderers = ieleRoot.GetComponentsInChildren<Renderer>();
            guard.Entrance = Marker(root, "Iele_Intrare", NavGround(new Vector2(104f, 210f)), Quaternion.identity);
            guard.Exit = Marker(root, "Iele_Iesire", NavGround(new Vector2(112f, 244f)), Quaternion.identity);
            guard.Pricolici = pric;
            guard.Blockers = ~(1 << LayerMask.NameToLayer("Ignore Raycast"));

            // Locurile cu nume pentru busola
            var cabinT = Find("/Constructii/Cabana").transform;
            var door = cabinT.TransformPoint(new Vector3(-1.1f, 0f, -4.5f));
            var cabinMark = Marker(root, "Cabana_intrare", NavGround(new Vector2(door.x, door.z)), Quaternion.identity);
            story.PointNames = new[] { "vasile", "rascruce", "coliba", "poiana_intrare", "poiana_iesire", "cabana" };
            story.PointTransforms = new[] { vasile.transform, wiring.CrossroadsPoint, wiring.IlincaHutSpot, guard.Entrance, guard.Exit, cabinMark };

            // Scena in Build Settings (ca Enter sa poata reporni jocul)
            var scenePath = EditorSceneManager.GetActiveScene().path;
            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == scenePath)) { list.Insert(0, new EditorBuildSettingsScene(scenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }

            Debug.Log("[Furtuna] Povestea e in scena.");
        }

        static PricoliciAI BuildPricolici(Transform root, Weather weather)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Wolf/URP/Wolf/Prefab/Wolf_URP.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.name = "Pricoliciul";
            go.transform.position = NavGround(WorldLayout.Clearing);
            go.transform.localScale = Vector3.one * 1.9f;
            // Blana mai intunecata
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string path = $"Assets/Furtuna/Materials/Pricolici_{i}_{mats[i].name}.mat".Replace(" ", "_");
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) { m = new Material(mats[i]); AssetDatabase.CreateAsset(m, path); }
                    foreach (var prop in new[] { "_BaseColor", "_Color", "_Tint" }) if (m.HasProperty(prop)) m.SetColor(prop, new Color(0.32f, 0.28f, 0.28f));
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            var anim = go.GetComponentInChildren<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Furtuna/Animatii/Lup.controller");
            anim.applyRootMotion = false;
            if (!go.TryGetComponent<NavMeshAgent>(out var agent)) agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.5f; agent.height = 1.9f; agent.angularSpeed = 300f; agent.acceleration = 10f; agent.stoppingDistance = 0.8f;

            // Ochi rosii mereu aprinsi
            var tmpAi = go.AddComponent<WolfAI>();
            var addEyes = typeof(WolfBuilder).GetMethod("AddEyes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            addEyes.Invoke(null, new object[] { go, tmpAi });
            var eyeLight = tmpAi.EyeGlow; var eyeMeshes = tmpAi.EyeMeshes;
            Object.DestroyImmediate(tmpAi);
            eyeLight.enabled = true; eyeLight.intensity = 1.2f; eyeLight.range = 1.8f;
            foreach (var m in eyeMeshes) m.enabled = true;

            var ai = go.AddComponent<PricoliciAI>();
            ai.Weather = weather;
            ai.Animator = anim;
            var cabin = Find("/Constructii/Cabana").transform;
            var corners = new List<Vector3>();
            foreach (var x in new[] { -3.2f, 3.2f }) foreach (var z in new[] { -2.5f, 2.5f }) foreach (var y in new[] { -0.3f, 3f }) corners.Add(cabin.TransformPoint(new Vector3(x, y, z)));
            var b = new Bounds(corners[0], Vector3.zero);
            foreach (var p in corners) b.Encapsulate(p);
            ai.CabinZone = b;
            var patrol = cabin.TransformPoint(new Vector3(1.5f, 0f, -5f));
            ai.CabinPatrol = Marker(root, "Pricolici_Tarcoale", NavGround(new Vector2(patrol.x, patrol.z)), Quaternion.identity);
            ai.Ash = SmokeBurst(root, "Cenusa_Pricolici", new Color(0.35f, 0.33f, 0.32f, 0.9f), 70, 1.2f);
            return ai;
        }
    }
}
