using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Controlul lui Andrei: sagetile (sau W A S D) = mers, Shift = alergare, Space = saritura.
    /// Directia de mers e relativa la camera. Coliziunile le face CharacterController:
    /// Andrei nu poate trece prin copaci, pietre sau pereti.
    /// Animatorul (daca exista) primeste parametrii Speed, Grounded, Jump, FallSpeed.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Viteza (controlabila)")]
        public float WalkSpeed = 2.8f;
        public float RunSpeed = 6.5f;
        [Tooltip("Multiplicatorul ales cu tastele 1-4")]
        public float SpeedMultiplier = 1f;
        public float[] SpeedPresets = { 0.7f, 1f, 1.5f, 2f };
        public string[] SpeedNames = { "incet", "normal", "rapid", "foarte rapid" };
        public float Acceleration = 10f;
        public float TurnSpeed = 720f;

        [Header("Saritura si gravitatie")]
        public float JumpHeight = 1.1f;
        public float Gravity = -20f;

        [Header("Cazaturi")]
        [Tooltip("De la ce inaltime (m) incepe sa doara o cazatura")]
        public float SafeFall = 3.5f;
        [Tooltip("De la ce inaltime (m) cazatura e mortala")]
        public float DeadlyFall = 9f;

        [Header("Energie (alergarea o consuma)")]
        public float MaxStamina = 6f;
        public float StaminaRegen = 1.2f;

        public Transform CameraTransform;
        public Animator Animator;
        public bool InputEnabled = true;
        [Tooltip("Vant / forte din poveste care impiung jucatorul (m/s), adaugate la miscare")]
        public Vector3 ExternalPush;

        public float Stamina { get; private set; }
        public float CurrentSpeed { get; private set; }
        public bool IsGrounded => _cc.isGrounded;
        public bool IsRunning { get; private set; }

        CharacterController _cc;
        Vector3 _velocity;     // viteza orizontala curenta
        float _verticalSpeed;
        bool _exhausted;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int JumpId = Animator.StringToHash("Jump");
        static readonly int FallId = Animator.StringToHash("FallSpeed");

        PlayerHealth _health;
        Vector3 _impulse;
        bool _wasGrounded = true;
        float _peakY;

        /// <summary>Impinge jucatorul (ex. muscatura lupului).</summary>
        public void AddImpulse(Vector3 velocity)
        {
            _impulse += new Vector3(velocity.x, 0f, velocity.z);
            if (velocity.y > 0f && _cc.isGrounded) _verticalSpeed = velocity.y;
        }

        void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _cc = GetComponent<CharacterController>();
            Stamina = MaxStamina;
            if (CameraTransform == null && Camera.main != null) CameraTransform = Camera.main.transform;
        }

        void Update()
        {
            Vector2 input = Vector2.zero;
            bool runHeld = false, jumpPressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (InputEnabled && kb != null)
            {
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) input.y += 1f;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) input.y -= 1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) input.x += 1f;
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) input.x -= 1f;
                runHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SetSpeedPreset(0);
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SetSpeedPreset(1);
                if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SetSpeedPreset(2);
                if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SetSpeedPreset(3);
            }
