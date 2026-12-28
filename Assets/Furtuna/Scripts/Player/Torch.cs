using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Torta din mana lui Andrei (o primeste de la padurar). Tasta X o stinge / aprinde.
    /// Aprinsa: lupii fug de ea, tine de cald in ploaie. Ielele o vad ca pe lanterna.
    /// </summary>
    public class Torch : MonoBehaviour
    {
        public GameObject Fire;
        public bool IsLit = true;

        void Start() => Apply();

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.xKey.wasPressedThisFrame) { IsLit = !IsLit; Apply(); }
#endif
        }

        public void SetLit(bool lit) { IsLit = lit; Apply(); }

        void Apply()
        {
            if (Fire != null) Fire.SetActive(IsLit);
        }

        /// <summary>Andrei are torta si e aprinsa (pentru iele, lupi, frig).</summary>
        public static bool PlayerTorchLit(GameObject player)
        {
            var t = player != null ? player.GetComponentInChildren<Torch>() : null;
            return t != null && t.isActiveAndEnabled && t.IsLit;
        }
    }
}
