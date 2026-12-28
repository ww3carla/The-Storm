using System.Collections.Generic;
using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Vremea: ploaie, ceata, vant, fulgere si suprafete ude.
    /// Tastele (demonstratie): R = porneste/opreste furtuna, F = ceata deasa, G = un fulger.
    /// Valorile urca lin catre tinta (Target), ca trecerile sa fie naturale.
    /// </summary>
    public class Weather : MonoBehaviour
    {
        [Header("Tinte (0-1)")]
        [Range(0, 1)] public float RainTarget = 0f;
        [Range(0, 1)] public float FogTarget = 0.15f;
        public float RainRampSeconds = 18f;
        public float FogRampSeconds = 10f;
        public float DryingSeconds = 40f;

        [Header("Referinte")]
        public ParticleSystem Rain;
        public ParticleSystem[] FogSystems;
        public WindZone Wind;
        public Light LightningLight;
        public Material[] WaterMaterials;
        public Transform[] WetRoots;
        public Terrain Terrain;

        [Header("Fulgere")]
        public bool AutoLightning = true;
        public Vector2 LightningInterval = new Vector2(7f, 20f);
        public AudioSource Thunder;

        public float Rain01 { get; private set; }
        public float FogAmount { get; private set; }
        public float Wetness { get; private set; }
        /// <summary>Intre 0 si 1: forteaza cat de ude sunt suprafetele (morfism controlat). Negativ = urmeaza ploaia.</summary>
        [System.NonSerialized] public float WetnessOverride = -1f;
        public float Flash { get; private set; }
        /// <summary>Cat de "furtunos" e cerul (urmeaza ploaia).</summary>
        public float Storm => Rain01;

        float _nextLightning = 10f;
        float _flashTime = -10f;
        float _rainMaxRate;
        float[] _fogMaxRates;
        float[] _fogMaxAlpha;

        struct MatState { public Material Mat; public Color Base; public float Smooth; }
        readonly List<MatState> _wetMats = new List<MatState>();
        readonly List<Vector4> _layerRemapMax = new List<Vector4>();
        readonly List<float> _layerSmooth = new List<float>();
        TerrainLayer[] _layers;
        readonly Dictionary<Material, (float rain, float wave)> _waterOrig = new Dictionary<Material, (float, float)>();

        void Start()
        {
            if (Rain != null) _rainMaxRate = Rain.emission.rateOverTimeMultiplier;
            if (FogSystems != null)
            {
                _fogMaxRates = new float[FogSystems.Length];
                _fogMaxAlpha = new float[FogSystems.Length];
                for (int i = 0; i < FogSystems.Length; i++)
                {
                    _fogMaxRates[i] = FogSystems[i].emission.rateOverTimeMultiplier;
                    _fogMaxAlpha[i] = FogSystems[i].main.startColor.color.a;
                }
            }
            PrepareWetSurfaces();
            if (WaterMaterials != null)
                foreach (var m in WaterMaterials) if (m != null) _waterOrig[m] = (m.GetFloat("_RainIntensity"), m.GetFloat("_WaveStrength"));
            Rain01 = RainTarget;
            FogAmount = FogTarget;
            Wetness = RainTarget;
            Apply();
        }

        void PrepareWetSurfaces()
        {
            // Terenul: lucram pe o copie, ca asset-ul original sa ramana neatins
            if (Terrain != null)
            {
                var copy = Instantiate(Terrain.terrainData);
                var layers = copy.terrainLayers;
                for (int i = 0; i < layers.Length; i++) layers[i] = Instantiate(layers[i]);
                copy.terrainLayers = layers;
                Terrain.terrainData = copy;
                var col = Terrain.GetComponent<TerrainCollider>();
                if (col != null) col.terrainData = copy;
                _layers = layers;
                foreach (var l in _layers) { _layerRemapMax.Add(l.maskMapRemapMax); _layerSmooth.Add(l.smoothness); }
            }
            // Pietre, lemn, cladiri: retinem valorile originale si le refacem la iesire
            var seen = new HashSet<Material>();
            if (WetRoots == null) return;
            foreach (var root in WetRoots)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !seen.Add(m) || !m.HasProperty("_Smoothness") || !m.HasProperty("_BaseColor")) continue;
                        if (m.shader.name.Contains("Furtuna/Water")) continue;
                        if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) continue; // geamuri
                        _wetMats.Add(new MatState { Mat = m, Base = m.GetColor("_BaseColor"), Smooth = m.GetFloat("_Smoothness") });
                    }
                }
            }
        }

        void OnDisable() => Restore();
        void OnApplicationQuit() => Restore();

        void Restore()
        {
            foreach (var s in _wetMats) { if (s.Mat == null) continue; s.Mat.SetColor("_BaseColor", s.Base); s.Mat.SetFloat("_Smoothness", s.Smooth); }
            foreach (var kv in _waterOrig) { if (kv.Key == null) continue; kv.Key.SetFloat("_RainIntensity", kv.Value.rain); kv.Key.SetFloat("_WaveStrength", kv.Value.wave); }
        }

        void Update()
        {
            HandleKeys();
            float dt = Time.deltaTime;
            Rain01 = Mathf.MoveTowards(Rain01, RainTarget, dt / Mathf.Max(RainRampSeconds, 0.01f));
            FogAmount = Mathf.MoveTowards(FogAmount, FogTarget, dt / Mathf.Max(FogRampSeconds, 0.01f));
            float wetSpeed = Rain01 > Wetness ? RainRampSeconds * 0.8f : DryingSeconds;
            Wetness = Mathf.MoveTowards(Wetness, Rain01, dt / Mathf.Max(wetSpeed, 0.01f));
            if (WetnessOverride >= 0f) Wetness = WetnessOverride; // panoul de morfisme controleaza udarea

            if (AutoLightning && Rain01 > 0.6f && Time.time > _nextLightning)
            {
                Strike();
                _nextLightning = Time.time + Random.Range(LightningInterval.x, LightningInterval.y);
            }
            UpdateFlash();
            Apply();
        }

        void HandleKeys()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame) RainTarget = RainTarget > 0.5f ? 0f : 1f;
            if (kb.fKey.wasPressedThisFrame) FogTarget = FogTarget > 0.5f ? 0.15f : 1f;
            if (kb.gKey.wasPressedThisFrame) Strike();
