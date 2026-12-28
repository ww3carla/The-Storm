using UnityEngine;

namespace Furtuna.Interactiuni
{
    /// <summary>
    /// Baza pentru tot ce poate fi folosit cu tasta E (usi, foc, obiecte de adunat, personaje).
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        [Tooltip("Ce scrie pe ecran, ex. \"Deschide usa\"")]
        public string Prompt = "Foloseste";

        public virtual bool CanInteract => isActiveAndEnabled;
        public virtual string CurrentPrompt => Prompt;
        public abstract void Interact(GameObject player);
    }
}
