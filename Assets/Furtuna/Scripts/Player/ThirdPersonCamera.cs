using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Camera la persoana a treia: se roteste cu mouse-ul in jurul lui Andrei,
    /// rotita = zoom. Daca intre camera si Andrei e un perete sau un copac, camera se apropie.
    /// Esc elibereaza cursorul, click il prinde din nou.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform Target;
        public Vector3 PivotOffset = new Vector3(0f, 1.6f, 0f);
        public float Distance = 3.6f;
        public Vector2 DistanceRange = new Vector2(1.4f, 7f);
        public float ShoulderOffset = 0.35f;
        public float Sensitivity = 0.12f;
        public Vector2 PitchRange = new Vector2(-35f, 70f);
        public float CollisionRadius = 0.25f;
        public LayerMask CollisionMask = ~0;
        public float FollowSmoothing = 18f;

        float _yaw, _pitch = 12f;
        float _currentDistance;
        Vector3 _pivot;

        void OnEnable()
        {
            if (Target != null) { _yaw = Target.eulerAngles.y; _pivot = Target.position + PivotOffset; }
            _currentDistance = Distance;
            LockCursor(true);
        }

        void OnDisable() => LockCursor(false);

        static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void LateUpdate()
        {
            if (Target == null) return;
#if ENABLE_INPUT_SYSTEM
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) LockCursor(false);
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !Furtuna.UI.Ui.MenuOpen) LockCursor(true);
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 d = mouse.delta.ReadValue();
                _yaw += d.x * Sensitivity;
                _pitch = Mathf.Clamp(_pitch - d.y * Sensitivity, PitchRange.x, PitchRange.y);
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Distance = Mathf.Clamp(Distance - Mathf.Sign(scroll) * 0.4f, DistanceRange.x, DistanceRange.y);
            }
#endif
            // Pivotul urmareste capul lui Andrei, putin netezit
            Vector3 targetPivot = Target.position + PivotOffset;
            _pivot = Vector3.Lerp(_pivot, targetPivot, 1f - Mathf.Exp(-FollowSmoothing * Time.deltaTime));

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 shoulder = rot * Vector3.right * ShoulderOffset;
            Vector3 origin = _pivot + shoulder;
            Vector3 back = rot * Vector3.back;

            // Coliziunea camerei: se apropie daca loveste ceva
            float wanted = Distance;
            if (Physics.SphereCast(origin, CollisionRadius, back, out var hit, Distance, CollisionMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(hit.distance - 0.05f, 0.3f);
            _currentDistance = wanted < _currentDistance ? wanted : Mathf.Lerp(_currentDistance, wanted, 1f - Mathf.Exp(-6f * Time.deltaTime));

            transform.SetPositionAndRotation(origin + back * _currentDistance, rot);
        }
    }
}
