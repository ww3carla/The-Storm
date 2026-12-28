using UnityEngine;
using UnityEngine.Events;

namespace Furtuna.Interactiuni
{
    /// <summary>
    /// Dialog cu un personaj: E porneste si avanseaza replicile (subtitrari jos pe ecran).
    /// Personajul se intoarce spre Andrei si porneste animatia de vorbit (parametrul "Talking").
    /// OnFinished = ce se intampla dupa ultima replica (ex. primesti lanterna, porneste o misiune).
    /// </summary>
    public class NpcDialogue : Interactable
    {
        public string SpeakerName = "Vasile";
        [TextArea(2, 4)] public string[] Lines;
        public Animator Animator;
        public float TurnSpeed = 240f;
        public bool Repeatable = true;
        [Tooltip("Obiect primit la finalul dialogului (ex. \"lanterna\"), o singura data")]
        public string GiveItem = "";
        public UnityEvent OnFinished;
        bool _given;

        [Header("Alegere (optional): dupa ultima replica, Y = Da, N = Nu")]
        public string ChoiceQuestion = "";
        public UnityEvent OnYes, OnNo;
        bool _choosing;
        GameObject _chooser;

        /// <summary>Schimba replicile (folosit de poveste cand personajul are ceva nou de spus).</summary>
        public void SetLines(string[] lines, string give = "", string question = "")
        {
            Lines = lines;
            GiveItem = give;
            _given = false;
            _done = false;
            ChoiceQuestion = question;
            if (_index >= Lines.Length) { _index = -1; _choosing = false; SetTalking(false); }
        }

        int _index = -1;
        bool _done;
        Transform _player;
        GUIStyle _name, _text;

        static readonly int TalkingId = Animator.StringToHash("Talking");

        public bool IsTalking => _index >= 0;

        public override bool CanInteract => base.CanInteract && (Repeatable || !_done) && Lines != null && Lines.Length > 0;
        public override string CurrentPrompt => IsTalking ? "Continua" : $"Vorbeste cu {SpeakerName}";

        public override void Interact(GameObject player)
        {
            if (_choosing) return;
            _player = player.transform;
            _index++;
            if (_index >= Lines.Length && !string.IsNullOrEmpty(ChoiceQuestion))
            {
                _index = Lines.Length - 1; // ramane ultima replica pe ecran
                _choosing = true;
                _chooser = player;
                return;
            }
            if (_index >= Lines.Length)
            {
                _index = -1;
                _done = true;
                SetTalking(false);
                if (!_given && !string.IsNullOrEmpty(GiveItem))
                {
                    var inv = player.GetComponent<Furtuna.Player.Inventory>();
                    if (inv != null) { inv.Add(GiveItem); _given = true; }
                }
                OnFinished?.Invoke();
                return;
            }
            SetTalking(true);
        }

        /// <summary>Inchide dialogul de pe ecran (ex. cand incepe o scena).</summary>
        public void EndConversation()
        {
            if (_index < 0 && !_choosing) return;
            _index = -1; _choosing = false; SetTalking(false);
        }

        void SetTalking(bool on)
        {
            if (Animator != null && HasParam(Animator, "Talking")) Animator.SetBool(TalkingId, on);
        }

        static bool HasParam(Animator a, string name)
        {
            foreach (var p in a.parameters) if (p.name == name) return true;
            return false;
        }

        void Choose(bool yes)
        {
            _choosing = false;
            _index = -1;
            _done = true;
            SetTalking(false);
            var player = _chooser;
            if (yes) OnYes?.Invoke(); else OnNo?.Invoke();
            if (!_given && !string.IsNullOrEmpty(GiveItem) && player != null)
            {
                var inv = player.GetComponent<Furtuna.Player.Inventory>();
                if (inv != null) { inv.Add(GiveItem); _given = true; }
            }
            OnFinished?.Invoke();
        }

        void Update()
        {
            if (_choosing)
            {
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.yKey.wasPressedThisFrame) { Choose(true); return; }
                if (kb != null && kb.nKey.wasPressedThisFrame) { Choose(false); return; }
#endif
            }
            if (!IsTalking || _player == null) return;
            // Daca Andrei pleaca, dialogul se opreste
            if (Vector3.Distance(_player.position, transform.position) > 6f) { _index = -1; _choosing = false; SetTalking(false); return; }
            Vector3 dir = _player.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), TurnSpeed * Time.deltaTime);
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (!IsTalking || Lines == null || _index >= Lines.Length) return;
            if (_name == null)
            {
                _name = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _text = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperCenter, wordWrap = true };
            }
            float w = Mathf.Min(900f, Furtuna.UI.Ui.W - 80f);
            var box = new Rect((Furtuna.UI.Ui.W - w) / 2f, Furtuna.UI.Ui.H - 190f, w, 120f);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            _name.normal.textColor = new Color(1f, 0.8f, 0.45f);
            GUI.Label(new Rect(box.x, box.y + 6, box.width, 28), SpeakerName, _name);
            _text.normal.textColor = new Color(0.95f, 0.93f, 0.88f);
            GUI.Label(new Rect(box.x + 20, box.y + 38, box.width - 40, box.height - 40), Lines[_index], _text);
            if (_choosing)
            {
                _name.normal.textColor = new Color(1f, 0.95f, 0.6f);
                GUI.Label(new Rect(box.x, box.y + box.height + 4, box.width, 30), $"{ChoiceQuestion}     [Y] Da     [N] Nu", _name);
            }
        }
    }
}
