using System.IO;
using System.Linq;
using Furtuna.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Personajele Mixamo: materiale URP, prefaburi la inaltimi reale si controlerul de animatii al lui Andrei.
    /// Meniu: Furtuna > Personaje.
    /// </summary>
    public static class CharacterBuilder
    {
        const string ModelRoot = "Assets/Furtuna/Models/Personaje";
        const string TexRoot = "Assets/Furtuna/Models/Personaje/Texturi";
        const string MatRoot = "Assets/Furtuna/Materials/Personaje";
        const string PrefabRoot = "Assets/Furtuna/Prefabs/Personaje";
        const string AnimRoot = "Assets/Furtuna/Animatii";

        // nume, inaltimea dorita (m), nuanta (pentru imbatranirea Ilincai)
        static readonly (string name, float height, Color tint)[] Characters =
        {
            ("Andrei", 1.80f, Color.white),
            ("Vasile", 1.74f, Color.white),
            ("Ilinca", 1.58f, new Color(0.62f, 0.58f, 0.56f)),
            ("Ilinca_Vrajitoare", 1.78f, new Color(0.8f, 0.78f, 0.82f)),
            ("Mihai", 1.22f, Color.white),
        };

        [MenuItem("Furtuna/Personaje/2. Pregateste personajele Mixamo")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(MatRoot);
            Directory.CreateDirectory(PrefabRoot);
            Directory.CreateDirectory(AnimRoot);
            foreach (var c in Characters) BuildPrefab(c.name, c.height, c.tint);
            BuildAndreiController();
            AssetDatabase.SaveAssets();
            Debug.Log("[Furtuna] Personajele sunt pregatite.");
        }

        /// <summary>Mos Toma, pescarul (modelul Mixamo "Abe").</summary>
        [MenuItem("Furtuna/Personaje/Pregateste-l pe Mos Toma")]
        public static void BuildToma()
        {
            BuildPrefab("Toma", 1.68f, Color.white);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Toate animatiile Mixamo din folder: Humanoid, pe loc, in bucla (exceptie: saritura si gesturile).</summary>
        [MenuItem("Furtuna/Personaje/Configureaza animatiile")]
        public static void ConfigureAnimations()
        {
            string[] once = { "Saritura", "Arata" };
            foreach (var f in Directory.GetFiles($"{ModelRoot}/Animatii", "*.fbx"))
            {
                string p = f.Replace("\\", "/");
                string n = Path.GetFileNameWithoutExtension(p);
                var imp = (ModelImporter)AssetImporter.GetAtPath(p);
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                var clips = imp.defaultClipAnimations;
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].name = n;
                    clips[i].loopTime = !once.Any(o => n.Contains(o));
                    clips[i].lockRootRotation = true; clips[i].keepOriginalOrientation = true;
                    clips[i].lockRootHeightY = true; clips[i].keepOriginalPositionY = true;
                    clips[i].lockRootPositionXZ = true; clips[i].keepOriginalPositionXZ = true;
                }
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
        }

        static Texture2D Tex(string character, string contains)
        {
            string dir = $"{TexRoot}/{character}";
            if (!Directory.Exists(dir)) return null;
            var f = Directory.GetFiles(dir, "*.png").FirstOrDefault(x => Path.GetFileName(x).ToLower().Contains(contains.ToLower()));
            return f != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace("\\", "/")) : null;
        }

        static void MakeNormal(Texture2D t)
        {
            if (t == null) return;
            var imp = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
            if (imp.textureType == TextureImporterType.NormalMap) return;
            imp.textureType = TextureImporterType.NormalMap;
            imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }

        static void Limit(Texture2D t)
        {
            if (t == null) return;
            var imp = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
            if (imp.maxTextureSize <= 2048) return;
            imp.maxTextureSize = 2048; // texturile Mixamo sunt 4K; 2K e destul si economiseste memorie
            imp.SaveAndReimport();
        }

        /// <summary>Alege texturile potrivite pentru un slot de material (dupa numele materialului).</summary>
        static Material MaterialFor(string character, Material original, Color tint)
        {
            string n = original.name.ToLower();
            Texture2D diff, nrm;
            bool cutout = false;
            if (n.Contains("hair")) { diff = Tex(character, "1002_diffuse"); nrm = null; cutout = true; }
            else if (n.Contains("skeletonzombie_material1")) { diff = Tex(character, "body_diffuse"); nrm = Tex(character, "normal"); }
            else
            {
                diff = Tex(character, "1001_diffuse") ?? Tex(character, "_diffuse");
                if (n.Contains("skeletonzombie")) diff = Tex(character, "skeletonzombie_diffuse");
                nrm = Tex(character, "normal");
            }
            Limit(diff); Limit(nrm); MakeNormal(nrm);

            string path = $"{MatRoot}/{character}_{original.name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", diff);
            m.SetColor("_BaseColor", tint);
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.28f);
            m.SetFloat("_Metallic", 0f);
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", (float)CullMode.Off); m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildPrefab(string name, float height, Color tint)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{name}.fbx");
            if (model == null) { Debug.LogWarning($"[Furtuna] Lipseste modelul {name}"); return; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? null : MaterialFor(name, m, tint)).ToArray();
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
            }
            // Inaltimea reala: masuram modelul (in T-pose inaltimea e corecta)
            var b = inst.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            inst.transform.localScale = Vector3.one * (height / b.size.y);
            var anim = inst.GetComponent<Animator>();
            if (anim != null) { anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; }
            PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabRoot}/{name}.prefab");
            Object.DestroyImmediate(inst);
        }

        static AnimationClip Clip(string file)
        {
            string p = $"{ModelRoot}/Animatii/{file}.fbx";
            return AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        }

        /// <summary>
        /// Controlerul lui Andrei: Locomotie (stat / mers / alergare, amestec dupa Speed),
        /// Saritura (trigger Jump) si Cadere (cand nu atinge pamantul).
        /// </summary>
        public static AnimatorController BuildAndreiController()
        {
            string path = $"{AnimRoot}/Andrei.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("FallSpeed", AnimatorControllerParameterType.Float);
            ac.parameters = ac.parameters.Select(p => { if (p.name == "Grounded") p.defaultBool = true; return p; }).ToArray();

            var sm = ac.layers[0].stateMachine;
            var idle = Clip("Andrei_Inactiv");
            var walk = Clip("Andrei_Mers");
            var run = Clip("Andrei_Alergare");
            var jump = Clip("Andrei_Saritura");
            var fall = Clip("Andrei_Cadere");

            var loco = ac.CreateBlendTreeInController("Locomotie", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            if (idle != null) tree.AddChild(idle, 0f);
            // Pragurile = vitezele de baza din PlayerController (mers 2.8, alergare 6.5 m/s)
            if (walk != null) tree.AddChild(walk, 2.8f);
            if (run != null) tree.AddChild(run, 6.5f);
            sm.defaultState = loco;

            AnimatorState fallState = null;
            if (fall != null)
            {
                fallState = sm.AddState("Cadere");
                fallState.motion = fall;
                var toFall = loco.AddTransition(fallState);
                toFall.hasExitTime = false; toFall.duration = 0.2f;
                toFall.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                toFall.AddCondition(AnimatorConditionMode.Less, -4f, "FallSpeed");
                var land = fallState.AddTransition(loco);
                land.hasExitTime = false; land.duration = 0.15f;
                land.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            }
            if (jump != null)
            {
                var jumpState = sm.AddState("Saritura");
                jumpState.motion = jump;
                var toJump = sm.AddAnyStateTransition(jumpState);
                toJump.hasExitTime = false; toJump.duration = 0.1f; toJump.canTransitionToSelf = false;
                toJump.AddCondition(AnimatorConditionMode.If, 0, "Jump");
                var back = jumpState.AddTransition(fallState != null ? fallState : loco);
                back.hasExitTime = true; back.exitTime = 0.7f; back.duration = 0.2f;
                if (fallState == null) back.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            }
            EditorUtility.SetDirty(ac);
            return ac;
        }

        [MenuItem("Furtuna/Personaje/3. Pune modelul lui Andrei pe jucator")]
        public static void AttachAndrei()
        {
            var player = GameObject.Find("/Andrei");
            if (player == null) { Debug.LogError("[Furtuna] Nu exista jucatorul Andrei in scena."); return; }
            foreach (var n in new[] { "Corp_provizoriu", "Model" })
            {
                var old = player.transform.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Andrei.prefab");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            int layer = LayerMask.NameToLayer("Player");
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            var anim = model.GetComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimRoot}/Andrei.controller");
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            player.GetComponent<PlayerController>().Animator = anim;

            // Lanterna in mana dreapta
            var lantern = player.GetComponent<Lantern>();
            if (lantern != null) lantern.Hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            EditorUtility.SetDirty(player);
        }
    }
}
