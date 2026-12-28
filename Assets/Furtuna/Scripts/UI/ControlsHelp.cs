using System.Collections.Generic;
using Furtuna.Player;
using UnityEngine;

namespace Furtuna.UI
{
    /// <summary>
    /// Meniul cu taste: butonul mic din coltul stanga-jos ("H  Taste") deschide un panou transparent
    /// peste joc, cu ce face fiecare tasta. Cat e deschis, jocul sta pe pauza.
    /// In plus, cand primesti ceva nou (lanterna, torta), apare un indiciu scurt cu tasta lui.
    /// </summary>
    public class ControlsHelp : MonoBehaviour
    {
        public float StartHintSeconds = 12f;

        public bool IsOpen { get; private set; }

        struct Row { public string Keys, Text; public Row(string k, string t) { Keys = k; Text = t; } }
        struct Section { public string Title; public Row[] Rows; }

        Section[] _sections;
        GUIStyle _title, _head, _key, _text, _button, _hint, _hintKey;
        CursorLockMode _prevLock;
        bool _prevVisible;
        float _prevTimeScale = 1f;

        // Indicii contextuale
        readonly Queue<(string key, string text)> _hints = new Queue<(string, string)>();
        (string key, string text, float until) _currentHint;
        Inventory _inv;
        GameObject _player;
        bool _lanternHinted, _torchHinted, _coldHinted;
        PlayerHealth _health;

        void Start()
        {
            _player = GameObject.FindWithTag("Player");
            if (_player != null) { _inv = _player.GetComponent<Inventory>(); _health = _player.GetComponent<PlayerHealth>(); }
            _sections = new[]
            {
                new Section { Title = "Miscare", Rows = new[] {
                    new Row("W A S D  /  sageti", "mers"),
                    new Row("Shift", "alergare (consuma suflul)"),
                    new Row("Space", "saritura"),
                    new Row("1  2  3  4", "viteza: incet / normal / rapid / foarte rapid"),
                    new Row("Mouse", "rotire camera (click in joc ca sa o prinzi)"),
                    new Row("Esc", "elibereaza mouse-ul"),
                }},
                new Section { Title = "Actiuni", Rows = new[] {
                    new Row("E", "vorbeste, ia obiecte, deschide usi, aprinde focul"),
                    new Row("Y  /  N", "raspunde Da / Nu in dialoguri"),
                    new Row("A / D pe rand", "rupe franghiile la ritual (nu cand te priveste!)"),
                    new Row("Sageti", "rupe blestemul vrajitoarei (in ordinea de pe ecran)"),
                    new Row("Enter", "treci la replica urmatoare / joaca din nou"),
                }},
                new Section { Title = "Lumina", Rows = new[] {
                    new Row("L", "aprinde / stinge lanterna"),
                    new Row("X", "aprinde / stinge torta"),
                }},
                new Section { Title = "Vreme si timp", Rows = new[] {
                    new Row("R", "porneste / opreste furtuna"),
                    new Row("F", "ceata"),
                    new Row("G", "fulger"),
                    new Row("+  /  -", "timpul curge mai repede / mai incet"),
                    new Row("T", "sari 15 minute inainte"),
                }},
                new Section { Title = "Camera si altele", Rows = new[] {
                    new Row("V", "camera libera (zbor) / inapoi la Andrei"),
                    new Row("Q  /  E", "jos / sus in camera libera"),
                    new Row("M", "panoul de morfisme (transformari)"),
                    new Row("F1", "FPS"),
                    new Row("H", "acest meniu"),
                }},
            };
            ShowHint("H", "Apasa H ca sa vezi tastele", StartHintSeconds);
        }

        public void ShowHint(string key, string text, float seconds = 6f)
        {
            _hints.Enqueue((key, text));
            _hintSeconds.Enqueue(seconds);
        }
        readonly Queue<float> _hintSeconds = new Queue<float>();

