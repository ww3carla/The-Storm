using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Toate sunetele jocului intr-un singur loc.
    /// - Fundal (2D, in bucla): ploaie si vant (dupa Weather), greieri (mai incet cand ploua), bataile inimii cand esti urmarit.
    /// - Pasii jucatorului: frunze / noroi (cand e ud) / lemn (in case).
    /// - Iele: vaiete din poiana cand te apropii. Lupi: urlete departe, din cand in cand.
    /// - Efecte scurte in spatiu 3D: Sunete.Play(clip, pozitie) — folosit de usi, obiecte, foc, ritual.
    /// Sunetele sunt CC0 de pe OpenGameArt.org (vezi Assets/Furtuna/Audio/CITESTE.txt).
    /// </summary>
    public class Sunete : MonoBehaviour
    {
        public static Sunete I { get; private set; }

        [Range(0, 1)] public float Volum = 1f;

        [Header("Fundal")]
        public AudioClip Ploaie;
        public AudioClip Vant;
        public AudioClip Greieri;
        public AudioClip Inima;

        [Header("Pasi")]
        public AudioClip[] PasiPadure;
        public AudioClip[] PasiUd;
        public AudioClip[] PasiLemn;
        public float PasMers = 1.15f, PasAlergat = 1.7f;

        [Header("Efecte")]
        public AudioClip[] UsaDeschide;
        public AudioClip[] UsaInchide;
        public AudioClip Ridica, RidicaLemn, Cheie;
        public AudioClip AprindeFoc, Vraja, Monstru;
        public AudioClip[] IeleVaiete;
        public AudioClip[] UrleteDeparte;

        AudioSource _rain, _wind, _crickets, _heart, _steps;
        Weather _weather;
        Transform _player;
        Furtuna.Player.PlayerController _pc;
        BoxCollider[] _shelters;
        Furtuna.Inamici.WolfAI[] _wolves;
        Furtuna.Joc.PricoliciAI _pricolici;
        Furtuna.Joc.IeleGuard _iele;
        Vector3 _lastPos;
        float _stepDist, _nextMoan, _nextHowl;

        void Awake()
        {
            I = this;
            _rain = Loop(Ploaie);
            _wind = Loop(Vant);
            _crickets = Loop(Greieri);
            _heart = Loop(Inima);
            _steps = gameObject.AddComponent<AudioSource>();
            _steps.playOnAwake = false;
            _steps.spatialBlend = 0f;
        }

        void Start()
        {
            _weather = FindAnyObjectByType<Weather>();
            var p = GameObject.FindWithTag("Player");
            if (p != null) { _player = p.transform; _pc = p.GetComponent<Furtuna.Player.PlayerController>(); _lastPos = _player.position; }
            var sh = FindObjectsByType<RainShelter>(FindObjectsInactive.Include);
            _shelters = new BoxCollider[sh.Length];
            for (int i = 0; i < sh.Length; i++) _shelters[i] = sh[i].GetComponent<BoxCollider>();
            _wolves = FindObjectsByType<Furtuna.Inamici.WolfAI>(FindObjectsInactive.Include);
            _pricolici = FindAnyObjectByType<Furtuna.Joc.PricoliciAI>(FindObjectsInactive.Include);
            _iele = FindAnyObjectByType<Furtuna.Joc.IeleGuard>(FindObjectsInactive.Include);
            _nextMoan = Time.time + 5f;
            _nextHowl = Time.time + Random.Range(25f, 50f);
        }

        AudioSource Loop(AudioClip c)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c; s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
            if (c != null) { s.time = Random.Range(0f, c.length * 0.9f); s.Play(); }
            return s;
        }

        bool Inside()
        {
            if (_player == null || _shelters == null) return false;
            foreach (var b in _shelters)
                if (b != null && b.bounds.Contains(_player.position + Vector3.up * 0.5f)) return true;
            return false;
        }

        bool InDanger()
        {
            if (_player == null) return false;
            if (_pricolici != null && _pricolici.isActiveAndEnabled && Vector3.Distance(_pricolici.transform.position, _player.position) < 30f) return true;
            if (_wolves != null)
                foreach (var w in _wolves)
                    if (w != null && w.isActiveAndEnabled && w.Current == Furtuna.Inamici.WolfAI.State.Chase) return true;
            return false;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool inside = Inside();
            float rain = _weather != null ? _weather.Rain01 : 0f;
            float wet = _weather != null ? _weather.Wetness : 0f;
            Fade(_rain, rain * 0.75f * (inside ? 0.4f : 1f), dt);
            Fade(_wind, Mathf.Lerp(0.12f, 0.5f, rain) * (inside ? 0.3f : 1f), dt);
            Fade(_crickets, 0.35f * (1f - rain * 0.85f) * (inside ? 0.35f : 1f), dt);
            Fade(_heart, InDanger() ? 0.7f : 0f, dt);

            Steps(inside, wet);
            if (Time.timeScale > 0f) { IeleMoans(); FarHowls(); }
        }

        void Fade(AudioSource s, float target, float dt)
        {
            if (s == null || s.clip == null) return;
            s.volume = Mathf.MoveTowards(s.volume, target * Volum, dt * 0.5f);
        }

        void Steps(bool inside, float wet)
        {
            if (_player == null || _pc == null) return;
            Vector3 d = _player.position - _lastPos; d.y = 0f;
            _lastPos = _player.position;
            if (!_pc.IsGrounded || d.magnitude > 3f) { _stepDist = 0f; return; }
            _stepDist += d.magnitude;
            float stride = _pc.IsRunning ? PasAlergat : PasMers;
            if (_stepDist < stride) return;
            _stepDist = 0f;
            var set = inside ? PasiLemn : (wet > 0.5f && PasiUd != null && PasiUd.Length > 0 ? PasiUd : PasiPadure);
            var c = Pick(set);
            if (c == null) return;
            _steps.pitch = Random.Range(0.9f, 1.1f);
            _steps.PlayOneShot(c, (_pc.IsRunning ? 0.55f : 0.4f) * Volum);
        }

        void IeleMoans()
        {
            if (_iele == null || _player == null || Time.time < _nextMoan) return;
            _nextMoan = Time.time + Random.Range(6f, 14f);
            if (Vector3.Distance(_iele.transform.position, _player.position) > _iele.Radius + 20f) return;
            Vector3 pos = _iele.transform.position;
            var rs = _iele.IeleRenderers;
            if (rs != null && rs.Length > 0) { var r = rs[Random.Range(0, rs.Length)]; if (r != null) pos = r.transform.position; }
            Play(Pick(IeleVaiete), pos, 0.55f, Random.Range(0.85f, 1.1f), 45f);
        }

        void FarHowls()
        {
            if (_player == null || Time.time < _nextHowl) return;
            _nextHowl = Time.time + Random.Range(45f, 90f);
            if (InDanger()) return;
            Vector2 dir = Random.insideUnitCircle.normalized * 60f;
            Play(Pick(UrleteDeparte), _player.position + new Vector3(dir.x, 5f, dir.y), 0.6f, Random.Range(0.8f, 0.95f), 120f);
        }

        static AudioClip Pick(AudioClip[] a) => a == null || a.Length == 0 ? null : a[Random.Range(0, a.Length)];

        /// <summary>Un sunet scurt in spatiu 3D (se aude mai tare cand esti aproape).</summary>
        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, float maxDistance = 30f)
        {
            if (clip == null) return;
            var go = new GameObject("Sunet_" + clip.name);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f; s.maxDistance = maxDistance; s.pitch = pitch;
            s.volume = volume * (I != null ? I.Volum : 1f);
            s.Play();
            Destroy(go, clip.length / Mathf.Max(pitch, 0.1f) + 0.2f);
        }

        // Scurtaturi folosite de celelalte scripturi
        public static void Usa(Vector3 pos, bool deschisa) { if (I != null) Play(Pick(deschisa ? I.UsaDeschide : I.UsaInchide), pos, 0.8f); }
        public static void Obiect(Vector3 pos, string item)
        {
            if (I == null) return;
            string s = (item ?? "").ToLowerInvariant();
            var c = s.Contains("cheie") ? I.Cheie : s.Contains("lemn") ? I.RidicaLemn : I.Ridica;
            Play(c, pos, 0.8f);
        }
        public static void FocAprins(Vector3 pos) { if (I != null) Play(I.AprindeFoc, pos, 0.9f); }
        public static void VrajaRitual(Vector3 pos) { if (I != null) Play(I.Vraja, pos, 1f, 0.8f, 50f); }
        public static void MonstruMoare(Vector3 pos) { if (I != null) Play(I.Monstru, pos, 1f, 0.75f, 60f); }
    }
}
