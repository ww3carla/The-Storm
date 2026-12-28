using System.Collections;
using System.Collections.Generic;
using Furtuna.Atmosfera;
using Furtuna.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Furtuna.Joc
{
    /// <summary>
    /// Regizorul povestii: tine minte ce s-a intamplat (alegeri, obstacole), afiseaza obiectivul curent,
    /// subtitrarile scurte, punctele de salvare si ecranul de final.
    /// Celelalte scripturi (ritualul, ielele, pricoliciul) il anunta prin metodele lui.
    /// </summary>
    public class Story : MonoBehaviour
    {
        public static Story I { get; private set; }

        public enum Ending { None, Liberation, Survivor, Ritual }

        [Header("Stare")]
        public bool MetVasile, HelpedIlinca, RefusedIlinca, BridgeRepaired, HasToy;
        public bool RitualStarted, RitualEscaped, IeleDone, PricoliciStarted, FireLit;
        public Ending Result = Ending.None;

        [Header("Referinte")]
        public Weather Weather;
        public TimeOfDay Clock;
        [Tooltip("Ora la care incepe furtuna daca jucatorul nu a ajuns inca la rascruce")]
        public float StormHour = 22.33f;

        [Header("Locuri cu nume (pentru marcajul de pe busola)")]
        public string[] PointNames;
        public Transform[] PointTransforms;

        public string Objective { get; private set; } = "Mergi pe carare spre padure";
        public string SideObjective { get; set; } = "";
        public bool HasTarget { get; private set; }
        public Vector3 Target { get; private set; }

        GameObject _player;
        float _startTime;
        readonly Queue<(string who, string text, float seconds)> _subs = new Queue<(string, string, float)>();
        (string who, string text, float until) _currentSub;
        float _fade;
        GUIStyle _obj, _side, _subName, _subText, _endTitle, _endText;

        void Awake()
        {
            I = this;
            _player = GameObject.FindWithTag("Player");
            _startTime = Time.time;
            Lives = MaxLives;
        }

        void Start()
        {
            if (_player != null) StartChapter("Capitolul 1: Padurea", _player.transform.position, _player.transform.rotation);
        }

        // ---------------------------------------------------------------- API pentru restul jocului

        public void SetObjective(string text) => Objective = text;

        /// <summary>Obiectiv cu tinta pe busola (numele unui loc: cabana, rascruce, coliba, vasile, poiana_intrare, poiana_iesire).</summary>
        public void SetObjective(string text, string place)
        {
            Objective = text;
            HasTarget = false;
            if (PointNames == null) return;
            int i = System.Array.IndexOf(PointNames, place);
            if (i >= 0 && i < PointTransforms.Length && PointTransforms[i] != null) { Target = PointTransforms[i].position; HasTarget = true; }
        }

        /// <summary>Obiectiv cu tinta pe busola intr-un punct oarecare din lume.</summary>
        public void SetObjective(string text, Vector3 target)
        {
            Objective = text;
            Target = target;
            HasTarget = true;
        }

        /// <summary>Subtitrare: sta destul cat sa poata fi citita (minim 5 s, ~1 s la 14 litere). Enter trece mai departe.</summary>
        public void Say(string who, string text, float seconds = 4f)
        {
            float readable = 2.5f + (text != null ? text.Length : 0) / 14f;
            // Acelasi mesaj de mai multe ori (ex. "Blestemul te loveste!") nu se aduna la coada
            if (Time.time < _currentSub.until && _currentSub.text == text) return;
            foreach (var q in _subs) if (q.text == text) return;
            // Coada scurta: mesajele vechi nu mai apar minute mai tarziu, in alt loc
            while (_subs.Count >= 3) _subs.Dequeue();
            _subs.Enqueue((who, text, Mathf.Max(5f, seconds * 1.4f, readable)));
        }

        /// <summary>Sterge subtitrarile ramase (ex. cand incepe o scena noua, ca textele sa nu se suprapuna).</summary>
        public void ClearSubtitles()
        {
            _subs.Clear();
            _currentSub = ("", "", 0f);
            _waitKey = false;
        }

        bool _waitKey;

        /// <summary>Replica de dialog care ramane pe ecran pana apesi E (sau Enter). Pentru scenele importante.</summary>
        public IEnumerator SayAndWait(string who, string text)
        {
            _subs.Clear();
            _currentSub = (who, text, float.MaxValue);
            _waitKey = true;
            yield return new WaitForSeconds(0.35f);
#if ENABLE_INPUT_SYSTEM
            while (true)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) break;
                yield return null;
            }
#endif
            _waitKey = false;
            _currentSub = ("", "", 0f);
            yield return null; // tasta apasata nu trebuie sa ajunga si la altceva in acelasi cadru
        }

        public void Checkpoint(Vector3 position)
        {
            var safety = _player != null ? _player.GetComponent<PlayerSafety>() : null;
            if (safety != null) safety.SetCheckpoint(position);
        }

        public void StartStorm()
        {
            if (Weather != null && Weather.RainTarget < 0.5f) Weather.RainTarget = 1f;
        }

        public void Finish(Ending ending) => StartCoroutine(EndRoutine(ending));

        // ---------------------------------------------------------------- vieti (lumanari) si capitole

        [Header("Vieti si capitole")]
        public int MaxLives = 3;
        public int Lives { get; private set; } = 3;
        public string Chapter { get; private set; } = "";
        public bool IsGameOver { get; private set; }
        /// <summary>Anunta cand capitolul se reia dupa Game Over (lupii, ielele, pricoliciul se reseteaza).</summary>
        public event System.Action OnChapterRestart;

        Vector3 _chapterPos;
        Quaternion _chapterRot;
        string _gameOverText;
        float _gameOverFade, _lifeLostFlash, _chapterBannerUntil;
        bool _restarting;
        GUIStyle _banner;
        Texture2D _glow;

        /// <summary>Incepe un capitol nou: aici se reia jocul dupa Game Over. Lumanarile se reaprind.</summary>
        public void StartChapter(string name, Vector3 position, Quaternion rotation)
        {
            if (Chapter == name) return;
            Chapter = name;
            _chapterPos = position;
            _chapterRot = rotation;
            Lives = MaxLives;
            Checkpoint(position);
            _chapterBannerUntil = Time.time + 3.5f;
        }

        /// <summary>Se stinge o lumanare. Intoarce true daca a fost ultima (Game Over: se reia capitolul).</summary>
        public bool LoseLife(string gameOverText = null)
        {
            if (IsGameOver) return true;
            Lives = Mathf.Max(0, Lives - 1);
            _lifeLostFlash = 1f;
            if (Lives > 0) return false;
            IsGameOver = true;
            _gameOverText = string.IsNullOrEmpty(gameOverText) ? DefaultGameOverText() : gameOverText;
            var pc = _player != null ? _player.GetComponent<PlayerController>() : null;
            if (pc != null) pc.InputEnabled = false;
            StartCoroutine(GameOverFadeIn());
            return true;
        }

        string DefaultGameOverText()
        {
            if (Chapter.Contains("Poiana")) return "Ielele te-au luat in hora pana in zori...";
            if (Chapter.Contains("Pricolici")) return "Pricoliciul te-a ajuns din urma...";
            return "Lupii te-au doborat in noroi. Furtuna ti-a acoperit urmele...";
        }

        IEnumerator GameOverFadeIn()
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.5f) { _gameOverFade = t; yield return null; }
            _gameOverFade = 1f;
        }

        IEnumerator RestartChapter()
        {
            _restarting = true;
            if (_player != null)
            {
                var pc = _player.GetComponent<PlayerController>();
                if (pc != null) pc.Teleport(_chapterPos + Vector3.up * 0.2f, _chapterRot);
                var hp = _player.GetComponent<PlayerHealth>();
                if (hp != null) hp.Current = hp.Max;
            }
            Lives = MaxLives;
            OnChapterRestart?.Invoke();
            yield return new WaitForSeconds(0.5f);
            IsGameOver = false;
            _chapterBannerUntil = Time.time + 3.5f;
            for (float t = 1; t > 0f; t -= Time.deltaTime / 1.2f) { _gameOverFade = t; yield return null; }
            _gameOverFade = 0f;
            var pc2 = _player != null ? _player.GetComponent<PlayerController>() : null;
            if (pc2 != null) pc2.InputEnabled = true;
            _restarting = false;
        }

        void DrawCandles(float x, float y)
        {
            if (_glow == null)
            {
                _glow = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int j = 0; j < 32; j++)
                    for (int i = 0; i < 32; i++)
                    {
                        float d = Vector2.Distance(new Vector2(i + 0.5f, j + 0.5f), new Vector2(16, 16)) / 16f;
                        _glow.SetPixel(i, j, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
                    }
                _glow.Apply();
            }
            for (int k = 0; k < MaxLives; k++)
            {
                float cx = x + k * 26f;
                bool lit = k < Lives;
                // ceara
                GUI.color = lit ? new Color(0.95f, 0.9f, 0.78f) : new Color(0.45f, 0.43f, 0.4f);
                GUI.DrawTexture(new Rect(cx, y + 12, 8, 18), Texture2D.whiteTexture);
                GUI.color = new Color(0.1f, 0.1f, 0.1f);
                GUI.DrawTexture(new Rect(cx + 3.5f, y + 8, 1, 4), Texture2D.whiteTexture);
                if (lit)
                {
                    float f = 1f + 0.12f * Mathf.Sin(Time.time * 11f + k * 2f) + 0.06f * Mathf.Sin(Time.time * 23f + k);
                    GUI.color = new Color(1f, 0.6f, 0.2f, 0.35f);
                    GUI.DrawTexture(new Rect(cx - 8, y - 6, 24, 24 * f), _glow);
                    GUI.color = new Color(1f, 0.85f, 0.4f);
                    GUI.DrawTexture(new Rect(cx + 1, y - 1 - 3 * (f - 1f), 6, 11 * f), _glow);
                }
                else if (k == Lives && _lifeLostFlash > 0f)
                {
                    // fumul lumanarii care tocmai s-a stins
                    GUI.color = new Color(0.8f, 0.8f, 0.85f, _lifeLostFlash * 0.7f);
                    GUI.DrawTexture(new Rect(cx - 2, y - 4 - (1f - _lifeLostFlash) * 14f, 12, 12), _glow);
                }
            }
            GUI.color = Color.white;
        }

        // ---------------------------------------------------------------- bucla

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kbs = UnityEngine.InputSystem.Keyboard.current;
            if (!IsGameOver && Result == Ending.None && kbs != null && kbs.enterKey.wasPressedThisFrame && Time.time < _currentSub.until && !_waitKey)
                _currentSub.until = Time.time; // Enter: urmatoarea replica
