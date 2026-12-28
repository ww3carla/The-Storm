using System.Collections.Generic;
using Furtuna.Atmosfera;
using Furtuna.Inamici;
using Furtuna.Joc;
using UnityEngine;

namespace Furtuna.UI
{
    /// <summary>
    /// Panoul de morfisme (tasta M): alegi o transformare din joc si o controlezi tu.
    /// Personajul apare ca o copie in fata lui Andrei; cursorul "Transformare" o deruleaza (0-100%),
    /// butoanele o pornesc inainte / inapoi, iar "Viteza" regleaza cat de repede se face.
    /// Cat e deschis, jocul sta pe pauza (copiile se animeaza in timp real).
    /// </summary>
    public class MorphPanel : MonoBehaviour
    {
        [Tooltip("Cate secunde dureaza o transformare completa la viteza 1x")]
        public float BaseSeconds = 4f;
        public float ShowDistance = 4.5f;

        public bool IsOpen { get; private set; }

        enum Kind { Ilinca, Iele, Mihai, Pricolici, Lemn, Lup, Ud }
        static readonly string[] Names =
        {
            "Baba Ilinca -> vrajitoare",
            "Iele -> siluete de ceata",
            "Fantoma lui Mihai (dizolvare)",
            "Pricoliciul -> cenusa",
            "Lemn -> jar -> carbune",
            "Ochii lupului se aprind",
            "Suprafete ude (toata scena)",
        };
        static readonly string[] Hints =
        {
            "Batrana se intuneca si dispare in fum, din care iese vrajitoarea.",
            "Ielele trec din alb-albastrui in siluete negre cu contur rosu (shaderul Ghost).",
            "Shader de dizolvare: fantoma se destrama in ceata si reapare.",
            "Lupul se innegreste si se prabuseste in cenusa (particule).",
            "Lemnul se face jar (emisie), apoi carbune negru si mai mic.",
            "Ochii lupului se aprind rosu, ca atunci cand te vede.",
            "Pietrele, lemnul si pamantul devin inchise si lucioase. Uita-te in jur.",
        };

        Kind _kind;
        float _t, _dir, _speed = 1f;
        bool _prevVisible; CursorLockMode _prevLock; float _prevTimeScale = 1f;

        // Copiile din fata lui Andrei
        Transform _root;
        GameObject _a, _b;
        ParticleSystem _fx;
        Light _glow;
        Renderer[] _ra, _rb;
        Vector3 _scaleA, _scaleB;
        Charring _wood;
        MaterialPropertyBlock _blockField;
        MaterialPropertyBlock _block => _blockField ?? (_blockField = new MaterialPropertyBlock());
        Dictionary<Renderer, Color[]> _baseColorsField;
        Dictionary<Renderer, Color[]> _baseColors => _baseColorsField ?? (_baseColorsField = new Dictionary<Renderer, Color[]>());
        Weather _weather;
        GameObject _player;

        GUIStyle _title, _text, _small, _btn, _btnOn;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int RimId = Shader.PropertyToID("_RimColor");
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        void Start()
        {
            _player = GameObject.FindWithTag("Player");
            _weather = FindAnyObjectByType<Weather>();
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame) SetOpen(!IsOpen);
                else if (IsOpen && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
            }
#endif
            if (!IsOpen) return;
            if (_dir != 0f)
            {
                _t = Mathf.Clamp01(_t + _dir * Time.unscaledDeltaTime * _speed / Mathf.Max(0.1f, BaseSeconds));
                if (_t <= 0f || _t >= 1f) _dir = 0f;
            }
            Apply();
        }

        public void SetOpen(bool open)
        {
            if (open == IsOpen) return;
            if (open && Story.I != null && Story.I.IsGameOver) return;
            IsOpen = open;
            Ui.MenuOpen = open;
            if (open)
            {
                var help = FindAnyObjectByType<ControlsHelp>();
                if (help != null && help.IsOpen) help.SetOpen(false);
                Ui.MenuOpen = true;
                _prevLock = Cursor.lockState; _prevVisible = Cursor.visible;
                _prevTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                Select(_kind);
            }
            else
            {
                Clear();
                Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
                Cursor.lockState = _prevLock; Cursor.visible = _prevVisible;
            }
        }