        public void SetOpen(bool open)
        {
            if (open == IsOpen) return;
            IsOpen = open;
            Ui.MenuOpen = open;
            if (open)
            {
                _prevLock = Cursor.lockState; _prevVisible = Cursor.visible;
                _prevTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            else
            {
                Time.timeScale = _prevTimeScale <= 0f ? 1f : _prevTimeScale;
                Cursor.lockState = _prevLock; Cursor.visible = _prevVisible;
            }
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.hKey.wasPressedThisFrame) SetOpen(!IsOpen);
                else if (IsOpen && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
            }
#endif
            // Indicii cand primesti ceva nou
            if (!_lanternHinted && _inv != null && _inv.Count("lanterna") > 0)
            { _lanternHinted = true; ShowHint("L", "Ai o lanterna: L o aprinde si o stinge"); }
            if (!_torchHinted && Torch.PlayerTorchLit(_player))
            { _torchHinted = true; ShowHint("X", "Torta: X o stinge si o aprinde. Lupii se tem de ea."); }
            if (!_coldHinted && _health != null && _health.IsCold)
            { _coldHinted = true; ShowHint("!", "Ti-e frig in ploaie: stai langa un foc, sub un acoperis sau aprinde torta (X)"); }

            if (Time.unscaledTime > _currentHint.until && _hints.Count > 0)
            {
                var h = _hints.Dequeue();
                float s = _hintSeconds.Count > 0 ? _hintSeconds.Dequeue() : 6f;
                _currentHint = (h.key, h.text, Time.unscaledTime + s);
            }
        }

        void OnDisable() { if (IsOpen) SetOpen(false); }

        void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = new Color(1f, 0.88f, 0.6f);
            _head = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
            _head.normal.textColor = new Color(1f, 0.75f, 0.45f);
            _key = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _key.normal.textColor = Color.white;
            _text = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            _text.normal.textColor = new Color(0.92f, 0.92f, 0.95f);
            _button = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _hint = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            _hint.normal.textColor = Color.white;
            _hintKey = new GUIStyle(_key) { fontSize = 16 };
        }

        static void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>O "tasta" desenata: dreptunghi deschis cu contur.</summary>
        void KeyCap(Rect r, string label, GUIStyle style)
        {
            Box(r, new Color(1f, 1f, 1f, 0.55f));
            Box(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), new Color(0.12f, 0.12f, 0.15f, 0.9f));
            GUI.Label(r, label, style);
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            EnsureStyles();
            GUI.depth = -10;

            // Butonul mic din colt (stanga jos)
            var btn = new Rect(14, Furtuna.UI.Ui.H - 44, 92, 30);
            bool hover = btn.Contains(Event.current.mousePosition) && Cursor.lockState != CursorLockMode.Locked;
            Box(btn, new Color(0f, 0f, 0f, hover ? 0.7f : 0.45f));
            KeyCap(new Rect(btn.x + 5, btn.y + 4, 22, 22), "H", _key);
            _button.normal.textColor = hover ? new Color(1f, 0.85f, 0.55f) : new Color(1f, 1f, 1f, 0.85f);
            GUI.Label(new Rect(btn.x + 28, btn.y, btn.width - 30, btn.height), "Taste", _button);
            if (Event.current.type == EventType.MouseDown && btn.Contains(Event.current.mousePosition) && Cursor.lockState != CursorLockMode.Locked)
            {
                SetOpen(!IsOpen);
                Event.current.Use();
            }

            // Indiciul curent (stanga sus, sub lumanari - nu se suprapune cu subtitrarile)
            if (!IsOpen && Time.unscaledTime < _currentHint.until && !string.IsNullOrEmpty(_currentHint.text))
            {
                float a = Mathf.Clamp01((_currentHint.until - Time.unscaledTime) / 0.8f);
                float hw = Mathf.Min(420f, Furtuna.UI.Ui.W - 40f);
                var hr = new Rect(14, 126, hw, 44);
                Box(hr, new Color(0f, 0f, 0f, 0.55f * a));
                var oldC = GUI.color; GUI.color = new Color(1, 1, 1, a);
                KeyCap(new Rect(hr.x + 8, hr.y + 8, 28, 28), _currentHint.key, _hintKey);
                GUI.Label(new Rect(hr.x + 46, hr.y, hr.width - 52, hr.height), _currentHint.text, _hint);
                GUI.color = oldC;
            }

