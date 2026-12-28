using UnityEngine;
using UnityEngine.Rendering;
using Furtuna.World;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Ceasul jocului: de la apus (21:40) la miezul noptii.
    /// Misca soarele si luna, schimba cerul, lumina ambientala, ceata si reflexiile.
    /// Tastele + / - schimba viteza timpului, T sare 15 minute inainte.
    /// </summary>
    [ExecuteAlways]
    public class TimeOfDay : MonoBehaviour
    {
        [Header("Timp")]
        [Range(20f, 24.5f)] public float Hour = 21.67f;
        [Tooltip("Minute de joc pe secunda reala, la viteza x1")]
        public float MinutesPerSecond = 0.25f;
        [Tooltip("Multiplicatorul de viteza (tastele + si -)")]
        public float Speed = 1f;
        public bool RunInEditMode = false;
        public bool ShowClock = true;

        [Header("Referinte")]
        public Light Sun;
        public Material Skybox;
        public SkyReflection WaterReflection;
        public Weather Weather;
        public Cubemap DuskCube, NightCube, StormCube;

        [Header("Soare si luna")]
        public float SunAzimuth = 220.7f;
        public Vector2 MoonAngles = new Vector2(38f, 140f);
        public float SunIntensity = 1.6f;
        public float MoonIntensity = 0.4f;
        [Tooltip("Cat de luminos e cerul noaptea (expunerea HDRI-ului de noapte)")]
        public float NightSkyExposure = 0.85f;
        public Color SunColorLow = new Color(1f, 0.5f, 0.28f);
        public Color SunColorHigh = new Color(1f, 0.72f, 0.48f);
        public Color MoonColor = new Color(0.62f, 0.72f, 0.95f);

        [Header("Ambient (cer / orizont / pamant)")]
        public Color DuskSky = new Color(0.58f, 0.55f, 0.6f), DuskEquator = new Color(0.5f, 0.42f, 0.36f), DuskGround = new Color(0.18f, 0.15f, 0.12f);
        public Color NightSky = new Color(0.13f, 0.16f, 0.26f), NightEquator = new Color(0.09f, 0.11f, 0.16f), NightGround = new Color(0.04f, 0.045f, 0.055f);

        [Header("Ceata")]
        public Color DuskFog = new Color(0.66f, 0.62f, 0.62f);
        public Color NightFog = new Color(0.075f, 0.09f, 0.13f);
        public Color StormFog = new Color(0.32f, 0.34f, 0.37f);
        public float DuskFogDensity = 0.0022f, NightFogDensity = 0.005f;

        /// <summary>0 = zi/apus, 1 = noapte deplina.</summary>
        public float Night { get; private set; }
        public float SunElevation { get; private set; }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        void Update()
        {
            if (Application.isPlaying)
            {
                HandleKeys();
                Hour += Time.deltaTime * MinutesPerSecond * Speed / 60f;
                if (Hour > 24.5f) Hour = 24.5f;
            }
            else if (!RunInEditMode) { Apply(); return; }
            Apply();
        }

        void HandleKeys()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) Speed = Mathf.Min(Speed * 2f, 64f);
            if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) Speed = Mathf.Max(Speed / 2f, 0.125f);
            if (kb.tKey.wasPressedThisFrame) Hour = Mathf.Min(Hour + 0.25f, 24.5f);