#endif
            input = Vector2.ClampMagnitude(input, 1f);

            // Directia relativa la camera (doar pe orizontala)
            Vector3 fwd = CameraTransform != null ? CameraTransform.forward : transform.forward;
            fwd.y = 0f; fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 wish = fwd * input.y + right * input.x;

            // Alergarea consuma energie; cand se termina, Andrei merge pana se odihneste putin
            IsRunning = runHeld && wish.sqrMagnitude > 0.01f && !_exhausted;
            if (IsRunning) { Stamina -= Time.deltaTime; if (Stamina <= 0f) { Stamina = 0f; _exhausted = true; } }
            else { Stamina = Mathf.Min(MaxStamina, Stamina + StaminaRegen * Time.deltaTime); if (_exhausted && Stamina > MaxStamina * 0.35f) _exhausted = false; }

            float injured = _health != null ? _health.SpeedFactor : 1f; // ranit = mai incet
            float target = (IsRunning ? RunSpeed : WalkSpeed) * SpeedMultiplier * injured;
            Vector3 targetVel = wish * target;
            float accel = _cc.isGrounded ? Acceleration : Acceleration * 0.25f;
            _velocity = Vector3.MoveTowards(_velocity, targetVel, accel * target * Time.deltaTime);
            CurrentSpeed = _velocity.magnitude;

            if (wish.sqrMagnitude > 0.01f)
            {
                var look = Quaternion.LookRotation(wish, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, TurnSpeed * Time.deltaTime);
            }

            // Saritura si gravitatia
            if (_cc.isGrounded)
            {
                if (_verticalSpeed < 0f) _verticalSpeed = -2f; // il tine lipit de pante
                if (jumpPressed)
                {
                    _verticalSpeed = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                    if (Animator != null) Animator.SetTrigger(JumpId);
                }
            }
            _verticalSpeed += Gravity * Time.deltaTime;

            _impulse = Vector3.MoveTowards(_impulse, Vector3.zero, 12f * Time.deltaTime);
            _cc.Move((_velocity + _impulse + ExternalPush + Vector3.up * _verticalSpeed) * Time.deltaTime);
            CheckFall();

            if (Animator != null)
            {
                // Animatia ruleaza mai repede odata cu viteza, ca picioarele sa nu alunece
                Animator.speed = _cc.isGrounded ? SpeedMultiplier : 1f;
                Animator.SetFloat(SpeedId, CurrentSpeed / SpeedMultiplier, 0.1f, Time.deltaTime);
                Animator.SetBool(GroundedId, _cc.isGrounded);
                Animator.SetFloat(FallId, _verticalSpeed);
            }
        }

        /// <summary>Cazaturile: de la SafeFall in sus doare, de la DeadlyFall e mortala.</summary>
        void CheckFall()
        {
            float y = transform.position.y;
            bool grounded = _cc.isGrounded;
            if (!grounded)
            {
                if (_wasGrounded) _peakY = y;
                else _peakY = Mathf.Max(_peakY, y);
            }
            else if (!_wasGrounded)
            {
                float fall = _peakY - y;
                if (fall > SafeFall && _health != null)
                {
                    if (fall >= DeadlyFall) _health.TakeDamage(_health.Max + 1f, "Ai cazut de pe stanca...");
                    else _health.TakeDamage(Mathf.Lerp(15f, 85f, (fall - SafeFall) / (DeadlyFall - SafeFall)), "Ai cazut de pe stanca...");
                }
            }
            _wasGrounded = grounded;
        }

        float _speedMsgTime = -10f;
        GUIStyle _hud;

        public void SetSpeedPreset(int i)
        {
            if (i < 0 || i >= SpeedPresets.Length) return;
            SpeedMultiplier = SpeedPresets[i];
            _speedMsgTime = Time.time;
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (_hud == null) _hud = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            // Mesajul de viteza (2 secunde dupa ce se apasa 1-4)
            float age = Time.time - _speedMsgTime;
            if (age < 2f)
            {
                int idx = System.Array.IndexOf(SpeedPresets, SpeedMultiplier);
                string name = idx >= 0 && idx < SpeedNames.Length ? SpeedNames[idx] : "";
                string t = $"Viteza: {name} (x{SpeedMultiplier:0.#})";
                float a = Mathf.Clamp01(2f - age);
                var r = new Rect(0, Furtuna.UI.Ui.H * 0.18f, Furtuna.UI.Ui.W, 30);
                _hud.normal.textColor = new Color(0, 0, 0, a);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), t, _hud);
                _hud.normal.textColor = new Color(1f, 0.93f, 0.8f, a);
                GUI.Label(r, t, _hud);
            }

            // Bara de energie: apare doar cand nu e plina
            if (Stamina < MaxStamina - 0.01f)
            {
                float w = 220f, h = 8f;
                float x = (Furtuna.UI.Ui.W - w) / 2f, y = Furtuna.UI.Ui.H - 46f;
                GUI.color = new Color(0f, 0f, 0f, 0.5f);
                GUI.DrawTexture(new Rect(x - 2, y - 2, w + 4, h + 4), Texture2D.whiteTexture);
                GUI.color = _exhausted ? new Color(0.9f, 0.35f, 0.3f, 0.9f) : new Color(0.95f, 0.85f, 0.55f, 0.9f);
                GUI.DrawTexture(new Rect(x, y, w * Stamina / MaxStamina, h), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        /// <summary>Muta jucatorul instant (puncte de salvare, scene).</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _cc.enabled = true;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
            _wasGrounded = true;
            _peakY = position.y;
        }
    }
}
