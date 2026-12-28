using Furtuna.Interactiuni;
using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Cauta obiectul interactiv din centrul ecranului (pana la Reach metri de Andrei)
    /// si il foloseste cand se apasa E. Afiseaza indicatia pe ecran.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public float Reach = 2.6f;
        [Tooltip("Raza in jurul lui Andrei in care gaseste obiecte fara sa le tinteasca exact")]
        public float NearbyRadius = 2.5f;
        public LayerMask Mask = ~0;
        public Transform CameraTransform;

        Interactable _current;
        GUIStyle _style;

        void Start()
        {
            if (CameraTransform == null && Camera.main != null) CameraTransform = Camera.main.transform;
        }

        void Update()
        {
            _current = null;
            if (CameraTransform == null) return;
            // In scenele in care Andrei nu se poate misca (ritualul), E e folosit de dialog, nu de obiecte
            var pc = GetComponent<PlayerController>();
            if (pc != null && !pc.InputEnabled) return;
            // Raza porneste de la camera, dar distanta se masoara de la Andrei
            float camToPlayer = Vector3.Distance(CameraTransform.position, transform.position + Vector3.up * 1.4f);
            var ray = new Ray(CameraTransform.position, CameraTransform.forward);
            // Stratul "Ignore Raycast" (2) e sarit: acolo stau zonele invizibile (ex. adapostul de ploaie din case)
            if (Physics.Raycast(ray, out var hit, camToPlayer + Reach, Mask & ~(1 << 2), QueryTriggerInteraction.Collide))
            {
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null && it.CanInteract && Vector3.Distance(hit.point, transform.position + Vector3.up) <= Reach + 0.6f)
                    _current = it;
            }

            // Fara tinta exacta: alegem cel mai apropiat obiect din jurul lui Andrei, preferandu-l pe cel din fata
            if (_current == null)
            {
                Vector3 center = transform.position + Vector3.up * 0.9f;
                Vector3 look = CameraTransform.forward; look.y = 0f; look.Normalize();
                float best = float.MaxValue;
                foreach (var col in Physics.OverlapSphere(center, NearbyRadius, Mask, QueryTriggerInteraction.Collide))
                {
                    var it = col.GetComponentInParent<Interactable>();
                    if (it == null || !it.CanInteract) continue;
                    Vector3 to = col.bounds.ClosestPoint(center) - center; // merge si pentru plase neconvexe (usi)
                    float d = to.magnitude;
                    to.y = 0f;
                    float behind = to.sqrMagnitude > 0.01f ? (1f - Vector3.Dot(look, to.normalized)) : 0f; // 0 in fata, 2 in spate
                    float score = d + behind * 0.8f;
                    if (score < best) { best = score; _current = it; }
                }
            }
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (_current != null && kb != null && kb.eKey.wasPressedThisFrame) _current.Interact(gameObject);
#endif
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            // punct de ochire
            var c = new Vector2(Furtuna.UI.Ui.W / 2f, Furtuna.UI.Ui.H / 2f);
            GUI.color = new Color(1f, 1f, 1f, _current != null ? 0.9f : 0.35f);
            GUI.DrawTexture(new Rect(c.x - 2, c.y - 2, 4, 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (_current == null) return;
            string text = "[E]  " + _current.CurrentPrompt;
            var r = new Rect(0, Furtuna.UI.Ui.H * 0.62f, Furtuna.UI.Ui.W, 40);
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, _style);
            _style.normal.textColor = new Color(1f, 0.93f, 0.8f);
            GUI.Label(r, text, _style);
        }
    }
}
