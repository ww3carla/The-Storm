using UnityEngine;
using UnityEngine.Events;

namespace Furtuna.Interactiuni
{
    /// <summary>
    /// Obiect de adunat cu E (scandura, iarba de leac, caluțul lui Mihai, lemne).
    /// Intra in inventar sub numele Item. Pluteste usor si straluceste ca sa fie gasit noaptea.
    /// </summary>
    public class Pickup : Interactable
    {
        public string Item = "scandura";
        public string DisplayName = "scandura";
        public int Count = 1;
        public bool Float = true;
        public UnityEvent OnPicked;

        Vector3 _origin;

        void Start() => _origin = transform.position;

        public override string CurrentPrompt => $"Ia {DisplayName}";

        public override void Interact(GameObject player)
        {
            var inv = player.GetComponent<Furtuna.Player.Inventory>();
            if (inv == null) return;
            inv.Add(Item, Count);
            Furtuna.Atmosfera.Sunete.Obiect(transform.position, Item);
            OnPicked?.Invoke();
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (!Float) return;
            transform.position = _origin + Vector3.up * (Mathf.Sin(Time.time * 1.6f) * 0.05f);
            transform.Rotate(0f, 25f * Time.deltaTime, 0f, Space.World);
        }
    }
}
