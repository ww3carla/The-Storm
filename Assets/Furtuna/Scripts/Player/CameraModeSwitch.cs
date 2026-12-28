using Furtuna.UI;
using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Tasta V: comuta intre camera lui Andrei (persoana a treia) si camera libera de zbor
    /// (utila la prezentare, ca sa arati lumea de sus).
    /// </summary>
    public class CameraModeSwitch : MonoBehaviour
    {
        public ThirdPersonCamera PlayerCamera;
        public FreeFlyCamera FlyCamera;
        public PlayerController Player;

        void Start() => SetFly(false);

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame) SetFly(!FlyCamera.enabled);
#endif
        }

        void SetFly(bool fly)
        {
            if (FlyCamera != null) FlyCamera.enabled = fly;
            if (PlayerCamera != null) PlayerCamera.enabled = !fly;
            if (Player != null) Player.InputEnabled = !fly;
        }
    }
}