#endif
        }

        /// <summary>Un fulger: doua-trei sclipiri rapide, apoi tunetul cu intarziere.</summary>
        public void Strike()
        {
            _flashTime = Time.time;
            if (LightningLight != null)
                LightningLight.transform.rotation = Quaternion.Euler(Random.Range(35f, 70f), Random.Range(0f, 360f), 0f);
            if (Thunder != null) Thunder.PlayDelayed(Random.Range(0.6f, 2.5f));
        }

        void UpdateFlash()
        {
            float t = Time.time - _flashTime;
            // trei pulsuri: 0-0.08 s, 0.15-0.2 s, 0.3-0.45 s
            float f = 0f;
            if (t < 0.08f) f = 1f;
            else if (t > 0.15f && t < 0.2f) f = 0.6f;
            else if (t > 0.3f && t < 0.45f) f = Mathf.Lerp(0.9f, 0f, (t - 0.3f) / 0.15f);
            Flash = f;
            if (LightningLight != null)
            {
                LightningLight.enabled = f > 0.01f;
                LightningLight.intensity = f * 3.5f;
            }
        }

        void Apply()
        {
            if (Rain != null)
            {
                var em = Rain.emission;
                em.rateOverTimeMultiplier = _rainMaxRate * Rain01;
                if (Rain01 > 0.01f && !Rain.isPlaying) Rain.Play();
            }
            if (FogSystems != null)
                for (int i = 0; i < FogSystems.Length; i++)
                {
                    var fs = FogSystems[i];
                    if (fs == null) continue;
                    var em = fs.emission;
                    em.rateOverTimeMultiplier = _fogMaxRates[i] * Mathf.Lerp(0.25f, 1f, FogAmount);
                    var main = fs.main;
                    var c = main.startColor.color;
                    c.a = _fogMaxAlpha[i] * Mathf.Lerp(0.35f, 1f, FogAmount);
                    main.startColor = c;
                }
            if (Wind != null)
            {
                Wind.windMain = Mathf.Lerp(0.35f, 1.4f, Rain01);
                Wind.windTurbulence = Mathf.Lerp(0.25f, 1.1f, Rain01);
                Wind.windPulseMagnitude = Mathf.Lerp(0.4f, 1.2f, Rain01);
            }
            foreach (var kv in _waterOrig)
            {
                if (kv.Key == null) continue;
                kv.Key.SetFloat("_RainIntensity", Rain01);
                kv.Key.SetFloat("_WaveStrength", kv.Value.wave * Mathf.Lerp(1f, 2.2f, Rain01));
            }
            ApplyWetness();
        }

        void ApplyWetness()
        {
            float w = Wetness;
            // Suprafetele ude sunt mai inchise la culoare si mai lucioase
            foreach (var s in _wetMats)
            {
                if (s.Mat == null) continue;
                s.Mat.SetColor("_BaseColor", Color.Lerp(s.Base, s.Base * 0.62f, w));
                s.Mat.SetFloat("_Smoothness", Mathf.Lerp(s.Smooth, Mathf.Max(s.Smooth, 0.72f), w));
            }
            if (_layers != null)
                for (int i = 0; i < _layers.Length; i++)
                {
                    var l = _layers[i];
                    var rm = _layerRemapMax[i];
                    l.maskMapRemapMax = new Vector4(rm.x, rm.y, rm.z, Mathf.Lerp(rm.w, 0.8f, w));
                    l.smoothness = Mathf.Lerp(_layerSmooth[i], 0.7f, w);
                    float d = Mathf.Lerp(1f, 0.65f, w);
                    l.diffuseRemapMax = new Vector4(d, d, d, 1f);
                }
        }
    }
}
