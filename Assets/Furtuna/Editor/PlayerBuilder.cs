using Furtuna.Interactiuni;
using Furtuna.Player;
using Furtuna.UI;
using Furtuna.World;
using UnityEditor;
using UnityEngine;

namespace Furtuna.EditorTools
{
    /// <summary>
    /// Pune jucatorul (Andrei) in scena, cu camera, lanterna, inventarul si interactiunile.
    /// Pana vine modelul Mixamo, Andrei e o capsula. Meniu: Furtuna > Personaje.
    /// </summary>
    public static class PlayerBuilder
    {
        [MenuItem("Furtuna/Personaje/1. Pune-l pe Andrei in scena")]
        public static void Build()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            int notPlayer = ~((1 << playerLayer) | (1 << LayerMask.NameToLayer("Ignore Raycast")));

            var old = GameObject.Find("/Andrei");
            if (old != null) Object.DestroyImmediate(old);

            var t = Terrain.activeTerrain;
            Vector2 s = WorldLayout.Start;
            var pos = new Vector3(s.x, t.SampleHeight(new Vector3(s.x, 0, s.y)) + 0.1f, s.y);
            Vector2 toPath = (WorldLayout.MainPath[1] - s).normalized;

            var andrei = new GameObject("Andrei");
            andrei.tag = "Player";
            andrei.layer = playerLayer;
            andrei.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(toPath.x, 0, toPath.y)));

            var cc = andrei.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 48f; cc.skinWidth = 0.04f;

            // Aspect provizoriu: capsula (fara collider; coliziunea o face CharacterController)
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Corp_provizoriu";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(andrei.transform, false);
            body.transform.localPosition = new Vector3(0, 0.9f, 0);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            body.layer = playerLayer;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Furtuna/Materials/Andrei_provizoriu.mat");
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", new Color(0.22f, 0.28f, 0.2f));
                mat.SetFloat("_Smoothness", 0.2f);
                AssetDatabase.CreateAsset(mat, "Assets/Furtuna/Materials/Andrei_provizoriu.mat");
            }
            body.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var pc = andrei.AddComponent<PlayerController>();
            andrei.AddComponent<Inventory>();
            andrei.AddComponent<PlayerSafety>();
            andrei.AddComponent<PlayerHealth>();
            var inter = andrei.AddComponent<PlayerInteractor>();
            inter.Mask = notPlayer;

            // Lanterna (Spot), in mana dreapta
            var spotGo = new GameObject("Lanterna");
            spotGo.transform.SetParent(andrei.transform, false);
            spotGo.transform.localPosition = new Vector3(0.28f, 1.25f, 0.3f);
            spotGo.layer = playerLayer;
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.93f, 0.82f);
            spot.range = 28f;
            spot.spotAngle = 52f;
            spot.innerSpotAngle = 22f;
            spot.intensity = 9f;
            spot.shadows = LightShadows.Soft;
            var lantern = andrei.AddComponent<Lantern>();
            lantern.Spot = spot;

            // Camera
            var cam = Camera.main;
            var tpc = cam.GetComponent<ThirdPersonCamera>() ?? cam.gameObject.AddComponent<ThirdPersonCamera>();
            tpc.Target = andrei.transform;
            tpc.CollisionMask = notPlayer;
            var fly = cam.GetComponent<FreeFlyCamera>() ?? cam.gameObject.AddComponent<FreeFlyCamera>();
            var sw = cam.GetComponent<CameraModeSwitch>() ?? cam.gameObject.AddComponent<CameraModeSwitch>();
            sw.PlayerCamera = tpc; sw.FlyCamera = fly; sw.Player = pc;
            fly.enabled = false;
            pc.CameraTransform = cam.transform;
            lantern.CameraTransform = cam.transform;
            inter.CameraTransform = cam.transform;
            cam.transform.position = andrei.transform.position + andrei.transform.rotation * new Vector3(0.35f, 2.1f, -3.6f);
            cam.transform.rotation = andrei.transform.rotation * Quaternion.Euler(12f, 0, 0);
            cam.nearClipPlane = 0.1f;

            SetupInteractables();
            Debug.Log("[Furtuna] Andrei e in scena.");
        }

        static void SetupInteractables()
        {
            // Usile
            foreach (var path in new[] { "/Constructii/Cabana/Usa", "/Constructii/Coliba Ilincai/Usa" })
            {
                var hinge = GameObject.Find(path);
                if (hinge == null) continue;
                var door = hinge.GetComponent<Door>() ?? hinge.AddComponent<Door>();
                door.OpenAngle = -100f;
            }

            // Vatra cabanei: aici se aprinde focul de la final
            var cabin = GameObject.Find("/Constructii/Cabana");
            var fire = cabin.transform.Find("Foc_Vatra");
            var oldSpot = cabin.transform.Find("Vatra_Interactiune");
            if (oldSpot != null) Object.DestroyImmediate(oldSpot.gameObject);
            var spot = new GameObject("Vatra_Interactiune");
            spot.transform.SetParent(cabin.transform, false);
            spot.transform.localPosition = new Vector3(2.35f, 0.55f, 1.25f);
            var box = spot.AddComponent<BoxCollider>();
            box.size = new Vector3(1.3f, 0.5f, 1.5f);
            var lighter = spot.AddComponent<FireLighter>();
            lighter.Fire = fire != null ? fire.gameObject : null;
            lighter.RequiredItem = ""; // va deveni "lemne de foc" cand adaugam misiunea
        }
    }
}
