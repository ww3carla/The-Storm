using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Lanterna lui Andrei (lumina Spot). Tasta L o aprinde / stinge.
    /// Bate in directia in care priveste camera. Ielele reactioneaza la ea (IsOn).
    /// </summary>
    public class Lantern : MonoBehaviour
    {
        public Light Spot;
        public Transform CameraTransform;
        [Tooltip("Mana in care e tinuta lanterna (optional)")]
        public Transform Hand;
        public Vector3 HandOffset = new Vector3(0f, 0.02f, 0.12f);
        public bool IsOn = false;
        public float Intensity = 9f;
        public float FollowSpeed = 10f;
        public AudioSource ClickSound;

        void Start()
        {
            if (CameraTransform == null && Camera.main != null) CameraTransform = Camera.main.transform;
            Apply();
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.lKey.wasPressedThisFrame) Toggle();
#endif
            if (Spot != null && Hand != null)
                Spot.transform.position = Hand.position + transform.rotation * HandOffset;
            if (Spot != null && CameraTransform != null)
            {
                // Lanterna e tinuta in mana; urmareste privirea cu o mica intarziere
                Quaternion target = Quaternion.LookRotation(CameraTransform.forward + Vector3.down * 0.08f);
                Spot.transform.rotation = Quaternion.Slerp(Spot.transform.rotation, target, 1f - Mathf.Exp(-FollowSpeed * Time.deltaTime));
            }
        }

        [Tooltip("Obiectul din inventar fara de care lanterna nu merge (o primesti de la padurar)")]
        public string RequiredItem = "lanterna";
        float _noLanternTime = -10f;
        GUIStyle _msg;

        public void Toggle()
        {
            var inv = GetComponent<Inventory>();
            if (!string.IsNullOrEmpty(RequiredItem) && (inv == null || !inv.Has(RequiredItem)))
            {
                _noLanternTime = Time.time;
                return;
            }
            IsOn = !IsOn;
            Apply();
            if (ClickSound != null) ClickSound.Play();
        }

        public void SetOn(bool on) { IsOn = on; Apply(); }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            float age = Time.time - _noLanternTime;
            if (age > 2f) return;
            if (_msg == null) _msg = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _msg.normal.textColor = new Color(1f, 0.85f, 0.7f, Mathf.Clamp01(2f - age));
            GUI.Label(new Rect(0, Furtuna.UI.Ui.H * 0.18f, Furtuna.UI.Ui.W, 30), "Nu ai o lanterna", _msg);
        }

        void Apply()
        {
            if (Spot == null) return;
            Spot.enabled = IsOn;
            Spot.intensity = Intensity;
        }
    }
}
