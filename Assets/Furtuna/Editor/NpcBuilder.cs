using System.IO;
using System.Linq;
using Furtuna.Atmosfera;
using Furtuna.Interactiuni;
using Furtuna.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Pune personajele in scena: Vasile (padurarul), Ilinca (cu forma de vrajitoare ascunsa),
    /// fantoma lui Mihai si cele trei iele. Meniu: Furtuna > Personaje.
    /// </summary>
    public static class NpcBuilder
    {
        const string PrefabRoot = "Assets/Furtuna/Prefabs/Personaje";
        const string AnimRoot = "Assets/Furtuna/Animatii";
        const string ClipRoot = "Assets/Furtuna/Models/Personaje/Animatii";
        const string MatRoot = "Assets/Furtuna/Materials/Personaje";

        static Terrain T => Terrain.activeTerrain;
        static Vector3 Ground(Vector2 p) => new Vector3(p.x, T.SampleHeight(new Vector3(p.x, 0, p.y)) + T.transform.position.y, p.y);

        static AnimationClip Clip(string name) =>
            AssetDatabase.LoadAllAssetsAtPath($"{ClipRoot}/{name}.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));

        // ---------------------------------------------------------------- controlere de animatie

        static AnimatorController NewController(string name, string defaultClip, out AnimatorState idle)
        {
            string path = $"{AnimRoot}/{name}.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            idle = ac.layers[0].stateMachine.AddState("Inactiv");
            idle.motion = Clip(defaultClip);
            ac.layers[0].stateMachine.defaultState = idle;
            return ac;
        }

        static void BoolState(AnimatorController ac, AnimatorState from, string param, string stateName, string clip)
        {
            if (!ac.parameters.Any(p => p.name == param)) ac.AddParameter(param, AnimatorControllerParameterType.Bool);
            var s = ac.layers[0].stateMachine.AddState(stateName);
            s.motion = Clip(clip);
            var to = from.AddTransition(s); to.hasExitTime = false; to.duration = 0.25f; to.AddCondition(AnimatorConditionMode.If, 0, param);
            var back = s.AddTransition(from); back.hasExitTime = false; back.duration = 0.25f; back.AddCondition(AnimatorConditionMode.IfNot, 0, param);
        }

        static AnimatorController VasileController()
        {
            var ac = NewController("Vasile", "Andrei_Inactiv", out var idle);
            BoolState(ac, idle, "Talking", "Vorbeste", "Vasile_Vorbeste");
            BoolState(ac, idle, "Walking", "Mers", "Andrei_Mers");
            return ac;
        }

        /// <summary>Adauga starea de mers la controllerul lui Vasile existent (fara sa refaca personajele).</summary>
        [MenuItem("Furtuna/Personaje/Vasile: adauga mersul")]
        public static void AddVasileWalk()
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{AnimRoot}/Vasile.controller");
            if (ac == null || ac.parameters.Any(p => p.name == "Walking")) return;
            var idle = ac.layers[0].stateMachine.defaultState;
            BoolState(ac, idle, "Walking", "Mers", "Andrei_Mers");
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
        }

        static AnimatorController IlincaController()
        {
            var ac = NewController("Ilinca", "Ilinca_Inactiv", out var idle);
            BoolState(ac, idle, "Talking", "Vorbeste", "Vasile_Vorbeste");
            BoolState(ac, idle, "Walking", "Mers", "Ilinca_Mers");
            BoolState(ac, idle, "Ritual", "Ritual", "Ilinca_Ritual");
            return ac;
        }

        static AnimatorController MihaiController()
        {
            var ac = NewController("Mihai", "Mihai_Trist", out var idle);
            ac.AddParameter("Point", AnimatorControllerParameterType.Trigger);
            var point = ac.layers[0].stateMachine.AddState("Arata");
            point.motion = Clip("Mihai_Arata");
            var to = idle.AddTransition(point); to.hasExitTime = false; to.duration = 0.3f; to.AddCondition(AnimatorConditionMode.If, 0, "Point");
            var back = point.AddTransition(idle); back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.3f;
            return ac;
        }

        static AnimatorController SimpleController(string name, string clip)
        {
            return NewController(name, clip, out _);
        }

        // ---------------------------------------------------------------- materialul de fantoma

        static Material GhostMat(string name, Texture tex, Color color, Color rim)
        {
            string path = $"{MatRoot}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Furtuna/Ghost")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Furtuna/Ghost");
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_Color", color);
            m.SetColor("_RimColor", rim);
            m.SetColor("_EdgeColor", rim);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- plasare

        static GameObject Place(string prefabName, Transform parent, string name, Vector2 pos, Vector2 lookAt, RuntimeAnimatorController ctrl)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/{prefabName}.prefab");
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = Ground(pos);
            var dir = lookAt - pos;
            root.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var anim = model.GetComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            return root;
        }

        static void Ghostify(GameObject go, Material mat)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static void AddBody(GameObject root, float height, bool solid)
        {
            var c = root.AddComponent<CapsuleCollider>();
            c.height = height; c.radius = 0.3f; c.center = new Vector3(0, height / 2f, 0);
            c.isTrigger = !solid;
        }

        /// <summary>Punctul de pe malul lacului, in directia data, putin pe uscat.</summary>
        static Vector2 LakeShore(Vector2 towards, float lakeFactor)
        {
            Vector2 c = WorldLayout.LakeCenter, d = (towards - c).normalized;
            for (float r = 5f; r < 80f; r += 0.25f)
                if (WorldLayout.LakeFactor(c + d * r) >= lakeFactor) return c + d * r;
            return towards;
        }

        [MenuItem("Furtuna/Personaje/4. Pune personajele in scena")]
        public static void Build()
        {
            var old = GameObject.Find("/Personaje");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Personaje").transform;

            // Vasile: pe carare, inainte de pod, cu fata spre cei care vin de la start
            Vector2 vPos = new Vector2(127f, 70f);
            var vasile = Place("Vasile", root, "Vasile (padurarul)", vPos, WorldLayout.Start, VasileController());
            AddBody(vasile, 1.75f, true);
            var vd = vasile.AddComponent<NpcDialogue>();
            vd.SpeakerName = "Vasile, padurarul";
            vd.Animator = vasile.GetComponentInChildren<Animator>();
            vd.GiveItem = "lanterna";
            vd.Lines = new[]
            {
                "Hei, tinere! Unde mergi pe vremea asta?",
                "Vine furtuna dinspre munte. Singurul adapost e cabana veche de pe deal, dincolo de Lacul Negru.",
                "Ia lanterna asta (tasta L). Si asculta-ma bine: nu primi nimic de la nimeni din padure.",
                "Podul de peste parau e rupt. Daca-mi aduci trei scanduri, ti-l repar. Altfel, sari pe pietre... dar ai grija la apa.",
            };

            // Ilinca: la rascruce, langa troita
            Vector2 iPos = WorldLayout.Crossroads + new Vector2(-4f, 3f);
            var ilinca = Place("Ilinca", root, "Ilinca (batrana)", iPos, new Vector2(122f, 125f), IlincaController());
            AddBody(ilinca, 1.6f, true);
            var id = ilinca.AddComponent<NpcDialogue>();
            id.SpeakerName = "Baba Ilinca";
            id.Animator = ilinca.GetComponentInChildren<Animator>();
            id.Lines = new[]
            {
                "Ajuta-ma, puiule... Mi-am pierdut capra prin padure si m-am lovit la picior.",
                "Adu-mi niste ierburi de leac: matraguna, pelin si avrameasca. Cresc pe langa lac.",
                "Coliba mea e dincolo de lac, sub munte. Te astept acolo cu un ceai cald...",
            };
            // Forma de vrajitoare (morfismul din ritual), ascunsa pana atunci
            var witch = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Ilinca_Vrajitoare.prefab"), ilinca.transform);
            witch.name = "Forma_Vrajitoare";
            witch.transform.localPosition = Vector3.zero;
            witch.GetComponent<Animator>().runtimeAnimatorController = SimpleController("Vrajitoare", "Ilinca_Ritual");
            witch.SetActive(false);

            // Mihai: fantoma pe malul de sud-vest al lacului
            Vector2 mPos = LakeShore(new Vector2(185f, 128f), 1.12f);
            var mihai = Place("Mihai", root, "Mihai (fantoma)", mPos, WorldLayout.LakeCenter, MihaiController());
            var mTex = mihai.GetComponentInChildren<Renderer>().sharedMaterial.GetTexture("_BaseMap");
            Ghostify(mihai, GhostMat("Fantoma_Mihai", mTex, new Color(0.55f, 0.7f, 1f, 0.28f), new Color(0.45f, 0.7f, 1f)));
            AddBody(mihai, 1.2f, false);
            mihai.AddComponent<Dissolve>();

            // Ielele: trei in cerc, in poiana, dansand si rotindu-se incet
            var circle = new GameObject("Ielele").transform;
            circle.SetParent(root, false);
            circle.position = Ground(WorldLayout.Clearing) + Vector3.up * 0.15f;
            var ieleTex = ilinca.GetComponentInChildren<Renderer>().sharedMaterial.GetTexture("_BaseMap");
            var ieleMat = GhostMat("Fantoma_Iele", ieleTex, new Color(0.9f, 0.95f, 1f, 0.32f), new Color(0.85f, 0.92f, 1f));
            var danceCtrl = SimpleController("Iele", "Iele_Dans");
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                var offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.2f;
                var iele = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Ilinca.prefab"), circle);
                iele.name = $"Iana_{i + 1}";
                iele.transform.localPosition = offset;
                iele.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, offset.normalized));
                var anim = iele.GetComponent<Animator>();
                anim.runtimeAnimatorController = danceCtrl;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                Ghostify(iele, ieleMat);
                iele.AddComponent<Dissolve>();
            }
            circle.gameObject.AddComponent<SlowSpin>();

            Debug.Log("[Furtuna] Personajele sunt in scena.");
        }
    }
}