            if (!IsOpen) return;

            // Panoul transparent cu tastele: jocul se vede in spate
            float colW = 380f, gap = 30f;
            int cols = Furtuna.UI.Ui.W >= 2 * colW + gap + 80 ? 2 : 1;
            float pw = cols * colW + (cols - 1) * gap + 60f;
            // inaltimea: impartim sectiunile pe coloane
            var colSections = new List<Section>[cols];
            var colHeights = new float[cols];
            for (int c = 0; c < cols; c++) colSections[c] = new List<Section>();
            foreach (var s in _sections)
            {
                int best = 0;
                for (int c = 1; c < cols; c++) if (colHeights[c] < colHeights[best]) best = c;
                colSections[best].Add(s);
                colHeights[best] += 34f + s.Rows.Length * 30f + 14f;
            }
            float contentH = 0f; foreach (var h in colHeights) contentH = Mathf.Max(contentH, h);
            float ph = Mathf.Min(Furtuna.UI.Ui.H - 40f, contentH + 110f);
            var panel = new Rect((Furtuna.UI.Ui.W - pw) / 2f, (Furtuna.UI.Ui.H - ph) / 2f, pw, ph);
            Box(new Rect(0, 0, Furtuna.UI.Ui.W, Furtuna.UI.Ui.H), new Color(0f, 0f, 0f, 0.25f));
            Box(panel, new Color(0.03f, 0.04f, 0.06f, 0.72f));
            Box(new Rect(panel.x, panel.y, panel.width, 2), new Color(1f, 0.75f, 0.45f, 0.8f));
            GUI.Label(new Rect(panel.x, panel.y + 10, panel.width, 40), "Tastele jocului", _title);

            for (int c = 0; c < cols; c++)
            {
                float x = panel.x + 30f + c * (colW + gap);
                float y = panel.y + 60f;
                foreach (var s in colSections[c])
                {
                    GUI.Label(new Rect(x, y, colW, 26), s.Title, _head);
                    y += 30f;
                    foreach (var r in s.Rows)
                    {
                        float kw = Mathf.Max(34f, _key.CalcSize(new GUIContent(r.Keys)).x + 16f);
                        kw = Mathf.Min(kw, 150f);
                        KeyCap(new Rect(x, y, kw, 24), r.Keys, _key);
                        GUI.Label(new Rect(x + kw + 10, y - 2, colW - kw - 10, 28), r.Text, _text);
                        y += 30f;
                    }
                    y += 14f;
                }
            }
            // Iesirea din joc (in build-ul pentru Windows / Mac)
            var quit = new Rect(panel.xMax - 150, panel.yMax - 40, 130, 28);
            bool qh = quit.Contains(Event.current.mousePosition);
            Box(quit, qh ? new Color(0.6f, 0.15f, 0.12f, 0.9f) : new Color(0.35f, 0.1f, 0.08f, 0.8f));
            _button.normal.textColor = Color.white;
            GUI.Label(quit, "Iesi din joc", _button);
            if (Event.current.type == EventType.MouseDown && qh)
            {
                Event.current.Use();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }

            _hint.alignment = TextAnchor.MiddleCenter;
            _hint.normal.textColor = new Color(0.8f, 0.8f, 0.85f);
            GUI.Label(new Rect(panel.x, panel.yMax - 36, panel.width, 26), "Jocul e pe pauza.  Apasa H sau Esc ca sa revii.", _hint);
            _hint.alignment = TextAnchor.MiddleLeft;
            _hint.normal.textColor = Color.white;
        }
    }
}
