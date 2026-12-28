using UnityEngine;

namespace Furtuna.UI
{
    /// <summary>
    /// Camera libera pentru explorarea lumii (pana avem personajul).
    /// Click dreapta tinut + mouse = privesti in jur. W A S D sau sagetile = mers,
    /// Q / E = jos / sus, Shift = repede, rotita mouse-ului = viteza.
    /// </summary>
    public class FreeFlyCamera : MonoBehaviour
    {
        public float Speed = 8f;
        public float FastMultiplier = 4f;
        public float LookSensitivity = 0.15f;
        public bool KeepAboveGround = true;

        float _yaw, _pitch;

        void OnEnable()
        {
            var e = transform.eulerAngles;
            _yaw = e.y;
            _pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (kb == null || mouse == null) return;

            bool looking = mouse.rightButton.isPressed;
            Cursor.lockState = looking ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !looking;
            if (looking)
            {
                Vector2 d = mouse.delta.ReadValue();
                _yaw += d.x * LookSensitivity;
                _pitch = Mathf.Clamp(_pitch - d.y * LookSensitivity, -85f, 85f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) Speed = Mathf.Clamp(Speed * (scroll > 0 ? 1.15f : 0.87f), 1f, 60f);

            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move += Vector3.forward;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move += Vector3.back;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move += Vector3.left;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move += Vector3.right;
            if (kb.eKey.isPressed) move += Vector3.up;
            if (kb.qKey.isPressed) move += Vector3.down;

            float speed = Speed * (kb.leftShiftKey.isPressed ? FastMultiplier : 1f);
            Vector3 delta = transform.TransformDirection(new Vector3(move.x, 0f, move.z)) + Vector3.up * move.y;
            transform.position += delta * speed * Time.deltaTime;

            if (KeepAboveGround && Terrain.activeTerrain != null)
            {
                var p = transform.position;
                float ground = Terrain.activeTerrain.SampleHeight(p) + Terrain.activeTerrain.transform.position.y + 0.5f;
                if (p.y < ground) transform.position = new Vector3(p.x, ground, p.z);
            }
#endif
        }
    }
}