#endif
            if (Time.time > _currentSub.until && _subs.Count > 0)
            {
                var s = _subs.Dequeue();
                _currentSub = (s.who, s.text, Time.time + s.seconds);
            }
            // Furtuna vine oricum la ora ei (scena 4)
            if (Clock != null && Clock.Hour >= StormHour) StartStorm();

            _lifeLostFlash = Mathf.MoveTowards(_lifeLostFlash, 0f, Time.deltaTime * 0.6f);
            if (IsGameOver && !_restarting && _gameOverFade >= 1f)
            {
#if ENABLE_INPUT_SYSTEM
                var kb0 = UnityEngine.InputSystem.Keyboard.current;
                if (kb0 != null && (kb0.enterKey.wasPressedThisFrame || kb0.numpadEnterKey.wasPressedThisFrame))
                {
                    // Game Over: jocul se ia de la capat (de la 0)
                    Time.timeScale = 1f;
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                }
#endif
            }

            if (Result != Ending.None)
            {
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().name : "Padurea");
#endif
            }
        }

        IEnumerator EndRoutine(Ending ending)
        {
            if (Result != Ending.None) yield break;
            yield return new WaitForSeconds(ending == Ending.Ritual ? 0.5f : 5f);
            Result = ending;
            var pc = _player != null ? _player.GetComponent<PlayerController>() : null;
            if (pc != null) pc.InputEnabled = false;
            for (float t = 0; t < 1f; t += Time.deltaTime / 2.5f) { _fade = t; yield return null; }
            _fade = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ---------------------------------------------------------------- interfata

        void EnsureStyles()
        {
            if (_obj != null) return;
            _obj = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = true };
            _side = new GUIStyle(_obj) { fontSize = 15, fontStyle = FontStyle.Italic };
            _subName = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _subText = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _endTitle = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _endText = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.UpperCenter, wordWrap = true };
        }

        GUIStyle _compass, _marker;

        /// <summary>Busola: punctele cardinale dupa directia camerei si marcajul obiectivului.</summary>
        void DrawCompass(float x, float y, float w)
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (_compass == null)
            {
                _compass = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _marker = new GUIStyle(_compass) { fontSize = 13 };
            }
            float yaw = cam.transform.eulerAngles.y;
            float h = 26f, mid = x + w / 2f;
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            string[] names = { "N", "NE", "E", "SE", "S", "SV", "V", "NV" };
            for (int a = 0; a < 360; a += 15)
            {
                float d = Mathf.DeltaAngle(yaw, a);
                if (Mathf.Abs(d) > 90f) continue;
                float px = mid + d / 90f * (w / 2f);
                if (a % 45 == 0)
                {
                    bool main = a % 90 == 0;
                    Color c = a == 0 ? new Color(1f, 0.45f, 0.35f) : (main ? Color.white : new Color(0.8f, 0.8f, 0.8f));
                    Shadowed(new Rect(px - 20, y, 40, h), names[a / 45], _compass, c);
                }
                else
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.45f);
                    GUI.DrawTexture(new Rect(px - 1, y + 9, 2, 8), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
            }
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(new Rect(mid - 1, y + h - 5, 2, 5), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (HasTarget && _player != null)
            {
                Vector3 to = Target - _player.transform.position;
                float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float d = Mathf.DeltaAngle(yaw, bearing);
                float dist = new Vector2(to.x, to.z).magnitude;
                var gold = new Color(1f, 0.82f, 0.3f);
                if (Mathf.Abs(d) <= 90f)
                {
                    float px = mid + d / 90f * (w / 2f);
                    Shadowed(new Rect(px - 30, y + h - 2, 60, 18), "◆", _marker, gold);
                    Shadowed(new Rect(px - 40, y + h + 12, 80, 18), $"{dist:0} m", _marker, gold);
                }
                else
                {
                    bool right = d > 0f;
                    float px = right ? x + w - 14 : x + 14;
                    Shadowed(new Rect(px - 30, y, 60, h), right ? "►" : "◄", _compass, gold);
                }
            }
        }

        static void Shadowed(Rect r, string text, GUIStyle s, Color c)
        {
            s.normal.textColor = new Color(0, 0, 0, c.a * 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            EnsureStyles();
            if (Result == Ending.None)
            {
                // Zona din mijloc: intre bara de viata (stanga) si ceas (dreapta)
                float w = Mathf.Clamp(Furtuna.UI.Ui.W - 2f * 430f, 320f, 720f);
                float x = (Furtuna.UI.Ui.W - w) / 2f;
                DrawCompass(x, 6f, w);
                float y = 40f;
                float h1 = _obj.CalcHeight(new GUIContent(Objective), w);
                Shadowed(new Rect(x, y, w, h1), Objective, _obj, new Color(1f, 0.92f, 0.72f));
                y += h1 + 2f;
                if (!string.IsNullOrEmpty(SideObjective))
                {
                    float h2 = _side.CalcHeight(new GUIContent(SideObjective), w);
                    Shadowed(new Rect(x, y, w, h2), SideObjective, _side, new Color(0.85f, 0.9f, 1f, 0.9f));
                }

                if (Time.time < _currentSub.until && !string.IsNullOrEmpty(_currentSub.text))
                {
                    float sw = Mathf.Min(900f, Furtuna.UI.Ui.W - 80f);
                    float th = _subText.CalcHeight(new GUIContent(_currentSub.text), sw);
                    var r = new Rect((Furtuna.UI.Ui.W - sw) / 2f, Furtuna.UI.Ui.H - 84f - th, sw, 30f);
                    // fundal discret ca textul sa se citeasca peste padure
                    GUI.color = new Color(0f, 0f, 0f, 0.35f);
                    GUI.DrawTexture(new Rect(r.x - 16, r.y - 4, sw + 32, th + 40), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    if (!string.IsNullOrEmpty(_currentSub.who)) Shadowed(r, _currentSub.who, _subName, new Color(1f, 0.75f, 0.45f));
                    Shadowed(new Rect(r.x, r.y + 28f, r.width, th + 4f), _currentSub.text, _subText, new Color(0.95f, 0.95f, 1f));
                    if (_waitKey) Shadowed(new Rect(r.x, r.y + th + 22f, r.width - 4, 18), "E  >", _side, new Color(1f, 0.85f, 0.5f, 0.9f));
                    else if (_subs.Count > 0) Shadowed(new Rect(r.x, r.y + th + 22f, r.width - 4, 18), "Enter  >", _side, new Color(1f, 1f, 1f, 0.55f));
                }

                // Lumanarile (vietile), sub bara de viata
                DrawCandles(18f, 86f);

                // Titlul capitolului
                if (Time.time < _chapterBannerUntil && !IsGameOver)
                {
                    if (_banner == null) _banner = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                    float a = Mathf.Clamp01((_chapterBannerUntil - Time.time) / 1f);
                    Shadowed(new Rect(0, Furtuna.UI.Ui.H * 0.3f, Furtuna.UI.Ui.W, 50), Chapter, _banner, new Color(1f, 0.88f, 0.6f, a));
                }

                // Game Over: se reia capitolul
                if (_gameOverFade > 0f)
                {
                    GUI.color = new Color(0, 0, 0, _gameOverFade * 0.92f);
                    GUI.DrawTexture(new Rect(0, 0, Furtuna.UI.Ui.W, Furtuna.UI.Ui.H), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    if (IsGameOver && _gameOverFade > 0.6f)
                    {
                        float a = Mathf.InverseLerp(0.6f, 1f, _gameOverFade);
                        float gw = Mathf.Min(800f, Furtuna.UI.Ui.W - 80f);
                        Shadowed(new Rect(0, Furtuna.UI.Ui.H * 0.3f, Furtuna.UI.Ui.W, 70), "Ai pierdut", _endTitle, new Color(0.9f, 0.3f, 0.25f, a));
                        Shadowed(new Rect((Furtuna.UI.Ui.W - gw) / 2f, Furtuna.UI.Ui.H * 0.43f, gw, 60), _gameOverText, _endText, new Color(0.92f, 0.92f, 0.95f, a));
                        Shadowed(new Rect(0, Furtuna.UI.Ui.H * 0.6f, Furtuna.UI.Ui.W, 30), $"Ai ajuns pana la: {Chapter}.   Apasa Enter ca s-o iei de la capat", _obj, new Color(1f, 0.85f, 0.55f, a));
                    }
                }
                return;
            }

            // Ecranul de final
            GUI.color = new Color(0, 0, 0, _fade);
            GUI.DrawTexture(new Rect(0, 0, Furtuna.UI.Ui.W, Furtuna.UI.Ui.H), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (_fade < 0.95f) return;
            string title, text;
            switch (Result)
            {
                case Ending.Liberation:
                    title = "Eliberarea";
                    text = "In zori, furtuna se potoleste. La marginea lacului, Ilinca iese din padure.\nMihai o ia de mana si amandoi se pierd in ceata de deasupra apei.\nBlestemul s-a rupt. Rasare soarele.";
                    break;
                case Ending.Survivor:
                    title = "Supravietuitorul";
                    text = "Ai rezistat pana dimineata langa foc. Furtuna trece.\nPe pervaz, un corb negru te priveste fara sa clipeasca...\nPoate ca povestea nu s-a terminat.";
                    break;
                default:
                    title = "Ritualul";
                    text = "Lacul se lumineaza rosu. Lumanarile se sting una cate una.\n\"Mihai s-a intors.\"";
                    break;
            }
            float tw = Mathf.Min(800f, Furtuna.UI.Ui.W - 80f);
            Shadowed(new Rect(0, Furtuna.UI.Ui.H * 0.28f, Furtuna.UI.Ui.W, 70), title, _endTitle, Result == Ending.Ritual ? new Color(0.9f, 0.3f, 0.25f) : new Color(1f, 0.85f, 0.55f));
            Shadowed(new Rect((Furtuna.UI.Ui.W - tw) / 2f, Furtuna.UI.Ui.H * 0.42f, tw, 160), text, _endText, new Color(0.92f, 0.92f, 0.95f));
            int minutes = Mathf.FloorToInt((Time.time - _startTime) / 60f);
            Shadowed(new Rect(0, Furtuna.UI.Ui.H * 0.72f, Furtuna.UI.Ui.W, 30), $"Timp de joc: {minutes} minute     Apasa Enter pentru a juca din nou", _side, new Color(0.8f, 0.8f, 0.85f));
        }
    }
}
