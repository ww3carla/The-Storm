using System.Collections;
using Furtuna.Atmosfera;
using Furtuna.Player;
using UnityEngine;

namespace Furtuna.Joc
{
    /// <summary>
    /// Obstacolul 1: Andrei e legat de stalp, Ilinca se transforma in vrajitoare si incepe ritualul.
    /// Faza 1: franghiile (A/D pe rand, nu te misca cand te priveste). Apoi lupta: vantul spre lac, umbrele, blestemul final.
    /// Ceaiul otravit face ritualul de doua ori mai rapid; caluțul lui Mihai il face pe Mihai sa ajute.
    /// </summary>
    public class RitualSequence : MonoBehaviour
    {
        [Header("Locuri")]
        public Transform PlayerSpot;
        public Transform WitchSpot;
        public Transform EscapeSpot;

        [Header("Personaje si efecte")]
        public Transform Ilinca;
        public GameObject IlincaModel;
        public GameObject WitchModel;
        public GameObject Candles;
        public Light RitualLight;
        public ParticleSystem Smoke;
        public Dissolve Mihai;

        [Header("Dificultate - franghiile")]
        public float RitualSecondsNormal = 22f;
        public float RitualSecondsTea = 14f;
        public float PressStrength = 0.06f;
        public float RopeDecay = 0.16f;
        public float MihaiPauseSeconds = 5f;
        [Tooltip("Cand vrajitoarea te priveste, nu ai voie sa te zbati")]
        public float GazeSeconds = 1.3f;

        [Header("Dificultate - lupta cu vrajitoarea")]
        public float WindSeconds = 10f;
        public float WindStrength = 3.4f;
        public float ShadowSeconds = 14f;
        public float ShadowSpeed = 4.2f;
        public float ShadowDamage = 18f;
        public int SpellKeys = 5;
        public float SpellSeconds = 6f;
        public float SpellDamage = 25f;

        enum Phase { None, Ropes, Wind, Shadows, Spell }
        Phase _phase;
        public bool Running { get { return _phase != Phase.None; } }
        float _ritual, _ropes, _phaseEnd, _gazeUntil, _nextGaze, _spellEnd;
        bool _mihaiHelping, _lastLeft, _hasLast;
        string _spell = ""; int _spellIndex;
        GUIStyle _label, _big;
        PlayerController _pc;
        PlayerHealth _hp;
        readonly System.Collections.Generic.List<Transform> _shadows = new System.Collections.Generic.List<Transform>();
        Material _shadowMat;

        public void Begin(bool drankTea) { Begin(drankTea, false); }

        /// <summary>
        /// Porneste ritualul. drankTea: dupa ceaiul otravit (mai rapid).
        /// byKey: Andrei a luat cheia cabanei lui Grigore, iar Ilinca l-a tras la stalp prin vraja.
        /// </summary>
        public void Begin(bool drankTea, bool byKey)
        {
            if (Story.I.RitualStarted) return;
            Story.I.RitualStarted = true;
            StartCoroutine(Run(drankTea, byKey));
        }

