using UnityEngine;

namespace Furtuna.UI
{
    /// <summary>
    /// Afiseaza FPS-ul si timpul pe cadru in coltul ecranului (tasta F1 il ascunde/arata).
    /// La fiecare 3 secunde scrie media in consola, util pentru masuratori de performanta.
    /// </summary>
    public class FpsCounter : MonoBehaviour
    {
        public bool Visible = true;
        public KeyCode ToggleKey = KeyCode.F1;

        float _accum;
        int _frames;
        float _fps;
        float _worstMs;
        float _logTimer;
        float _logAccum;
        int _logFrames;
        float _logWorst;
        GUIStyle _style;

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) Visible = !Visible;
#else
            if (Input.GetKeyDown(ToggleKey)) Visible = !Visible;
#endif

            float dt = Time.unscaledDeltaTime;
            _accum += dt; _frames++;
            _worstMs = Mathf.Max(_worstMs, dt * 1000f);
            if (_accum >= 0.5f)
            {
                _fps = _frames / _accum;
                _accum = 0f; _frames = 0;
            }

            _logTimer += dt; _logAccum += dt; _logFrames++;
            _logWorst = Mathf.Max(_logWorst, dt * 1000f);
            if (_logTimer >= 3f)
            {
                Debug.Log($"[FPS] medie {_logFrames / _logAccum:F1} FPS, cel mai lent cadru {_logWorst:F1} ms");
                _logTimer = 0f; _logAccum = 0f; _logFrames = 0; _logWorst = 0f;
                _worstMs = 0f;
            }
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (!Visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            }
            Color c = _fps >= 50 ? new Color(0.5f, 1f, 0.5f) : _fps >= 30 ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.45f, 0.4f);
            string text = $"{_fps:F0} FPS  ({1000f / Mathf.Max(_fps, 0.01f):F1} ms)";
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(12, 9, 300, 30), text, _style);
            _style.normal.textColor = c;
            GUI.Label(new Rect(11, 8, 300, 30), text, _style);
        }
    }
}
