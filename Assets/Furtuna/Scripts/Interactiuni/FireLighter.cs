using UnityEngine;
using UnityEngine.Events;

namespace Furtuna.Interactiuni
{
    /// <summary>
    /// Vatra in care se aprinde focul (E). Focul porneste mic si creste.
    /// OnLit anunta restul jocului (de ex. pricoliciul fuge, apoi finalul).
    /// RequiredItem = obiectul din inventar fara de care nu se poate aprinde (ex. "lemne").
    /// </summary>
    public class FireLighter : Interactable
    {
        public GameObject Fire;
        public float GrowSeconds = 4f;
        public string RequiredItem = "";
        public string MissingItemPrompt = "Ai nevoie de lemne de foc";
        public UnityEvent OnLit;
        [Tooltip("Lemnele din vatra: dupa aprindere se fac jar, apoi carbune")]
        public Furtuna.Atmosfera.Charring Wood;
        public float CharSeconds = 20f;

        public bool IsLit { get; private set; }
        float _grow;
        Vector3 _fullScale;

        void Awake()
        {
            if (Fire != null) { _fullScale = Fire.transform.localScale; Fire.SetActive(false); }
        }

        bool HasItem(GameObject player)
        {
            if (string.IsNullOrEmpty(RequiredItem)) return true;
            var inv = player != null ? player.GetComponent<Furtuna.Player.Inventory>() : null;
            return inv != null && inv.Has(RequiredItem);
        }

        public override bool CanInteract => !IsLit && base.CanInteract;

        public override string CurrentPrompt
        {
            get
            {
                var player = GameObject.FindWithTag("Player");
                return HasItem(player) ? "Aprinde focul" : MissingItemPrompt;
            }
        }

        public override void Interact(GameObject player)
        {
            if (IsLit || !HasItem(player)) return;
            if (!string.IsNullOrEmpty(RequiredItem)) player.GetComponent<Furtuna.Player.Inventory>().Remove(RequiredItem);
            IsLit = true;
            if (Fire != null) { Fire.SetActive(true); Fire.transform.localScale = _fullScale * 0.2f; }
            Furtuna.Atmosfera.Sunete.FocAprins(transform.position);
            OnLit?.Invoke();
        }

        void Update()
        {
            if (!IsLit) return;
            // Morfism: lemnele din vatra se fac jar, apoi carbune
            if (Wood != null && Wood.Amount < 1f)
                Wood.Amount = Mathf.Min(1f, Wood.Amount + Time.deltaTime / Mathf.Max(CharSeconds, 0.01f));
            if (Fire == null || _grow >= 1f) return;
            _grow = Mathf.Min(1f, _grow + Time.deltaTime / Mathf.Max(GrowSeconds, 0.01f));
            Fire.transform.localScale = _fullScale * Mathf.Lerp(0.2f, 1f, _grow * _grow * (3f - 2f * _grow));
        }
    }
}