        IEnumerator Run(bool drankTea, bool byKey)
        {
            var player = GameObject.FindWithTag("Player");
            _pc = player.GetComponent<PlayerController>();
            _hp = player.GetComponent<PlayerHealth>();
            var safety = player.GetComponent<PlayerSafety>();
            var lantern = player.GetComponent<Lantern>();
            _pc.InputEnabled = false;
            if (lantern != null) lantern.SetOn(false);
            Story.I.StartStorm();

            string msg = drankTea ? "Ceaiul... totul se invarte..."
                : byKey ? "Un vartej de frunze si ceata te ridica de la pamant..."
                : "Lupii te-au incercuit pe malul lacului...";
            Vector3 face = WitchSpot.position - PlayerSpot.position; face.y = 0f;
            yield return safety.FadeTeleport(PlayerSpot.position, Quaternion.LookRotation(face), msg, 2.2f);
            Story.I.StartChapter("Capitolul 2: Ritualul", PlayerSpot.position, Quaternion.LookRotation(face));

            // Ilinca apare in fata stalpului
            Ilinca.gameObject.SetActive(true);
            Ilinca.SetPositionAndRotation(WitchSpot.position, Quaternion.LookRotation(-face));
            if (IlincaModel != null) IlincaModel.SetActive(true);
            if (WitchModel != null) WitchModel.SetActive(false);
            // Dialogul de dinaintea ritualului: fiecare replica asteapta E, ca nimic sa nu se suprapuna
            foreach (var npc in FindObjectsByType<Furtuna.Interactiuni.NpcDialogue>(FindObjectsSortMode.None)) npc.EndConversation();
            Story.I.ClearSubtitles();
            Story.I.SetObjective("Asculta-o pe Ilinca (E)");
            if (byKey)
            {
                yield return Story.I.SayAndWait("Baba Ilinca", "Cheia lui Grigore... Ai pus mana pe cheia barbatului meu, hotule!");
                yield return Story.I.SayAndWait("Baba Ilinca", "Cabana de pe deal e a lui. Nimeni nu intra acolo fara voia mea.");
            }
            else
                yield return Story.I.SayAndWait("Baba Ilinca", drankTea
                    ? "Ce baiat cuminte... ai baut tot ceaiul. Acum nu-ti mai simti nici mainile, nici picioarele."
                    : "Credeai ca scapi de mine, flacaule? Lupii mei te-au adus inapoi.");
            yield return Story.I.SayAndWait("Baba Ilinca", "Treizeci de ani am asteptat noaptea asta... Mi-a luat lacul barbatul, mi-a luat padurea copilul.");
            yield return Story.I.SayAndWait("Baba Ilinca", "In noaptea asta, sufletul tau il aduce inapoi pe Mihai al meu.");

            // Morfismul: batrana se transforma in vrajitoare
            if (Smoke != null) { Smoke.transform.position = WitchSpot.position + Vector3.up; Smoke.Play(); Furtuna.Atmosfera.Sunete.VrajaRitual(WitchSpot.position); }
            yield return new WaitForSeconds(0.6f);
            if (IlincaModel != null) IlincaModel.SetActive(false);
            if (WitchModel != null) WitchModel.SetActive(true);
            if (Candles != null) Candles.SetActive(true);
            yield return new WaitForSeconds(0.8f);
            yield return Story.I.SayAndWait("Vrajitoarea", "Mihai, puiul mamei... in noaptea asta te intorci!");
            yield return Story.I.SayAndWait("", "Esti legat de stalp. Rupe franghiile apasand pe rand A si D (sau sagetile). Cand scrie TE PRIVESTE!, nu te misca!   (E = incepe)");
            Story.I.SetObjective("Rupe franghiile: apasa pe rand A si D (stanga, dreapta)!");

            // ---------------- Faza 1: franghiile (A / D pe rand; nu te zbate cand te priveste)
            _phase = Phase.Ropes;
            _ritual = 0f; _ropes = 0f; _hasLast = false;
            float duration = drankTea ? RitualSecondsTea : RitualSecondsNormal;
            float started = Time.time;
            _nextGaze = Time.time + Random.Range(3f, 5f);
            bool mihaiCame = false;
            float pausedUntil = 0f;
            while (_ritual < 1f && _ropes < 1f)
            {
                if (!mihaiCame && Story.I.HasToy && Time.time - started > 3f)
                {
                    mihaiCame = true;
                    _mihaiHelping = true;
                    pausedUntil = Time.time + MihaiPauseSeconds;
                    if (Mihai != null)
                    {
                        Mihai.gameObject.SetActive(true);
                        Mihai.transform.position = PlayerSpot.position + (WitchSpot.position - PlayerSpot.position) * 0.5f + Vector3.Cross(Vector3.up, face.normalized) * 1.5f;
                        Mihai.transform.rotation = Quaternion.LookRotation(WitchSpot.position - Mihai.transform.position);
                        Mihai.Appear();
                    }
                    if (Candles != null) Candles.SetActive(false);
                    Story.I.Say("Mihai", "Mama, lasa-l! Eu nu vreau sa ma intorc...", 4f);
                }
                if (Time.time > pausedUntil) { _mihaiHelping = false; _ritual += Time.deltaTime / duration; }

                // Privirea vrajitoarei: o capcana
                if (Time.time > _nextGaze) { _gazeUntil = Time.time + GazeSeconds; _nextGaze = _gazeUntil + Random.Range(2.5f, 4.5f); }
                bool gaze = Time.time < _gazeUntil;
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    bool left = kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
                    bool right = kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
                    if (left || right)
                    {
                        if (gaze)
                        {
                            _ropes = Mathf.Max(0f, _ropes - 0.18f);
                            _ritual += 0.04f;
                            _gazeUntil = 0f;
                            Story.I.Say("Vrajitoarea", "Te-am vazut! Stai locului!", 2f);
                        }
                        else if (!_hasLast || left != _lastLeft) _ropes += PressStrength; // doar alternand
                        _hasLast = true; _lastLeft = left;
                    }
                }
#endif
                _ropes = Mathf.Max(0f, _ropes - RopeDecay * Time.deltaTime);
                if (RitualLight != null) RitualLight.intensity = Mathf.Lerp(1f, 6f, _ritual) * (0.85f + 0.15f * Mathf.Sin(Time.time * 12f));
                yield return null;
            }
            _phase = Phase.None;

