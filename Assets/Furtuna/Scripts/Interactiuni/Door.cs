using UnityEngine;

namespace Furtuna.Interactiuni
{
    /// <summary>
    /// Usa care se roteste pe balama (obiectul pe care sta scriptul e balamaua).
    /// E = deschide / inchide. Locked = nu se deschide (ex. in timpul urmaririi).
    /// </summary>
    public class Door : Interactable
    {
        public float OpenAngle = -100f;
        public float Speed = 2.5f;
        public bool IsOpen;
        public bool Locked;
        [Tooltip("Daca nu e gol, usa se deschide doar daca jucatorul are acest obiect (ex. \"cheie\")")]
        public string RequiredItem = "";
        public string MissingItemPrompt = "Usa e incuiata (iti trebuie cheia)";
        public AudioSource Creak;

        Quaternion _closed;
        float _t;

        void Awake()
        {
            _closed = transform.localRotation;
            _t = IsOpen ? 1f : 0f;
        }

        bool _unlocked;

        public override string CurrentPrompt
        {
            get
            {
                if (Locked) return "Usa e blocata";
                if (!_unlocked && !string.IsNullOrEmpty(RequiredItem) && !HasItem()) return MissingItemPrompt;
                return IsOpen ? "Inchide usa" : "Deschide usa";
            }
        }

        bool HasItem()
        {
            var p = GameObject.FindWithTag("Player");
            var inv = p != null ? p.GetComponent<Furtuna.Player.Inventory>() : null;
            return inv != null && inv.Count(RequiredItem) > 0;
        }

        public override void Interact(GameObject player)
        {
            if (Locked) return;
            if (!_unlocked && !string.IsNullOrEmpty(RequiredItem))
            {
                if (!HasItem()) { if (Furtuna.Joc.Story.I != null) Furtuna.Joc.Story.I.Say("", MissingItemPrompt + ".", 3f); return; }
                _unlocked = true;
                if (Furtuna.Joc.Story.I != null) Furtuna.Joc.Story.I.Say("", "Cheia se invarte greu in broasca... usa se deschide.", 3f);
            }
            IsOpen = !IsOpen;
            if (Creak != null) Creak.Play();
            else Furtuna.Atmosfera.Sunete.Usa(transform.position, IsOpen);
        }

        public void Close() => IsOpen = false;

        void Update()
        {
            _t = Mathf.MoveTowards(_t, IsOpen ? 1f : 0f, Speed * Time.deltaTime);
            float eased = _t * _t * (3f - 2f * _t);
            transform.localRotation = _closed * Quaternion.Euler(0f, OpenAngle * eased, 0f);
        }
    }
}