#endif
        }

        public void Apply()
        {
            float storm = Weather != null ? Weather.Storm : 0f;
            float flash = Weather != null ? Weather.Flash : 0f;

            // Soarele coboara ~12 grade pe ora; apune la 22:10
            SunElevation = 6f - (Hour - 21.667f) * 12f;
            Night = Smooth(-1f, -9f, SunElevation);

            float sunI = SunIntensity * Smooth(-2f, 6f, SunElevation);
            float moonI = MoonIntensity * Night;
            if (Sun != null)
            {
                bool useSun = sunI >= moonI;
                Sun.transform.rotation = useSun
                    ? Quaternion.Euler(Mathf.Max(SunElevation, 1.5f), SunAzimuth, 0f)
                    : Quaternion.Euler(MoonAngles.x, MoonAngles.y, 0f);
                Sun.color = useSun ? Color.Lerp(SunColorLow, SunColorHigh, Smooth(0f, 6f, SunElevation)) : MoonColor;
                Sun.intensity = Mathf.Max(sunI, moonI) * (1f - 0.65f * storm);
                Sun.shadowStrength = Mathf.Lerp(1f, 0.6f, storm);
            }

            if (Skybox != null)
            {
                if (RenderSettings.skybox != Skybox) RenderSettings.skybox = Skybox;
                Skybox.SetFloat("_NightBlend", Night);
                Skybox.SetFloat("_StormBlend", storm * 0.9f);
                Skybox.SetFloat("_ExpDusk", Mathf.Lerp(1f, 0.3f, Smooth(3f, -5f, SunElevation)));
                Skybox.SetFloat("_ExpNight", NightSkyExposure);
                Skybox.SetFloat("_ExpStorm", Mathf.Lerp(0.42f, 0.05f, Night));
                Skybox.SetFloat("_Flash", flash);
            }

            // Lumina ambientala (trei culori), intunecata de furtuna, luminata de fulger
            float stormDark = 1f - 0.45f * storm;
            Color grey(Color c) { float g = c.grayscale; return Color.Lerp(c, new Color(g, g, g), storm * 0.6f); }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = grey(Color.Lerp(DuskSky, NightSky, Night)) * stormDark + new Color(0.6f, 0.65f, 0.8f) * flash;
            RenderSettings.ambientEquatorColor = grey(Color.Lerp(DuskEquator, NightEquator, Night)) * stormDark + new Color(0.4f, 0.45f, 0.55f) * flash;
            RenderSettings.ambientGroundColor = grey(Color.Lerp(DuskGround, NightGround, Night)) * stormDark;

            // Ceata
            float fogBoost = Weather != null ? Weather.FogAmount : 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Color fogCol = Color.Lerp(DuskFog, NightFog, Night);
            fogCol = Color.Lerp(fogCol, StormFog * Mathf.Lerp(1f, 0.18f, Night), storm * 0.8f);
            RenderSettings.fogColor = fogCol + new Color(0.3f, 0.32f, 0.38f) * flash;
            RenderSettings.fogDensity = Mathf.Lerp(DuskFogDensity, NightFogDensity, Night) * (1f + 3f * fogBoost) + 0.007f * storm;

            // Reflexii
            Cubemap refl = storm > 0.5f ? StormCube : (Night > 0.5f ? NightCube : DuskCube);
            if (refl != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = refl;
            }
            RenderSettings.reflectionIntensity = Mathf.Lerp(1f, 0.4f, Night) * (1f - 0.4f * storm);
            if (WaterReflection != null)
            {
                if (refl != null) WaterReflection.Sky = refl;
                float skyExp = storm > 0.5f ? Mathf.Lerp(0.42f, 0.05f, Night) : (Night > 0.5f ? 0.28f : 1f);
                WaterReflection.Intensity = skyExp * (1f + 2f * flash);
            }
        }

        GUIStyle _style;
        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (!ShowClock || !Application.isPlaying) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            float h = Mathf.Repeat(Hour, 24f);
            int hh = Mathf.FloorToInt(h), mm = Mathf.FloorToInt((h - hh) * 60f);
            string text = $"{hh:00}:{mm:00}   viteza timp x{Speed:0.###}";
            var r = new Rect(Furtuna.UI.Ui.W - 412, 9, 400, 30);
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, _style);
            _style.normal.textColor = new Color(1f, 0.92f, 0.75f);
            GUI.Label(r, text, _style);
        }
    }
}
