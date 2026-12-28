using System.Collections;
using Furtuna.World;
using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Daca Andrei cade in parau sau in lac (sau iese din harta), ecranul se intuneca scurt
    /// si el reapare pe mal, in ultimul loc sigur prin care a trecut.
    /// OnFellInWater poate fi folosit de bara de caldura (apa il raceste).
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerSafety : MonoBehaviour
    {
        public float SafeRecordInterval = 0.5f;
        public float FadeSeconds = 0.35f;
        public System.Action OnFellInWater;
        /// <summary>Anunta dupa fiecare reaparitie (pricoliciul se repozitioneaza in spatele lui Andrei).</summary>
        public System.Action OnRespawned;

        PlayerController _pc;
        CharacterController _cc;
        Vector3 _lastSafePos;
        Quaternion _lastSafeRot;
        float _timer;
        bool _respawning;
        float _fade;
        string _message;
        GUIStyle _style;

        void Awake()
        {
            _pc = GetComponent<PlayerController>();
            _cc = GetComponent<CharacterController>();
            _lastSafePos = transform.position;
            _lastSafeRot = transform.rotation;
        }

        /// <summary>Andrei e in apa (albia paraului sau lacul), sub nivelul la care ar putea iesi.</summary>
        public static bool InWater(Vector3 p)
        {
            var xz = new Vector2(p.x, p.z);
            if (WorldLayout.LakeFactor(xz) < 1.0f && p.y < WorldLayout.WaterLevel - 0.2f) return true;
            float ds = WorldLayout.DistanceToPolyline(xz, WorldLayout.Stream);
            if (ds < WorldLayout.StreamWidth * 0.6f)
            {
                var t = Terrain.activeTerrain;
                if (t == null) return false;
                // malul = cel mai inalt punct de teren la 5 m in jur
                float bank = float.MinValue;
                foreach (var o in new[] { new Vector3(5, 0, 0), new Vector3(-5, 0, 0), new Vector3(0, 0, 5), new Vector3(0, 0, -5) })
                    bank = Mathf.Max(bank, t.SampleHeight(new Vector3(p.x, 0, p.z) + o) + t.transform.position.y);
                return p.y < bank - 1.2f; // cu mult sub mal = in albie
            }
            return false;
        }

        public static bool InLake(Vector3 p)
        {
            var xz = new Vector2(p.x, p.z);
            return WorldLayout.LakeFactor(xz) < 1.0f && p.y < WorldLayout.WaterLevel - 0.5f;
        }

        void Update()
        {
            if (_respawning) return;
            var p = transform.position;

            // Lacul e adanc si inghetat: mori pe loc (se stinge o lumanare)
            if (InLake(p))
            {
                OnFellInWater?.Invoke();
                var hpl = GetComponent<PlayerHealth>();
                if (hpl != null) hpl.TakeDamage(hpl.Max + 1f, "Te-a inghitit lacul...");
                else StartCoroutine(Respawn("Te-a inghitit lacul..."));
                return;
            }
            if (InWater(p) || p.y < -20f)
            {
                OnFellInWater?.Invoke();
                var hp = GetComponent<PlayerHealth>();
                if (hp != null) hp.Current = Mathf.Max(10f, hp.Current - 10f); // apa rece il raneste putin
                StartCoroutine(Respawn("Ai cazut in apa!"));
                return;
            }

            // Retinem pozitia doar cand sta pe pamant, departe de apa
            _timer += Time.deltaTime;
            if (_timer >= SafeRecordInterval && _cc.isGrounded)
            {
                _timer = 0f;
                var xz = new Vector2(p.x, p.z);
                bool nearWater = WorldLayout.LakeFactor(xz) < 1.25f || WorldLayout.DistanceToPolyline(xz, WorldLayout.Stream) < WorldLayout.StreamWidth * 1.6f;
                if (!nearWater) { _lastSafePos = p; _lastSafeRot = transform.rotation; }
            }
        }

        bool _hasCheckpoint;
        Vector3 _checkpoint;

        /// <summary>Punct de salvare din poveste: aici reapare Andrei cand lesina.</summary>
        public void SetCheckpoint(Vector3 position)
        {
            _hasCheckpoint = true;
            _checkpoint = position;
        }

        /// <summary>Andrei a lesinat (lupi, pricolici): reapare la ultimul punct de salvare.</summary>
        public void Caught(string message)
        {
            if (_respawning) return;
            StartCoroutine(Respawn(message, _hasCheckpoint));
        }

        /// <summary>Fade la negru, muta jucatorul, fade inapoi (folosit si de scenele din poveste).</summary>
        public IEnumerator FadeTeleport(Vector3 position, Quaternion rotation, string message, float holdSeconds = 0.8f)
        {
            _respawning = true;
            _message = message;
            for (float t = 0; t < 1f; t += Time.deltaTime / FadeSeconds) { _fade = t; yield return null; }
            _fade = 1f;
            _pc.Teleport(position, rotation);
            yield return new WaitForSeconds(holdSeconds);
            for (float t = 1; t > 0f; t -= Time.deltaTime / FadeSeconds) { _fade = t; yield return null; }
            _fade = 0f;
            _message = null;
            _respawning = false;
        }

        IEnumerator Respawn(string message, bool toCheckpoint = false)
        {
            if (toCheckpoint) { _lastSafePos = _checkpoint; }
            _respawning = true;
            _message = message;
            for (float t = 0; t < 1f; t += Time.deltaTime / FadeSeconds) { _fade = t; yield return null; }
            _fade = 1f;
            _pc.Teleport(_lastSafePos + Vector3.up * 0.2f, _lastSafeRot);
            OnRespawned?.Invoke();
            yield return new WaitForSeconds(0.6f);
            for (float t = 1; t > 0f; t -= Time.deltaTime / FadeSeconds) { _fade = t; yield return null; }
            _fade = 0f;
            _message = null;
            _respawning = false;
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (_fade <= 0f) return;
            GUI.color = new Color(0, 0, 0, _fade);
            GUI.DrawTexture(new Rect(0, 0, Furtuna.UI.Ui.W, Furtuna.UI.Ui.H), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (string.IsNullOrEmpty(_message)) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _style.normal.textColor = new Color(0.85f, 0.9f, 1f, _fade);
            GUI.Label(new Rect(0, Furtuna.UI.Ui.H * 0.45f, Furtuna.UI.Ui.W, 50), _message, _style);
        }
    }
}
