using UnityEngine;
using UnityEngine.Events;

namespace Furtuna.Interactiuni
{
    /// <summary>
    /// Locul de pescuit de pe capatul pontonului. Ai nevoie de undita (de la Mos Toma).
    /// E = arunci undita. Astepti pana pluta se scufunda si apare "TRAGE!", apoi apesi E repede.
    /// Prea devreme sau prea tarziu: pestele scapa. Fiecare peste prins intra in inventar.
    /// </summary>
    public class FishingSpot : Interactable
    {
        public string RodItem = "undita";
        public string FishItem = "peste";
        public int FishNeeded = 3;
        public Vector2 WaitRange = new Vector2(2.5f, 7f);
        [Tooltip("Cat timp (s) ai sa tragi dupa ce musca pestele")]
        public float BiteWindow = 0.75f;
        public Transform Bobber;
        public UnityEvent OnFishCaught;

        [Header("Undita in mana lui Andrei")]
        public Material RodMaterial;
        public Material HandleMaterial;
        public Material LineMaterial;
        public float RodLength = 2.3f;
        [Tooltip("Cat dureaza aruncarea (s): undita se ridica, apoi pluta zboara pana pe apa")]
        public float CastSeconds = 0.9f;

        enum State { Idle, Waiting, Bite }
        State _state;
        float _biteAt, _biteEnd;
        GameObject _player;
        Vector3 _bobberRest;
        GUIStyle _big;

        // Animatia unditei: 0 = in repaus, cast = aruncare, jerk = smucitura la tras
        Transform _rod, _rodTip, _hand;
        LineRenderer _line;
        float _castStart = -10f, _jerkStart = -10f, _hideAt = -1f;
        bool _rodShown;

        public bool IsFishing => _state != State.Idle;

        public override bool CanInteract => base.CanInteract;

        public override string CurrentPrompt
        {
            get
            {
                if (!HasRod()) return "Iti trebuie o undita (vorbeste cu Mos Toma)";
                switch (_state)
                {
                    case State.Waiting: return "Asteapta sa muste...";
                    case State.Bite: return "TRAGE! (E)";
                    default: return "Arunca undita (E)";
                }
            }
        }

        bool HasRod()
        {
            var p = _player != null ? _player : GameObject.FindWithTag("Player");
            var inv = p != null ? p.GetComponent<Furtuna.Player.Inventory>() : null;
            return inv != null && inv.Count(RodItem) > 0;
        }

        void Start()
        {
            if (Bobber != null) { _bobberRest = Bobber.position; Bobber.gameObject.SetActive(false); }
        }

        public override void Interact(GameObject player)
        {
            _player = player;
            if (!HasRod())
            {
                Furtuna.Joc.Story.I?.Say("", "Iti trebuie o undita. Mos Toma, pescarul de pe mal, are una.", 3f);
                return;
            }
            switch (_state)
            {
                case State.Idle:
                    _state = State.Waiting;
                    _biteAt = Time.time + CastSeconds + Random.Range(WaitRange.x, WaitRange.y);
                    _castStart = Time.time;
                    _hideAt = -1f;
                    ShowRod(true);
                    // Andrei se intoarce spre apa
                    if (Bobber != null)
                    {
                        Bobber.gameObject.SetActive(true);
                        Vector3 look = _bobberRest - player.transform.position; look.y = 0f;
                        if (look.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(look);
                    }
                    break;
                case State.Waiting:
                    Furtuna.Joc.Story.I?.Say("", "Prea devreme! Pestele s-a speriat.", 2f);
                    Reset();
                    break;
                case State.Bite:
                    var inv = player.GetComponent<Furtuna.Player.Inventory>();
                    if (inv != null) inv.Add(FishItem);
                    int n = inv != null ? inv.Count(FishItem) : 0;
                    Furtuna.Joc.Story.I?.Say("", n >= FishNeeded ? $"Ai prins un peste! ({n}/{FishNeeded}) Du-i la Mos Toma." : $"Ai prins un peste! ({n}/{FishNeeded})", 2.5f);
                    OnFishCaught?.Invoke();
                    _jerkStart = Time.time;
                    Reset();
                    break;
            }
        }

        void Reset()
        {
            _state = State.Idle;
            if (Bobber != null) { Bobber.position = _bobberRest; Bobber.gameObject.SetActive(false); }
            _hideAt = Time.time + 0.6f; // undita mai sta putin in mana (smucitura), apoi dispare
        }

        // ---------------------------------------------------------------- undita vizibila

        void BuildRod()
        {
            if (_rod != null) return;
            _rod = new GameObject("Undita_in_mana").transform;
            // maner (0.35 m) si bat (restul), de-a lungul axei +Z
            AddPiece(_rod, "Maner", 0.0f, 0.35f, 0.032f, HandleMaterial != null ? HandleMaterial : RodMaterial);
            AddPiece(_rod, "Bat", 0.35f, RodLength - 0.35f, 0.016f, RodMaterial);
            _rodTip = new GameObject("Varf").transform;
            _rodTip.SetParent(_rod, false);
            _rodTip.localPosition = new Vector3(0f, 0f, RodLength);
            var lgo = new GameObject("Fir");
            lgo.transform.SetParent(_rod, false);
            _line = lgo.AddComponent<LineRenderer>();
            _line.positionCount = 14;
            _line.useWorldSpace = true;
            _line.widthMultiplier = 0.006f;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (LineMaterial != null) _line.sharedMaterial = LineMaterial;
            _rod.gameObject.SetActive(false);
        }

        static void AddPiece(Transform parent, string name, float from, float length, float radius, Material m)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = name;
            Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // cilindrul e pe Y: il culcam pe Z
            c.transform.localPosition = new Vector3(0f, 0f, from + length * 0.5f);
            c.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            var r = c.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (m != null) r.sharedMaterial = m;
        }