        void OnDisable() { if (IsOpen) SetOpen(false); }

        // ---------------------------------------------------------------- copiile

        void Select(Kind k)
        {
            Clear();
            _kind = k; _t = 0f; _dir = 0f;
            if (_player == null) _player = GameObject.FindWithTag("Player");
            if (_player == null) return;

            // Locul: in fata lui Andrei, pe directia camerei, pe pamant
            var cam = Camera.main != null ? Camera.main.transform : _player.transform;
            Vector3 fwd = cam.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = _player.transform.forward;
            fwd.Normalize();
            Vector3 pos = _player.transform.position + fwd * ShowDistance;
            if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out var hit, 15f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                pos = hit.point;
            _root = new GameObject("Morfism_Demo").transform;
            _root.SetPositionAndRotation(pos, Quaternion.LookRotation(-fwd));

            switch (k)
            {
                case Kind.Ilinca:
                {
                    var rit = FindAnyObjectByType<RitualSequence>(FindObjectsInactive.Include);
                    if (rit == null) break;
                    _a = Copy(rit.IlincaModel);
                    _b = Copy(rit.WitchModel);
                    _fx = CopyFx(rit.Smoke);
                    break;
                }
                case Kind.Iele:
                {
                    var g = FindAnyObjectByType<IeleGuard>(FindObjectsInactive.Include);
                    var r = g != null && g.IeleRenderers != null && g.IeleRenderers.Length > 0 ? g.IeleRenderers[0] : null;
                    if (r == null) break;
                    var an = r.GetComponentInParent<Animator>(true);
                    _a = Copy(an != null ? an.gameObject : r.gameObject);
                    break;
                }
                case Kind.Mihai:
                {
                    GameObject src = null;
                    foreach (var d in FindObjectsByType<Dissolve>(FindObjectsInactive.Include))
                        if (src == null || d.name.Contains("Mihai")) src = d.gameObject;
                    _a = Copy(src);
                    break;
                }
                case Kind.Pricolici:
                {
                    var p = FindAnyObjectByType<PricoliciAI>(FindObjectsInactive.Include);
                    if (p == null) break;
                    _a = Copy(p.gameObject);
                    _fx = CopyFx(p.Ash);
                    break;
                }
                case Kind.Lup:
                {
                    var w = FindAnyObjectByType<WolfAI>(FindObjectsInactive.Include);
                    if (w == null) break;
                    string eyePath = w.EyeGlow != null ? RelPath(w.transform, w.EyeGlow.transform) : null;
                    var eyeMeshPaths = new List<string>();
                    if (w.EyeMeshes != null) foreach (var m in w.EyeMeshes) if (m != null) eyeMeshPaths.Add(RelPath(w.transform, m.transform));
                    _a = Copy(w.gameObject);
                    if (_a != null && eyePath != null)
                    {
                        var e = _a.transform.Find(eyePath);
                        _glow = e != null ? e.GetComponent<Light>() : null;
                        if (_glow != null) { _glow.enabled = true; _glow.range = Mathf.Max(_glow.range, 1.5f); }
                        var eyes = new List<Renderer>();
                        foreach (var p in eyeMeshPaths) { var t = _a.transform.Find(p); if (t != null && t.GetComponent<Renderer>() != null) eyes.Add(t.GetComponent<Renderer>()); }
                        _rb = eyes.ToArray();
                    }
                    break;
                }
                case Kind.Lemn:
                    _a = BuildWoodPile();
                    _wood = _a.AddComponent<Charring>();
                    _glow = new GameObject("Jar").AddComponent<Light>();
                    _glow.transform.SetParent(_a.transform, false);
                    _glow.transform.localPosition = Vector3.up * 0.35f;
                    _glow.type = LightType.Point; _glow.range = 3f; _glow.color = new Color(1f, 0.45f, 0.15f);
                    _glow.shadows = LightShadows.None;
                    break;
                case Kind.Ud:
                    break;
            }

            if (_a != null) { _ra = _a.GetComponentsInChildren<Renderer>(true); _scaleA = _a.transform.localScale; }
            if (_b != null) { if (_kind != Kind.Lup) _rb = _b.GetComponentsInChildren<Renderer>(true); _scaleB = _b.transform.localScale; }
            if (_kind == Kind.Ilinca && _b != null) _rb = _b.GetComponentsInChildren<Renderer>(true);
            if (_kind == Kind.Lup && _a != null)
            {
                // ochii nu se coloreaza ca restul corpului
                var all = new List<Renderer>(_ra);
                if (_rb != null) foreach (var e in _rb) all.Remove(e);
                _ra = all.ToArray();
            }
            Apply();
        }