            if (_ropes < 1f)
            {
                Story.I.Finish(Story.Ending.Ritual);
                yield break;
            }

            // ---------------- Andrei e liber, dar vrajitoarea nu renunta
            Story.I.Say("Vrajitoarea", "Crezi ca scapi asa usor?! Vantule, ia-l!", 3f);
            if (Mihai != null && mihaiCame) Mihai.Vanish();
            _pc.InputEnabled = true;
            Story.I.Checkpoint(PlayerSpot.position);

            // Faza 2: vantul te impinge spre lac
            _phase = Phase.Wind;
            _phaseEnd = Time.time + WindSeconds;
            Story.I.SetObjective("Vantul te impinge spre lac! Mergi impotriva lui, departe de apa");
            while (Time.time < _phaseEnd)
            {
                Vector3 toLake = new Vector3(Furtuna.World.WorldLayout.LakeCenter.x, 0f, Furtuna.World.WorldLayout.LakeCenter.y) - _pc.transform.position;
                toLake.y = 0f;
                float gust = 0.75f + 0.45f * Mathf.Sin(Time.time * 2.3f) + 0.2f * Mathf.Sin(Time.time * 5.1f);
                _pc.ExternalPush = toLake.normalized * WindStrength * gust;
                FaceWitch();
                yield return null;
            }
            _pc.ExternalPush = Vector3.zero;

            // Faza 3: umbrele te urmaresc
            _phase = Phase.Shadows;
            _phaseEnd = Time.time + ShadowSeconds;
            Story.I.Say("Vrajitoarea", "Umbrele mortilor, prindeti-l!", 3f);
            Story.I.SetObjective("Fugi de umbre! Nu le lasa sa te atinga");
            float nextShadow = Time.time;
            while (Time.time < _phaseEnd || _shadows.Count > 0)
            {
                if (Time.time < _phaseEnd && Time.time > nextShadow) { SpawnShadow(); nextShadow = Time.time + 1.6f; }
                for (int i = _shadows.Count - 1; i >= 0; i--)
                {
                    var sh = _shadows[i];
                    Vector3 target = _pc.transform.position + Vector3.up * 1.1f;
                    sh.position = Vector3.MoveTowards(sh.position, target, ShadowSpeed * Time.deltaTime);
                    sh.Rotate(0f, 200f * Time.deltaTime, 0f);
                    bool hit = Vector3.Distance(sh.position, target) < 0.9f;
                    bool expired = Time.time > _phaseEnd + 2f;
                    if (hit && _hp != null) _hp.TakeDamage(ShadowDamage, "Umbrele te-au doborat...");
                    if (hit || expired) { Destroy(sh.gameObject); _shadows.RemoveAt(i); }
                }
                FaceWitch();
                yield return null;
            }
            if (Story.I.IsGameOver) { _phase = Phase.None; yield break; }