        void ShowRod(bool on)
        {
            if (on) BuildRod();
            if (_rod == null) return;
            _rodShown = on;
            _rod.gameObject.SetActive(on);
            if (on && _player != null)
            {
                var anim = _player.GetComponentInChildren<Animator>();
                _hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            }
        }

        /// <summary>Unghiul unditei fata de orizontala (grade): repaus 35, ridicata in spate la aruncare, aplecata cand musca.</summary>
        float RodPitch(out float bobberFlight)
        {
            bobberFlight = 1f;
            float t = Time.time - _castStart;
            if (t < CastSeconds)
            {
                float k = t / CastSeconds;
                if (k < 0.4f) { bobberFlight = 0f; return Mathf.Lerp(35f, 105f, Smooth(k / 0.4f)); }   // ridici undita peste umar
                bobberFlight = Smooth((k - 0.4f) / 0.6f);
                return Mathf.Lerp(105f, 20f, Smooth(Mathf.Min(1f, (k - 0.4f) / 0.3f)));            // o arunci inainte
            }
            float j = Time.time - _jerkStart;
            if (j < 0.6f) return Mathf.Lerp(75f, 40f, j / 0.6f);                                     // smucitura la tras
            if (_state == State.Bite) return 8f + 4f * Mathf.Sin(Time.time * 30f);                  // pestele trage de fir
            return 25f;
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void LateUpdate()
        {
            if (_rod == null || !_rodShown || _player == null) return;
            if (_state == State.Idle && _hideAt > 0f && Time.time > _hideAt) { ShowRod(false); return; }

            float flight;
            float pitch = RodPitch(out flight);
            Vector3 fwd = _player.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 grip = _hand != null ? _hand.position : _player.transform.position + Vector3.up * 1.1f + _player.transform.right * 0.25f + fwd * 0.3f;
            Vector3 dir = Quaternion.AngleAxis(-pitch, _player.transform.right) * fwd;
            _rod.SetPositionAndRotation(grip, Quaternion.LookRotation(dir, Vector3.up));

            // Firul: de la varf la pluta (cu pluta in zbor la aruncare), cu putina curbura
            Vector3 tip = _rodTip.position;
            bool bobberOut = _state != State.Idle && Bobber != null;
            Vector3 end = tip + Vector3.down * 0.6f;
            if (bobberOut)
            {
                Vector3 target = Bobber.position;
                Vector3 p = Vector3.Lerp(tip, target, flight) + Vector3.up * (Mathf.Sin(flight * Mathf.PI) * 2.2f);
                if (flight < 1f) Bobber.position = p;
                end = flight < 1f ? p : Bobber.position;
            }
            _line.enabled = true;
            float sag = bobberOut && flight >= 1f ? 0.35f : 0.05f;
            for (int i = 0; i < _line.positionCount; i++)
            {
                float u = i / (float)(_line.positionCount - 1);
                _line.SetPosition(i, Vector3.Lerp(tip, end, u) + Vector3.down * (sag * 4f * u * (1f - u)));
            }
        }

        void Update()
        {
            if (_state == State.Idle) return;
            // daca jucatorul pleaca de pe ponton, pescuitul se opreste
            if (_player != null && Vector3.Distance(_player.transform.position, transform.position) > 6f) { Reset(); return; }

            if (_state == State.Waiting && Time.time >= _biteAt) { _state = State.Bite; _biteEnd = Time.time + BiteWindow; }
            else if (_state == State.Bite && Time.time > _biteEnd)
            {
                Furtuna.Joc.Story.I?.Say("", "Prea tarziu... pestele a furat momeala.", 2f);
                Reset();
                return;
            }
            if (Bobber != null)
            {
                float bob = _state == State.Bite ? -0.12f + 0.05f * Mathf.Sin(Time.time * 30f) : 0.02f * Mathf.Sin(Time.time * 2.5f);
                Bobber.position = _bobberRest + Vector3.up * bob;
            }
        }

        void OnGUI()
        {
            if (_state != State.Bite) return;
            Furtuna.UI.Ui.Begin();
            if (_big == null) _big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _big.normal.textColor = new Color(0, 0, 0, 0.8f);
            var r = new Rect(0, Furtuna.UI.Ui.H * 0.38f, Furtuna.UI.Ui.W, 50);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), "TRAGE!  (E)", _big);
            _big.normal.textColor = new Color(1f, 0.85f, 0.3f);
            GUI.Label(r, "TRAGE!  (E)", _big);
        }
    }
}