        GameObject Copy(GameObject src)
        {
            if (src == null) return null;
            // Copia se face sub un parinte inactiv, ca scripturile ei sa nu porneasca deloc
            var holder = new GameObject("_copie");
            holder.SetActive(false);
            var c = Instantiate(src, holder.transform);
            c.SetActive(true);
            for (int pass = 0; pass < 3; pass++)
            {
                var mbs = c.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = mbs.Length - 1; i >= 0; i--) if (mbs[i] != null) DestroyImmediate(mbs[i]);
            }
            foreach (var a in c.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) DestroyImmediate(a);
            foreach (var a in c.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true)) DestroyImmediate(a);
            foreach (var a in c.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(a);
            foreach (var a in c.GetComponentsInChildren<Collider>(true)) DestroyImmediate(a);
            foreach (var a in c.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
            foreach (var l in c.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var an in c.GetComponentsInChildren<Animator>(true)) an.updateMode = AnimatorUpdateMode.UnscaledTime;
            foreach (var ps in c.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.useUnscaledTime = true; }
            c.transform.SetParent(_root, false);
            c.transform.localPosition = Vector3.zero;
            c.transform.localRotation = Quaternion.identity;
            Destroy(holder);
            return c;
        }

        ParticleSystem CopyFx(ParticleSystem src)
        {
            if (src == null) return null;
            var go = Copy(src.gameObject);
            if (go == null) return null;
            go.transform.localPosition = Vector3.up * 1f;
            var ps = go.GetComponent<ParticleSystem>();
            var m = ps.main; m.loop = true; m.useUnscaledTime = true; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.enabled = true; e.rateOverTime = 0f;
            ps.Play(true);
            return ps;
        }

        GameObject BuildWoodPile()
        {
            var pile = new GameObject("Lemne");
            pile.transform.SetParent(_root, false);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = shader != null ? new Material(shader) : null;
            if (mat != null) { mat.SetColor(BaseColorId, new Color(0.45f, 0.3f, 0.18f)); mat.SetFloat("_Smoothness", 0.15f); }
            for (int i = 0; i < 5; i++)
            {
                var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                DestroyImmediate(log.GetComponent<Collider>());
                log.name = "Lemn_" + i;
                log.transform.SetParent(pile.transform, false);
                float ang = i * 72f;
                log.transform.localRotation = Quaternion.Euler(0f, ang, 72f);
                log.transform.localPosition = Quaternion.Euler(0f, ang, 0f) * new Vector3(0.18f, 0.2f, 0f);
                log.transform.localScale = new Vector3(0.12f, 0.35f, 0.12f);
                if (mat != null) log.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return pile;
        }

        static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }

        void Clear()
        {
            if (_weather != null) _weather.WetnessOverride = -1f;
            if (_root != null)
            {
                if (_wood != null)
                    foreach (var r in _wood.GetComponentsInChildren<Renderer>(true))
                        if (r.sharedMaterial != null) Destroy(r.sharedMaterial);
                Destroy(_root.gameObject);
            }
            _root = null; _a = _b = null; _fx = null; _glow = null; _ra = _rb = null; _wood = null;
            _baseColors?.Clear();
        }

        // ---------------------------------------------------------------- morfismele

        static float Seg(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a) / (b - a)));

        void Apply()
        {
            float t = _t;
            switch (_kind)
            {
                case Kind.Ilinca:
                {
                    // batrana se intuneca si se strange in fum; vrajitoarea creste din fum
                    Tint(_ra, Color.Lerp(Color.white, new Color(0.08f, 0.06f, 0.07f), Seg(t, 0f, 0.45f)));
                    if (_a != null) { _a.SetActive(t < 0.5f); _a.transform.localScale = _scaleA * Mathf.Lerp(1f, 0.25f, Seg(t, 0.25f, 0.5f)); }
                    if (_b != null)
                    {
                        _b.SetActive(t >= 0.5f);
                        _b.transform.localScale = _scaleB * Mathf.Lerp(0.25f, 1f, Seg(t, 0.5f, 0.8f));
                        Tint(_rb, Color.Lerp(new Color(0.08f, 0.06f, 0.07f), Color.white, Seg(t, 0.55f, 0.9f)));
                    }
                    Emit(Bell(t, 0.5f, 0.25f) * 80f);
                    break;
                }
                case Kind.Iele:
                {
                    Color body = Color.Lerp(new Color(0.9f, 0.95f, 1f, 0.32f), new Color(0.08f, 0.05f, 0.06f, 0.75f), t);
                    Color rim = Color.Lerp(new Color(0.85f, 0.92f, 1f), new Color(1f, 0.15f, 0.1f), t);
                    if (_ra != null)
                        foreach (var r in _ra)
                        {
                            if (r == null) continue;
                            r.GetPropertyBlock(_block);
                            _block.SetColor(ColorId, body);
                            _block.SetColor(RimId, rim);
                            r.SetPropertyBlock(_block);
                        }
                    break;
                }
                case Kind.Mihai:
                    if (_ra != null)
                        foreach (var r in _ra)
                        {
                            if (r == null) continue;
                            r.GetPropertyBlock(_block);
                            _block.SetFloat(DissolveId, t);
                            r.SetPropertyBlock(_block);
                        }
                    break;
                case Kind.Pricolici:
                    Tint(_ra, Color.Lerp(Color.white, new Color(0.22f, 0.21f, 0.2f), Seg(t, 0f, 0.5f)));
                    if (_a != null)
                    {
                        float s = Mathf.Lerp(1f, 0.02f, Seg(t, 0.45f, 1f));
                        _a.transform.localScale = new Vector3(_scaleA.x * Mathf.Lerp(1f, 1.3f, Seg(t, 0.45f, 1f)), _scaleA.y * s, _scaleA.z * Mathf.Lerp(1f, 1.3f, Seg(t, 0.45f, 1f)));
                        _a.SetActive(t < 0.99f);
                    }
                    Emit(Bell(t, 0.7f, 0.3f) * 120f);
                    break;
                case Kind.Lemn:
                    if (_wood != null) _wood.Amount = t;
                    if (_glow != null) { float ember = Mathf.Sin(Mathf.Clamp01(t / 0.85f) * Mathf.PI); _glow.intensity = 2.5f * ember; _glow.enabled = ember > 0.01f; }
                    break;
                case Kind.Lup:
                    if (_glow != null) { _glow.enabled = t > 0.02f; _glow.intensity = 1.5f * t; }
                    if (_rb != null) foreach (var r in _rb) if (r != null) r.enabled = t > 0.15f;
                    break;
                case Kind.Ud:
                    if (_weather != null) _weather.WetnessOverride = t;
                    break;
            }
        }

        static float Bell(float t, float center, float width) => Mathf.Clamp01(1f - Mathf.Abs(t - center) / width);

        void Emit(float rate)
        {
            if (_fx == null) return;
            var e = _fx.emission; e.rateOverTime = rate;
        }

        /// <summary>Inmulteste culoarea de baza a materialelor (fara sa le strice) cu tint.</summary>
        void Tint(Renderer[] rs, Color tint)
        {
            if (rs == null) return;
            foreach (var r in rs)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (!_baseColors.TryGetValue(r, out var baseCols))
                {
                    baseCols = new Color[mats.Length];
                    for (int i = 0; i < mats.Length; i++)
                        baseCols[i] = mats[i] != null && mats[i].HasProperty(BaseColorId) ? mats[i].GetColor(BaseColorId)
                            : mats[i] != null && mats[i].HasProperty(ColorId) ? mats[i].GetColor(ColorId) : Color.white;
                    _baseColors[r] = baseCols;
                }
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    r.GetPropertyBlock(_block, i);
                    Color c = baseCols[i] * tint; c.a = baseCols[i].a;
                    if (mats[i].HasProperty(BaseColorId)) _block.SetColor(BaseColorId, c);
                    else if (mats[i].HasProperty(ColorId)) _block.SetColor(ColorId, c);
                    r.SetPropertyBlock(_block, i);
                }
            }
        }

        // ---------------------------------------------------------------- interfata

        void OnGUI()
        {
            if (!IsOpen) return;
            Ui.Begin();
            EnsureStyles();
            float w = 380f, x = 16f, y = 16f;
            float h = Mathf.Min(Ui.H - 32f, 560f);
            Box(new Rect(x, y, w, h), new Color(0.05f, 0.05f, 0.07f, 0.82f));
            float cx = x + 16f, cw = w - 32f, cy = y + 12f;
            GUI.Label(new Rect(cx, cy, cw, 30f), "Morfisme", _title); cy += 34f;
            GUI.Label(new Rect(cx, cy, cw, 20f), "Alege o transformare. Jocul sta pe pauza.", _small); cy += 26f;

            for (int i = 0; i < Names.Length; i++)
            {
                bool on = (int)_kind == i;
                if (GUI.Button(new Rect(cx, cy, cw, 28f), Names[i], on ? _btnOn : _btn)) Select((Kind)i);
                cy += 32f;
            }
            cy += 6f;
            GUI.Label(new Rect(cx, cy, cw, 40f), Hints[(int)_kind], _small); cy += 44f;
            if (_kind != Kind.Ud && _root != null && _a == null)
            { GUI.Label(new Rect(cx, cy - 4f, cw, 20f), "(obiectul nu a fost gasit in scena)", _small); }

            GUI.Label(new Rect(cx, cy, cw, 20f), $"Transformare: {Mathf.RoundToInt(_t * 100f)}%", _text); cy += 22f;
            float nt = GUI.HorizontalSlider(new Rect(cx, cy + 4f, cw, 16f), _t, 0f, 1f);
            if (!Mathf.Approximately(nt, _t)) { _t = nt; _dir = 0f; }
            cy += 26f;

            float bw = (cw - 16f) / 3f;
            if (GUI.Button(new Rect(cx, cy, bw, 28f), "<< Inapoi", _btn)) _dir = -1f;
            if (GUI.Button(new Rect(cx + bw + 8f, cy, bw, 28f), "Pauza", _btn)) _dir = 0f;
            if (GUI.Button(new Rect(cx + 2f * (bw + 8f), cy, bw, 28f), "Porneste >>", _btn)) { if (_t >= 1f) _t = 0f; _dir = 1f; }
            cy += 36f;

            GUI.Label(new Rect(cx, cy, cw, 20f), $"Viteza: {_speed:0.00}x", _text); cy += 22f;
            _speed = GUI.HorizontalSlider(new Rect(cx, cy + 4f, cw, 16f), _speed, 0.25f, 3f);
            cy += 28f;
            GUI.Label(new Rect(cx, cy, cw, 20f), "M sau Esc = inchide", _small);
        }

        void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            _title.normal.textColor = new Color(1f, 0.85f, 0.55f);
            _text = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            _text.normal.textColor = Color.white;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            _small.normal.textColor = new Color(0.85f, 0.85f, 0.9f);
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 13, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 6, 4, 4) };
            _btnOn = new GUIStyle(_btn) { fontStyle = FontStyle.Bold };
            _btnOn.normal.textColor = new Color(1f, 0.8f, 0.4f);
            _btnOn.hover.textColor = new Color(1f, 0.85f, 0.5f);
        }

        static void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