            // Faza 4: ultimul blestem (sagetile in ordine)
            _phase = Phase.Spell;
            _pc.InputEnabled = false;
            int keys = Story.I.HasToy ? Mathf.Max(3, SpellKeys - 2) : SpellKeys;
            Story.I.Say("Vrajitoarea", "Atunci vei muri aici, langa lacul meu!", 3f);
            Story.I.SetObjective("Rupe blestemul: apasa sagetile in ordinea de pe ecran!");
            if (Story.I.HasToy) Story.I.Say("Mihai", "Te ajut eu... blestemul ei e mai scurt acum!", 3f);
            bool broken = false;
            while (!broken)
            {
                NewSpell(keys);
                while (Time.time < _spellEnd && _spellIndex < _spell.Length)
                {
#if ENABLE_INPUT_SYSTEM
                    var kb2 = UnityEngine.InputSystem.Keyboard.current;
                    char pressed = '\0';
                    if (kb2 != null)
                    {
                        if (kb2.upArrowKey.wasPressedThisFrame) pressed = 'U';
                        else if (kb2.downArrowKey.wasPressedThisFrame) pressed = 'D';
                        else if (kb2.leftArrowKey.wasPressedThisFrame) pressed = 'L';
                        else if (kb2.rightArrowKey.wasPressedThisFrame) pressed = 'R';
                    }
                    if (pressed != '\0')
                    {
                        if (pressed == _spell[_spellIndex]) _spellIndex++;
                        else { _spellEnd = 0f; break; }
                    }
#endif
                    if (RitualLight != null) RitualLight.intensity = 3f + 2f * Mathf.Sin(Time.time * 9f);
                    yield return null;
                }
                if (_spellIndex >= _spell.Length) broken = true;
                else
                {
                    if (_hp != null) _hp.TakeDamage(SpellDamage, "Blestemul vrajitoarei te-a doborat...");
                    Story.I.Say("", "Blestemul te loveste! Mai incearca...", 2f);
                    if (Story.I.IsGameOver) { _phase = Phase.None; yield break; }
                    yield return new WaitForSeconds(1f);
                }
            }
            _phase = Phase.None;

            // ---------------- Andrei scapa
            Story.I.RitualEscaped = true;
            Story.I.ClearSubtitles(); // mesajele din lupta nu mai au sens dupa ce scapi
            Story.I.Say("Vrajitoarea", "Nu! GRIGOREEE!", 3f);
            if (Smoke != null) { Smoke.transform.position = WitchSpot.position + Vector3.up; Smoke.Play(); Furtuna.Atmosfera.Sunete.VrajaRitual(WitchSpot.position); }
            yield return new WaitForSeconds(0.5f);
            Ilinca.gameObject.SetActive(false);
            if (Candles != null) Candles.SetActive(false);
            if (RitualLight != null) RitualLight.intensity = 0f;
            _pc.InputEnabled = true;
            Story.I.StartChapter("Capitolul 3: Fuga prin padure", EscapeSpot.position, EscapeSpot.rotation);
            Story.I.SetObjective("Fugi spre cabana de pe deal, prin poiana ielelor (nord-vest)", "poiana_intrare");
            Story.I.Say("", "Vrajitoarea s-a risipit in fum. Departe, in padure, raspunde un urlet...", 4f);
        }

