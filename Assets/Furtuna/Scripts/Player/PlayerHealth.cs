using Furtuna.Inamici;
using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Viata lui Andrei (0-100). Ranile il incetinesc; viata se reface incet, mai repede langa foc.
    /// La 0, Andrei lesina si reapare la ultimul loc sigur cu o parte din viata.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        public float Max = 100f;
        public float Current = 100f;
        [Tooltip("Secunde fara rani dupa care incepe refacerea")]
        public float RegenDelay = 6f;
        public float RegenPerSecond = 1.5f;
        public float FireRegenPerSecond = 6f;
        public float FireRange = 6f;
        public float RespawnHealth = 60f;

        [Header("Frigul (in ploaie, fara foc si fara acoperis)")]
        public float ColdDrainPerSecond = 0.45f;
        public float ColdMinimum = 15f;
        public float WarmRange = 4f;

        public bool IsCold { get; private set; }
        Furtuna.Atmosfera.Weather _weather;

        float _lastHit = -100f;
        float _flash;
        PlayerSafety _safety;
        GUIStyle _style;

        public float Fraction => Current / Max;
        /// <summary>Cat de repede se poate misca (1 = normal, scade sub jumatate de viata).</summary>
        public float SpeedFactor => Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(Fraction / 0.5f));

        void Awake()
        {
            _safety = GetComponent<PlayerSafety>();
            _weather = FindAnyObjectByType<Furtuna.Atmosfera.Weather>();
        }

        bool Sheltered()
        {
            // Sub un acoperis (cabana, coliba): ceva solid deasupra capului
            return Physics.Raycast(transform.position + Vector3.up * 1.9f, Vector3.up, 6f, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
        }

        bool NearAnyFire(float range, bool includeOwnTorch)
        {
            foreach (var f in FireRegistry.Fires)
            {
                if (f == null || !f.isActiveAndEnabled) continue;
                if (!includeOwnTorch && f.transform.IsChildOf(transform)) continue;
                if (Vector3.Distance(f.transform.position, transform.position) < range) return true;
            }
            return false;
        }

        public void TakeDamage(float amount, string faintMessage = "Ai lesinat...")
        {
            var story = Furtuna.Joc.Story.I;
            if (Current <= 0f || (story != null && story.IsGameOver)) return;
            Current = Mathf.Max(0f, Current - amount);
            _lastHit = Time.time;
            _flash = 1f;
            if (Current <= 0f)
            {
                // Se stinge o lumanare; la ultima, Game Over (Story reia capitolul)
                if (story != null && story.LoseLife()) return;
                if (_safety != null) _safety.Caught(faintMessage);
                Current = RespawnHealth;
            }
        }

        public void Heal(float amount) => Current = Mathf.Min(Max, Current + amount);

        void Update()
        {
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * 1.8f);

            // Frigul: ploaie + fara foc/torta aproape + fara acoperis
            bool raining = _weather != null && _weather.Rain01 > 0.4f;
            IsCold = raining && !NearAnyFire(WarmRange, true) && !Sheltered();
            if (IsCold)
            {
                if (Current > ColdMinimum) Current = Mathf.Max(ColdMinimum, Current - ColdDrainPerSecond * Time.deltaTime);
                return; // in frig nu te refaci
            }

            if (Current >= Max) return;
            if (NearAnyFire(FireRange, false)) Heal(FireRegenPerSecond * Time.deltaTime);
            else if (Time.time - _lastHit > RegenDelay) Heal(RegenPerSecond * Time.deltaTime);
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            // Clipire rosie cand e ranit
            if (_flash > 0f)
            {
                GUI.color = new Color(0.6f, 0f, 0f, _flash * 0.35f);
                GUI.DrawTexture(new Rect(0, 0, Furtuna.UI.Ui.W, Furtuna.UI.Ui.H), Texture2D.whiteTexture);
            }
            // Margini rosii cand viata e mica
            float low = Mathf.Clamp01(1f - Fraction / 0.4f);
            if (low > 0f)
            {
                GUI.color = new Color(0.5f, 0f, 0f, low * 0.25f * (0.8f + 0.2f * Mathf.Sin(Time.time * 4f)));
                float b = 60f;
                GUI.DrawTexture(new Rect(0, 0, Furtuna.UI.Ui.W, b), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, Furtuna.UI.Ui.H - b, Furtuna.UI.Ui.W, b), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, 0, b, Furtuna.UI.Ui.H), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(Furtuna.UI.Ui.W - b, 0, b, Furtuna.UI.Ui.H), Texture2D.whiteTexture);
            }
            // Bara de viata (stanga sus, sub FPS)
            float w = 200f, h = 12f, x = 14f, y = 44f;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(x - 2, y - 2, w + 4, h + 4), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.85f, 0.15f, 0.12f), new Color(0.45f, 0.8f, 0.35f), Fraction);
            GUI.DrawTexture(new Rect(x, y, w * Fraction, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _style.normal.textColor = Color.white;
            GUI.Label(new Rect(x + w + 8, y - 4, 120, 20), $"Viata {Mathf.CeilToInt(Current)}", _style);
            if (IsCold)
            {
                _style.normal.textColor = new Color(0.6f, 0.8f, 1f, 0.75f + 0.25f * Mathf.Sin(Time.time * 3f));
                GUI.Label(new Rect(x, y + 14, 260, 20), "Iti e frig! Cauta un foc sau un adapost", _style);
            }
        }
    }
}
