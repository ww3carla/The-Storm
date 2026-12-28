using System.IO;
using System.Linq;
using Furtuna.Inamici;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// NavMesh-ul (harta pe care lupii isi gasesc drumul), controlerul de animatii al lupului
    /// si cei trei lupi din padure, fiecare cu traseul lui de patrulare. Meniu: Furtuna > Inamici.
    /// </summary>
    public static class WolfBuilder
    {
        const string WolfPrefab = "Assets/Wolf/URP/Wolf/Prefab/Wolf_URP.prefab";
        const string WolfAnimFolder = "Assets/Wolf";
        const string AnimRoot = "Assets/Furtuna/Animatii";

        [MenuItem("Furtuna/Inamici/1. Coace NavMesh")]
        public static void BakeNavMesh()
        {
            var go = GameObject.Find("/Navigatie") ?? new GameObject("Navigatie");
            if (!go.TryGetComponent<NavMeshSurface>(out var surface)) surface = go.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            int player = LayerMask.NameToLayer("Player");
            surface.layerMask = ~((1 << player) | (1 << LayerMask.NameToLayer("Ignore Raycast")));
            surface.BuildNavMesh();
            EditorUtility.SetDirty(surface);
            Debug.Log("[Furtuna] NavMesh copt.");
        }

        static AnimationClip WolfClip(string startsWith)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { WolfAnimFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview") && c.name.StartsWith(startsWith)) return c;
            }
            return null;
        }

        static AnimatorController WolfController()
        {
            string path = $"{AnimRoot}/Lup.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            var sm = ac.layers[0].stateMachine;
            var loco = ac.CreateBlendTreeInController("Locomotie", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            var idle = WolfClip("Idle_New"); var walk = WolfClip("Walking"); var run = WolfClip("Running_New");
            if (idle != null) tree.AddChild(idle, 0f);
            if (walk != null) tree.AddChild(walk, 1.4f);
            if (run != null) tree.AddChild(run, 6.2f);
            sm.defaultState = loco;
            var bite = WolfClip("AttackL");
            if (bite != null)
            {
                var atk = sm.AddState("Atac");
                atk.motion = bite;
                var to = sm.AddAnyStateTransition(atk); to.hasExitTime = false; to.duration = 0.1f; to.AddCondition(AnimatorConditionMode.If, 0, "Attack");
                var back = atk.AddTransition(loco); back.hasExitTime = true; back.exitTime = 0.9f; back.duration = 0.2f;
            }
            return ac;
        }

        static Vector3 OnNavMesh(Vector3 p)
        {
            return NavMesh.SamplePosition(p, out var hit, 10f, NavMesh.AllAreas) ? hit.position : p;
        }

        [MenuItem("Furtuna/Inamici/2. Pune lupii")]
        public static void PlaceWolves()
        {
            var old = GameObject.Find("/Lupi");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Lupi").transform;
            var ctrl = WolfController();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WolfPrefab);

            // Trei zone de patrulare in padurea dintre rascruce si poiana ielelor
            Vector3[] centers = { new Vector3(126f, 0f, 178f), new Vector3(108f, 0f, 196f), new Vector3(150f, 0f, 200f) };
            var t = Terrain.activeTerrain;
            for (int i = 0; i < centers.Length; i++)
            {
                var c = centers[i];
                c.y = t.SampleHeight(c);
                var wpRoot = new GameObject($"Traseu_Lup_{i + 1}").transform;
                wpRoot.SetParent(root, false);
                var wps = new Transform[4];
                for (int k = 0; k < 4; k++)
                {
                    float a = (k / 4f + i * 0.13f) * Mathf.PI * 2f;
                    var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 14f;
                    p.y = t.SampleHeight(p);
                    var w = new GameObject($"Punct_{k + 1}").transform;
                    w.SetParent(wpRoot, false);
                    w.position = OnNavMesh(p);
                    wps[k] = w;
                }

                var wolf = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                wolf.name = $"Lup_{i + 1}";
                wolf.transform.position = wps[0].position;
                var anim = wolf.GetComponentInChildren<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                if (!wolf.TryGetComponent<NavMeshAgent>(out var agent)) agent = wolf.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f; agent.height = 1f; agent.speed = 1.4f; agent.angularSpeed = 360f;
                agent.acceleration = 14f; agent.stoppingDistance = 0.4f; agent.autoBraking = true;
                var ai = wolf.AddComponent<WolfAI>();
                ai.Waypoints = wps;
                ai.Animator = anim;
                AddEyes(wolf, ai);
                ai.SightBlockers = ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
            }

            // Focurile de care fug lupii
            foreach (var path in new[] { "/Constructii/Coliba Ilincai/Foc_Afara", "/Constructii/Cabana/Foc_Vatra" })
            {
                var f = GameObject.Find(path) ?? FindInactive(path);
                if (f != null && f.GetComponent<FireRegistry>() == null) f.AddComponent<FireRegistry>();
            }
            Debug.Log("[Furtuna] Lupii sunt in padure.");
        }

        /// <summary>Ochii care se aprind: o lumina rosie mica si doua puncte stralucitoare, atasate de cap.</summary>
        static void AddEyes(GameObject wolf, WolfAI ai)
        {
            var anim = wolf.GetComponentInChildren<Animator>();
            // Capul: osul cu "head" in nume, altfel un punct in fata
            Transform head = wolf.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.ToLower().Contains("head"));
            var eyes = new GameObject("Ochi").transform;
            eyes.SetParent(head != null ? head : wolf.transform, false);
            if (head == null) eyes.localPosition = new Vector3(0f, 0.74f, 0.62f);
            else { eyes.position = head.position + wolf.transform.forward * 0.12f + wolf.transform.up * 0.04f; eyes.rotation = wolf.transform.rotation; }

            var light = eyes.gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.15f, 0.08f);
            light.range = 0.9f; light.intensity = 0f; light.shadows = LightShadows.None; light.enabled = false;
            ai.EyeGlow = light;

            string matPath = "Assets/Furtuna/Materials/Ochi_Lup.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                mat.SetColor("_BaseColor", new Color(4f, 0.6f, 0.2f, 1f)); // HDR: straluceste in bloom
                AssetDatabase.CreateAsset(mat, matPath);
            }
            var meshes = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.name = i == 0 ? "Ochi_Stang" : "Ochi_Drept";
                s.transform.SetParent(eyes, false);
                s.transform.localPosition = new Vector3(i == 0 ? -0.045f : 0.045f, 0f, 0f);
                s.transform.localScale = Vector3.one * 0.022f;
                var r = s.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.enabled = false;
                meshes[i] = r;
            }
            ai.EyeMeshes = meshes;
        }

        [MenuItem("Furtuna/Inamici/3. Pune corbul")]
        public static void PlaceCrow()
        {
            var old = GameObject.Find("/Corbul");
            if (old != null) Object.DestroyImmediate(old);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/living birds/resources/lb_crowHQ.prefab");
            var crow = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(crow, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            crow.name = "Corbul";
            // Scoatem scriptul vechi (lipsa) si fizica pasarii; zborul il face CrowFlight
            foreach (var t in crow.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var c in crow.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var rb in crow.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
            crow.transform.localScale = Vector3.one * 1.6f;
            var player = GameObject.Find("/Andrei");
            crow.transform.position = (player != null ? player.transform.position : Vector3.zero) + new Vector3(10f, 15f, 0f);
            var flight = crow.AddComponent<CrowFlight>();
            flight.Animator = crow.GetComponentInChildren<Animator>();
            flight.Caw = crow.GetComponent<AudioSource>();
            Debug.Log("[Furtuna] Corbul zboara.");
        }

        static GameObject FindInactive(string path)
        {
            var parts = path.Trim('/').Split('/');
            var rootGo = GameObject.Find("/" + parts[0]);
            if (rootGo == null) return null;
            var t = rootGo.transform;
            for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
            return t != null ? t.gameObject : null;
        }
    }
}