        void FaceWitch()
        {
            if (Ilinca == null || _pc == null) return;
            Vector3 d = _pc.transform.position - Ilinca.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) Ilinca.rotation = Quaternion.RotateTowards(Ilinca.rotation, Quaternion.LookRotation(d), 180f * Time.deltaTime);
        }

        void SpawnShadow()
        {
            if (_shadowMat == null)
            {
                var sh = Shader.Find("Furtuna/Ghost");
                _shadowMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
                _shadowMat.SetColor("_Color", new Color(0.05f, 0.02f, 0.04f, 0.85f));
                _shadowMat.SetColor("_RimColor", new Color(1f, 0.1f, 0.15f));
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Umbra";
            go.transform.localScale = new Vector3(0.7f, 1.1f, 0.7f);
            go.transform.position = WitchSpot.position + Vector3.up * 1.6f + Random.insideUnitSphere * 0.8f;
            go.GetComponent<Renderer>().sharedMaterial = _shadowMat;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.15f, 0.1f); l.range = 3f; l.intensity = 1.2f;
            _shadows.Add(go.transform);
        }

        void NewSpell(int count)
        {
            const string dirs = "UDLR";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < count; i++) sb.Append(dirs[Random.Range(0, 4)]);
            _spell = sb.ToString();
            _spellIndex = 0;
            _spellEnd = Time.time + SpellSeconds;
        }

        static string Arrow(char c) { return c == 'U' ? "SUS" : c == 'D' ? "JOS" : c == 'L' ? "STANGA" : "DREAPTA"; }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (!Running) return;
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
                _big = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            }
            float w = 360f, h = 14f, x = (Furtuna.UI.Ui.W - w) / 2f, y = Furtuna.UI.Ui.H * 0.66f;
            switch (_phase)
            {
                case Phase.Ropes:
                    Bar(x, y, w, h, _ritual, new Color(0.85f, 0.15f, 0.1f), _mihaiHelping ? "Ritualul (oprit de Mihai!)" : "Ritualul");
                    Bar(x, y + 42f, w, h, _ropes, new Color(0.95f, 0.85f, 0.45f), "Franghiile  -  A si D pe rand!");
                    if (Time.time < _gazeUntil)
                    {
                        _big.normal.textColor = new Color(1f, 0.25f, 0.2f, 0.7f + 0.3f * Mathf.Sin(Time.time * 20f));
                        GUI.Label(new Rect(0, y - 70f, Furtuna.UI.Ui.W, 40f), "TE PRIVESTE!  NU TE MISCA!", _big);
                    }
                    break;
                case Phase.Wind:
                case Phase.Shadows:
                    Bar(x, y + 42f, w, h, Mathf.Clamp01((_phaseEnd - Time.time) / (_phase == Phase.Wind ? WindSeconds : ShadowSeconds)),
                        new Color(0.6f, 0.75f, 1f), _phase == Phase.Wind ? "Rezista vantului" : "Fugi de umbre");
                    break;
                case Phase.Spell:
                    Bar(x, y + 42f, w, h, Mathf.Clamp01((_spellEnd - Time.time) / SpellSeconds), new Color(0.85f, 0.15f, 0.1f), "Blestemul");
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < _spell.Length; i++)
                    {
                        if (i > 0) sb.Append("   ");
                        sb.Append(i < _spellIndex ? "<color=#7cff8a>" : i == _spellIndex ? "<color=#ffd36b>" : "<color=#ffffff99>");
                        sb.Append(Arrow(_spell[i])).Append("</color>");
                    }
                    _big.normal.textColor = Color.white;
                    GUI.Label(new Rect(0, y - 10f, Furtuna.UI.Ui.W, 40f), sb.ToString(), _big);
                    break;
            }
        }

        void Bar(float x, float y, float w, float h, float v, Color c, string title)
        {
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(x - 2, y - 2, w + 4, h + 4), Texture2D.whiteTexture);
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w * Mathf.Clamp01(v), h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            _label.normal.textColor = Color.white;
            GUI.Label(new Rect(x, y - 22f, w, 22f), title, _label);
        }
    }
}
