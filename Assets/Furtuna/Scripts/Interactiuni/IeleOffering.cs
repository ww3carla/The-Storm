using Furtuna.Joc;
using UnityEngine;

namespace Furtuna.Interactiuni
{
    /// <summary>
    /// Masa ielelor (un butuc in poiana). Cu E pui pe ea painea si vinul luate din coliba Ilincai:
    /// ielele se strang sa manance si nu te mai simt. Trebuie sa ajungi la ea fara sa te prinda.
    /// </summary>
    public class IeleOffering : Interactable
    {
        public IeleGuard Guard;
        [Tooltip("Painea si vinul de pe masa: apar cand pui ofranda")]
        public GameObject PlacedVisual;

        void Start()
        {
            if (PlacedVisual != null) PlacedVisual.SetActive(false);
        }

        bool HasItem(GameObject player)
        {
            var inv = player != null ? player.GetComponent<Furtuna.Player.Inventory>() : null;
            return inv != null && Guard != null && inv.Has(Guard.OfferingItem);
        }

        public override bool CanInteract => base.CanInteract && Guard != null && !Guard.OfferingPlaced
            && Story.I != null && Story.I.RitualStarted && !Story.I.IeleDone;

        public override string CurrentPrompt => HasItem(GameObject.FindWithTag("Player"))
            ? "Pune painea si vinul pe masa ielelor"
            : "Masa ielelor (o ofranda le-ar tine ocupate)";

        public override void Interact(GameObject player)
        {
            if (!CanInteract || !HasItem(player)) return;
            player.GetComponent<Furtuna.Player.Inventory>().Remove(Guard.OfferingItem);
            if (PlacedVisual != null) PlacedVisual.SetActive(true);
            Guard.PlaceOffering();
        }
    }
}
