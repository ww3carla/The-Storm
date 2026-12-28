using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Morfism lemn -> carbune. Amount: 0 = lemn proaspat, 0.5 = jar (rosu-portocaliu), 1 = carbune negru, mai mic.
    /// Schimba culoarea si emisia materialelor (copii ale lor, ca sa nu se strice originalele) si micsoreaza bucatile.
    /// </summary>
    public class Charring : MonoBehaviour
    {
        [Range(0, 1)] public float Amount;
        public Color CharColor = new Color(0.05f, 0.045f, 0.04f);
        public Color EmberColor = new Color(0.9f, 0.22f, 0.04f);
        public float EmberIntensity = 1.1f;
        [Tooltip("Cat de mic ajunge lemnul cand e carbune (fata de marimea initiala)")]
        public float CharScale = 0.7f;

        Renderer[] _renderers;
        Material[][] _mats;
        Color[][] _base;
        Transform[] _parts;
        Vector3[] _scale;
        float _applied = -1f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake() => Init();

        void Init()
        {
            if (_renderers != null) return;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _mats = new Material[_renderers.Length][];
            _base = new Color[_renderers.Length][];
            _parts = new Transform[_renderers.Length];
            _scale = new Vector3[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                _mats[i] = r.materials; // copii proprii
                _base[i] = new Color[_mats[i].Length];
                for (int k = 0; k < _mats[i].Length; k++)
                {
                    var m = _mats[i][k];
                    _base[i][k] = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
                    if (m.HasProperty(EmissionId)) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                }
                _parts[i] = r.transform;
                _scale[i] = r.transform.localScale;
            }
        }

        void Update()
        {
            if (!Mathf.Approximately(_applied, Amount)) Apply();
        }

        public void Apply()
        {
            Init();
            _applied = Amount;
            float t = Mathf.Clamp01(Amount);
            // jarul creste pana la jumatate, apoi se stinge in carbune
            float ember = Mathf.Sin(Mathf.Clamp01(t / 0.85f) * Mathf.PI);
            float dark = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.4f));
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                for (int k = 0; k < _mats[i].Length; k++)
                {
                    var m = _mats[i][k];
                    Color c = Color.Lerp(_base[i][k], CharColor, dark);
                    if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
                    else if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
                    if (m.HasProperty(EmissionId)) m.SetColor(EmissionId, EmberColor * (ember * EmberIntensity));
                }
                if (_parts[i] != transform)
                    _parts[i].localScale = _scale[i] * Mathf.Lerp(1f, CharScale, t);
            }
            if (_parts.Length > 0 && System.Array.IndexOf(_parts, transform) >= 0)
                transform.localScale = _scale[System.Array.IndexOf(_parts, transform)] * Mathf.Lerp(1f, CharScale, t);
        }

        void OnDestroy()
        {
            if (_mats == null) return;
            foreach (var arr in _mats) if (arr != null) foreach (var m in arr) if (m != null) Destroy(m);
        }
    }
}
