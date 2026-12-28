using Furtuna.Atmosfera;
using Furtuna.Inamici;
using Furtuna.Interactiuni;
using Furtuna.Player;
using UnityEngine;

namespace Furtuna.Joc
{
    /// <summary>
    /// Firul povestii: dialogurile care se schimba (Vasile, Ilinca), misiunile secundare
    /// (scandurile podului, ierburile, caluțul lui Mihai), ambuscada si finalul cu focul.
    /// </summary>
    public class StoryWiring : MonoBehaviour
    {
        [Header("Personaje")]
        public NpcDialogue Vasile;
        public NpcDialogue Ilinca;
        public Transform IlincaHutSpot;
        public Animator MihaiAnimator;
        public Dissolve Mihai;

        [Header("Obiecte")]
        public GameObject[] Planks;
        public GameObject[] Herbs;
        public GameObject Toy;
        public GameObject BridgeRepair;
        public GameObject Torch;
        public FireLighter Hearth;
        [Tooltip("Painea si vinul din coliba Ilincai: apar dupa ritual, ofranda pentru iele")]
        public GameObject Offering;

        [Header("Misiuni noi: cheia, pescuitul")]
        public GameObject Key;
        public NpcDialogue Toma;
        public FishingSpot Fishing;

        [Header("Cabana lui Vasile")]
        public Transform VasileSeat;
        public Transform VasileDoorIn;
        public Transform VasileDoorOut;

        [Header("Locuri")]
        public Transform AmbushPoint;
        public float AmbushRadius = 6f;
        public Transform CrossroadsPoint;
        public RitualSequence Ritual;

        Transform _player;
        Inventory _inv;
        int _vasileStage, _ilincaStage, _tomaStage;
        bool _mihaiPointed, _stormByCrossroads, _offeringShown;
        float _nextSide;

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            _player = p.transform;
            _inv = p.GetComponent<Inventory>();
            foreach (var h in Herbs) if (h != null) h.SetActive(false);
            if (Toy != null) Toy.SetActive(false);
            if (Torch != null) Torch.SetActive(false);
            if (Offering != null)
            {
                Offering.SetActive(false);
                Offering.GetComponent<Pickup>()?.OnPicked.AddListener(OnOffering);
            }

            Vasile.OnFinished.AddListener(OnVasileDone);
            if (Key != null)
            {
                Vasile.SetLines(new[]
                {
                    "Hei, tinere! Unde mergi pe vremea asta?",
                    "Vine furtuna dinspre munte. Singurul adapost e cabana veche de pe deal, dincolo de Lacul Negru.",
                    "Dar cabana e incuiata. Cheia am pierdut-o la ruinele cetatii, la vest de rascruce, cand m-au alergat lupii. Ai grija acolo.",
                    "Ia lanterna asta (tasta L). Si asculta-ma bine: nu primi nimic de la nimeni din padure.",
                    "Podul de peste parau e rupt. Daca-mi aduci trei scanduri, ti-l repar. Altfel, sari pe pietre... dar ai grija la apa.",
                }, "lanterna");
                Key.GetComponent<Pickup>()?.OnPicked.AddListener(OnKey);
            }
            if (Toma != null)
            {
                Toma.SetLines(new[]
                {
                    "Ce cauti pe mal la ora asta, baiete? Pestii musca bine inainte de furtuna...",
                    "Aici, in Lacul Negru, s-a inecat acum treizeci de ani Grigore, barbatul Ilincai. De atunci, in noptile cu furtuna, ceva urla in padure.",
                    "Prinde-mi trei pesti si-ti dau ceva ce te poate salva. Uite undita. Du-te la capatul pontonului.",
                }, "undita");
                Toma.OnFinished.AddListener(OnTomaDone);
            }
            if (Fishing != null) Fishing.OnFishCaught.AddListener(UpdateSide);
            Ilinca.SetLines(new[]
            {
                "Vai, puiule, esti ud leoarca si tremuri de frig...",
                "Mi-am pierdut capra si m-am lovit la picior. Ajuta-ma cu niste ierburi de leac: matraguna, pelin si avrameasca. Cresc pe malurile lacului.",
                "Adu-mi-le la coliba mea, dincolo de lac, si-ti fac un ceai fierbinte: te incalzeste si-ti vindeca orice rana.",
            }, "", "O ajuti pe batrana?");
            Ilinca.OnYes.AddListener(OnHelpIlinca);
            Ilinca.OnNo.AddListener(OnRefuseIlinca);
            if (Hearth != null) Hearth.OnLit.AddListener(OnFireLit);
            foreach (var t in Herbs) if (t != null) t.GetComponent<Pickup>()?.OnPicked.AddListener(UpdateSide);
            foreach (var t in Planks) if (t != null) t.GetComponent<Pickup>()?.OnPicked.AddListener(UpdateSide);
            if (Toy != null) Toy.GetComponent<Pickup>()?.OnPicked.AddListener(OnToy);
            Story.I.SetObjective("Mergi pe carare spre padure. Vorbeste cu padurarul (E)", "vasile");
        }

        // ---------------------------------------------------------------- Vasile si podul

        void OnVasileDone()
        {
            if (_vasileStage == 0)
            {
                _vasileStage = 1;
                Story.I.MetVasile = true;
                if (Key != null && Key.activeSelf)
                    Story.I.SetObjective("Gaseste cheia cabanei in ruinele cetatii (vest de rascruce). Atentie la lupi!", "ruine");
                else
                    Story.I.SetObjective("Mergi spre rascrucea din mijlocul padurii (nord), apoi spre cabana de pe deal", "rascruce");
                Vasile.SetLines(new[] { "Adu-mi trei scanduri si-ti repar podul. Am vazut niste scanduri vechi pe la marginea padurii." });
                UpdateSide();
            }
            else if (_vasileStage == 2)
            {
                _vasileStage = 3;
                _inv.Remove("scandura", 3);
                StartCoroutine(RepairBridge());
            }
        }

        /// <summary>Vasile merge pana la pod si bate scandurile una cate una, apoi iti da torta.</summary>
        System.Collections.IEnumerator RepairBridge()
        {
            Vasile.enabled = false;
            var anim = Vasile.Animator;
            Story.I.Say("Vasile, padurarul", "Bune scanduri! Vino dupa mine la pod, sa-l reparam.", 3f);
            UpdateSide();

            _vasileBusy = true;
            yield return LeaveHome();
            Transform bridge = BridgeRepair != null ? BridgeRepair.transform.parent : null;
            if (bridge != null)
            {
                yield return NavWalkVasile(bridge.TransformPoint(new Vector3(0f, 0f, -5.4f)));
                Vector3 face = bridge.position - Vasile.transform.position; face.y = 0f;
                if (face.sqrMagnitude > 0.01f) Vasile.transform.rotation = Quaternion.LookRotation(face);
            }

            // Scandurile apar una cate una, cu "ciocanitul" lui Vasile
            if (BridgeRepair != null)
            {
                BridgeRepair.SetActive(true);
                var planks = new System.Collections.Generic.List<Transform>();
                foreach (Transform c in BridgeRepair.transform) { planks.Add(c); c.gameObject.SetActive(false); }
                Story.I.Say("Vasile, padurarul", "Tine scandura asta... asa. Toc, toc, toc...", 3f);
                foreach (var pl in planks)
                {
                    yield return new WaitForSeconds(1.4f);
                    Vector3 final = pl.localPosition;
                    pl.gameObject.SetActive(true);
                    if (anim != null) anim.SetBool("Talking", true);
                    for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
                    {
                        pl.localPosition = final + Vector3.up * (0.6f * (1f - t));
                        yield return null;
                    }
                    pl.localPosition = final;
                    if (anim != null) anim.SetBool("Talking", false);
                }
            }
            yield return new WaitForSeconds(0.8f);
            Story.I.BridgeRepaired = true;
            if (Torch != null) Torch.SetActive(true);
            _inv.Add("torta");
            Story.I.Say("Vasile, padurarul", "Gata, podul tine! Ia si torta asta. Lupii se tem de foc.", 4f);
            Story.I.Say("", "Ai primit o torta (X o stinge si o aprinde).", 3.5f);
            Vasile.SetLines(new[] { "Drum bun, tinere. Si tine minte: nu primi nimic de la nimeni din padure." });
            Vasile.enabled = true;
            _vasileBusy = false; // dupa pod, pleaca acasa (vezi Update)
            UpdateSide();
        }

        // ---------------------------------------------------------------- Vasile acasa

        bool _vasileHome, _vasileBusy;
        float _nextHomeLines;

        static bool HasParam(Animator a, string name)
        {
            if (a == null) return false;
            foreach (var p in a.parameters) if (p.name == name) return true;
            return false;
        }

        void SetVasileAnim(string param, bool on)
        {
            var a = Vasile.Animator;
            if (HasParam(a, param)) a.SetBool(param, on);
        }

        /// <summary>Vasile merge in linie dreapta prin punctele date (pe teren sau, in casa, pe podea).</summary>
        System.Collections.IEnumerator WalkVasile(Vector3[] points, bool onTerrain, float speed = 1.6f)
        {
            SetVasileAnim("Walking", true);
            var terrain = Terrain.activeTerrain;
            foreach (var target in points)
            {
                float guard = 0f;
                while (guard < 60f)
                {
                    guard += Time.deltaTime;
                    Vector3 pos = Vasile.transform.position;
                    Vector3 to = target - pos; to.y = 0f;
                    if (to.magnitude < 0.2f) break;
                    pos += to.normalized * Mathf.Min(to.magnitude, speed * Time.deltaTime);
                    if (onTerrain && terrain != null) pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y;
                    else pos.y = target.y;
                    Vasile.transform.position = pos;
                    Vasile.transform.rotation = Quaternion.RotateTowards(Vasile.transform.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);
                    yield return null;
                }
            }
            SetVasileAnim("Walking", false);
        }

        /// <summary>Drumul prin padure pe NavMesh (colturile caii), apoi mers pe teren.</summary>
        System.Collections.IEnumerator NavWalkVasile(Vector3 target)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            UnityEngine.AI.NavMeshHit hs, ht;
            Vector3[] corners;
            if (UnityEngine.AI.NavMesh.SamplePosition(Vasile.transform.position, out hs, 4f, UnityEngine.AI.NavMesh.AllAreas)
                && UnityEngine.AI.NavMesh.SamplePosition(target, out ht, 4f, UnityEngine.AI.NavMesh.AllAreas)
                && UnityEngine.AI.NavMesh.CalculatePath(hs.position, ht.position, UnityEngine.AI.NavMesh.AllAreas, path)
                && path.corners.Length > 1)
            {
                corners = new Vector3[path.corners.Length];
                System.Array.Copy(path.corners, corners, corners.Length);
                corners[corners.Length - 1] = target;
            }
            else corners = new[] { target };
            yield return WalkVasile(corners, true);
        }

        System.Collections.IEnumerator GoHome()
        {
            _vasileBusy = true;
            Vasile.enabled = false;
            if (_player != null && Vector3.Distance(_player.position, Vasile.transform.position) < 15f)
                Story.I.Say("Vasile, padurarul", "Ma duc la cabana mea, sa nu ma prinda ploaia. Daca ai nevoie de ceva, vino pe la mine!", 4f);
            if (VasileDoorOut != null)
            {
                yield return NavWalkVasile(VasileDoorOut.position);
                yield return WalkVasile(new[] { VasileDoorIn.position, VasileSeat.position + VasileSeat.forward * 0.55f }, false, 1.1f);
                bool sits = HasParam(Vasile.Animator, "Sitting");
                Vasile.transform.SetPositionAndRotation(sits ? VasileSeat.position + VasileSeat.forward * 0.12f : VasileSeat.position + VasileSeat.forward * 0.6f, VasileSeat.rotation);
                SetVasileAnim("Sitting", true);
            }
            _vasileHome = true;
            _vasileBusy = false;
            Vasile.TurnSpeed = HasParam(Vasile.Animator, "Sitting") ? 0f : 240f; // cand sta in fotoliu nu se mai invarte
            Vasile.enabled = true;
            RefreshVasileHomeLines();
        }

        System.Collections.IEnumerator LeaveHome()
        {
            if (!_vasileHome || VasileDoorOut == null) yield break;
            SetVasileAnim("Sitting", false);
            Vasile.TurnSpeed = 240f;
            yield return new WaitForSeconds(0.6f);
            yield return WalkVasile(new[] { VasileDoorIn.position, VasileDoorOut.position }, false, 1.3f);
            _vasileHome = false;
        }

        /// <summary>Acasa, Vasile iti da sfaturi dupa cat de departe ai ajuns in poveste.</summary>
        void RefreshVasileHomeLines()
        {
            if (!_vasileHome || Vasile.IsTalking || _vasileStage == 2) return;
            var lines = new System.Collections.Generic.List<string> { "Intra, intra, tinere! Sa nu stai in ploaie. Ce te aduce pe la mine?" };
            if (Key != null && Key.activeSelf)
                lines.Add("Cheia cabanei e in ruinele cetatii, la vest de rascruce. Lupul de acolo se teme de lumina: aprinde lanterna (L).");
            if (!Story.I.BridgeRepaired && _vasileStage < 3)
                lines.Add("Podul e tot rupt. Adu-mi trei scanduri si ti-l repar. Am vazut scanduri vechi pe la marginea padurii.");
            if (_tomaStage < 3 && !Story.I.PricoliciStarted)
                lines.Add("Mos Toma pescuieste la ponton, pe malul lacului. Prinde-i niste pesti: are ceva de argint care te poate scapa de necazuri.");
            if (Story.I.HelpedIlinca && !Story.I.RitualStarted)
                lines.Add("Ilinca, zici? Ai grija, baiete... nu bea nimic din ce-ti da ea.");
            if (Story.I.RitualEscaped && !Story.I.IeleDone)
                lines.Add("Ielele joaca in poiana de la nord-vest. Stinge lumina (L si X), nu alerga si nu te apropia de hora lor. Iar daca le lasi paine si vin pe butucul din poiana, se opresc sa manance si nu te mai baga in seama.");
            if (Story.I.IeleDone && !Story.I.FireLit)
                lines.Add("Fugi la cabana de pe deal si aprinde focul. Doar focul il tine departe pe pricolici.");
            if (lines.Count == 1) lines.Add("Odihneste-te putin langa foc, apoi drum bun la cabana de pe deal.");
            Vasile.SetLines(lines.ToArray());
        }


        void OnKey()
        {
            if (Story.I.RefusedIlinca && !Story.I.RitualStarted && Ritual != null)
            {
                // Cheia e a lui Grigore: Ilinca (refuzata) simte cand cineva o atinge si il trage pe Andrei la stalp
                StartCoroutine(KeyCurse(false));
                UpdateSide();
                return;
            }
            Story.I.Say("", "Ai gasit cheia cabanei! Acum spre rascruce.", 3f);
            if (Story.I.Objective.StartsWith("Gaseste cheia"))
                Story.I.SetObjective("Mergi spre rascrucea din mijlocul padurii, apoi spre cabana de pe deal", "rascruce");
            UpdateSide();
        }

        /// <summary>
        /// Doar dupa ce Andrei a refuzat-o pe Ilinca: cheia lui Grigore o face sa-l traga la stalp.
        /// alreadyHadKey: Andrei avea deja cheia cand a refuzat-o (ea o vede la el).
        /// </summary>
        System.Collections.IEnumerator KeyCurse(bool alreadyHadKey)
        {
            if (alreadyHadKey)
            {
                yield return new WaitForSeconds(4.5f);
                if (Story.I.RitualStarted || Story.I.IsGameOver) yield break;
                Story.I.Say("", "Cheia din buzunar se face rece ca gheata. Pe ea e scrijelit un nume: GRIGORE.", 3f);
                yield return new WaitForSeconds(2.5f);
                Story.I.Say("", "In urma ta, Ilinca striga: \"Ai cheia lui Grigore la tine?!\"", 3f);
            }
            else
            {
                Story.I.Say("", "Ai gasit cheia cabanei... e rece ca gheata. Pe ea e scrijelit un nume: GRIGORE.", 3f);
                yield return new WaitForSeconds(2.5f);
                Story.I.Say("", "Din padure, o voce de baba striga: \"Cine-a atins cheia lui Grigore?!\"", 3f);
            }
            yield return new WaitForSeconds(2f);
            if (!Story.I.RitualStarted && !Story.I.IsGameOver) Ritual.Begin(false, true);
        }

        // ---------------------------------------------------------------- Mos Toma si pescuitul

        void OnTomaDone()
        {
            if (_tomaStage == 0)
            {
                _tomaStage = 1;
                Toma.SetLines(new[] { "Capatul pontonului, baiete. Asteapta sa se scufunde pluta, apoi trage repede (E)!" });
                UpdateSide();
            }
            else if (_tomaStage == 2)
            {
                _tomaStage = 3;
                _inv.Remove("peste", 3);
                _inv.Remove("undita", 1);
                Story.I.Say("", "Ai primit un cutit de argint. Nu trebuie sa apesi nimic: prima data cand te prinde pricoliciul, il infigi singur si ai cateva clipe sa fugi.", 4f);
                Toma.SetLines(new[] { "Argintul nu-l omoara pe Grigore... dar il opreste. Fugi atunci cat te tin picioarele." });
                UpdateSide();
            }
        }

        void UpdateSide()
        {
            if (_tomaStage == 1 && _inv.Count("peste") >= 3)
            {
                _tomaStage = 2;
                Toma.SetLines(new[] { "Trei pesti grasi! Esti pescar adevarat.", "Ia cutitul asta de argint. Era al tatalui meu. Pricoliciul se teme de argint." }, "cutit de argint");
            }
            var lines = new System.Collections.Generic.List<string>();
            if (Story.I.HelpedIlinca && !Story.I.RitualStarted)
                lines.Add($"Ierburi pentru Ilinca ({_inv.Count("iarba")}/3) - pe malurile lacului. Du-le la coliba ei.");
            if (Story.I.MetVasile && !Story.I.BridgeRepaired && _vasileStage < 3)
                lines.Add($"Optional: scanduri pentru pod ({_inv.Count("scandura")}/3)");
            if (_tomaStage == 1 || _tomaStage == 2)
                lines.Add(_inv.Count("peste") >= 3 ? "Optional: du pestii la Mos Toma" : $"Optional: prinde pesti pentru Mos Toma ({_inv.Count("peste")}/3)");
            if (Story.I.MetVasile && Key != null && Key.activeSelf && !Story.I.Objective.StartsWith("Gaseste cheia"))
                lines.Add("Nu uita: cheia cabanei e in ruinele cetatii (vest)");
            if (Story.I.RitualEscaped && !Story.I.IeleDone)
            {
                if (_offeringShown && Offering != null && Offering.activeSelf)
                    lines.Add("Optional: painea si vinul din coliba Ilincai (ofranda pentru iele)");
                else if (_inv.Has("paine si vin"))
                    lines.Add("Pune painea si vinul pe masa ielelor (butucul din poiana)");
            }
            string side = string.Join("\n", lines.ToArray());
            Story.I.SideObjective = side;

            if (_vasileStage == 1 && _inv.Count("scandura") >= 3)
            {
                _vasileStage = 2;
                Vasile.SetLines(new[] { "Ai adus scandurile? Bravo, tinere!", "Hai cu mine la pod. Il batem in cuie cat ai zice peste." });
            }
            if (Story.I.HelpedIlinca && _ilincaStage == 1 && _inv.Count("iarba") >= 3)
            {
                _ilincaStage = 2;
                Ilinca.SetLines(new[] { "Ce baiat bun... ai gasit toate ierburile.", "Stai, bea un ceai cald, sa te incalzesti..." });
                Ilinca.OnFinished.AddListener(DrinkTea);
            }
        }

        // ---------------------------------------------------------------- Ilinca

        void OnHelpIlinca()
        {
            Story.I.HelpedIlinca = true;
            _ilincaStage = 1;
            foreach (var h in Herbs) if (h != null) h.SetActive(true);
            Story.I.SetObjective("Aduna ierburile de pe malurile lacului si du-le la coliba Ilincai (est). Ceaiul ei te va incalzi.", "coliba");
            Story.I.Say("Baba Ilinca", "Coliba mea e dincolo de lac, sub munte. Te astept acolo...", 4f);
            // Pana ajunge la coliba, Ilinca nu mai are nimic de spus (altfel E ar porni replica de la coliba)
            Ilinca.SetLines(new string[0]);
            Ilinca.ChoiceQuestion = "";
            Ilinca.Repeatable = true;
            Story.I.StartStorm();
            StartCoroutine(MoveIlincaToHut());
            UpdateSide();
        }

        System.Collections.IEnumerator MoveIlincaToHut()
        {
            yield return new WaitForSeconds(5f);
            Ilinca.EndConversation();
            if (IlincaHutSpot != null) Ilinca.transform.SetPositionAndRotation(IlincaHutSpot.position, IlincaHutSpot.rotation);
            // La coliba: daca Andrei vine fara ierburi, Ilinca il trimite inapoi dupa ele
            if (_ilincaStage == 1)
                Ilinca.SetLines(new[] { "Ai venit, puiule? Inca n-ai toate ierburile... matraguna, pelin si avrameasca. Cauta-le pe malurile lacului." });
        }

        void OnRefuseIlinca()
        {
            Story.I.RefusedIlinca = true;
            Story.I.Say("Baba Ilinca", "Vei regreta, flacaule... noaptea e lunga si rece.", 4f);
            if (Key != null && Key.activeSelf)
                Story.I.SetObjective("Gaseste cheia cabanei in ruinele cetatii (vest de rascruce). Atentie la lupi!", "ruine");
            else
                Story.I.SetObjective("Mergi spre cabana de pe deal, prin poiana ielelor (nord-vest)", "poiana_intrare");
            Story.I.StartStorm();
            Ilinca.ChoiceQuestion = "";
            StartCoroutine(HideIlinca());
            // Daca Andrei are deja cheia lui Grigore, Ilinca o simte si nu-l lasa sa plece
            if (Key != null && !Key.activeSelf && Ritual != null && !Story.I.RitualStarted)
                StartCoroutine(KeyCurse(true));
        }

        System.Collections.IEnumerator HideIlinca()
        {
            yield return new WaitForSeconds(4f);
            Ilinca.gameObject.SetActive(false);
        }

        void DrinkTea()
        {
            Ilinca.OnFinished.RemoveListener(DrinkTea);
            _inv.Remove("iarba", 3);
            // Ceaiul chiar vindeca... inainte sa-si faca efectul otrava
            var hp = _player.GetComponent<PlayerHealth>();
            if (hp != null) hp.Heal(hp.Max);
            Story.I.Say("", "Ceaiul e fierbinte si dulce. Frigul dispare... apoi totul incepe sa se invarta.", 3.5f);
            Ritual.Begin(true);
        }

        // ---------------------------------------------------------------- Mihai si caluțul

        void OnToy()
        {
            Story.I.HasToy = true;
            Story.I.Say("Mihai", "Calutul meu... Multumesc. Ai grija de mama mea...", 4f);
            if (Mihai != null) Mihai.Vanish();
        }

        // ---------------------------------------------------------------- bucla

        void Update()
        {
            if (_player == null) return;

            // Obiectivul secundar se stinge cand nu mai are sens (ex: ierburile dupa ritual)
            if (Time.time > _nextSide) { _nextSide = Time.time + 0.5f; UpdateSide(); RefreshVasileHomeLines(); }

            // Vasile pleaca acasa cand incepe ploaia sau dupa ce a reparat podul
            bool raining = Story.I.Weather != null && Story.I.Weather.RainTarget >= 0.5f;
            if (!_vasileHome && !_vasileBusy && Story.I.MetVasile && VasileSeat != null && !Vasile.IsTalking
                && (Story.I.BridgeRepaired || raining) && _vasileStage != 2)
                StartCoroutine(GoHome());

            // Vatra cabanei se poate aprinde doar dupa obstacolul cu ielele (finalul nu se poate sari)
            if (Hearth != null && Hearth.enabled != Story.I.IeleDone) Hearth.enabled = Story.I.IeleDone;

            // Trecand de rascruce fara sa vorbeasca cu Ilinca, furtuna porneste oricum
            if (!_stormByCrossroads && CrossroadsPoint != null && Vector3.Distance(_player.position, CrossroadsPoint.position) < 8f)
            {
                _stormByCrossroads = true;
                if (!Story.I.HelpedIlinca && !Story.I.RefusedIlinca)
                    Story.I.Say("", "O batrana te striga de langa troita...", 3f);
            }

            // Mihai: cand Andrei se apropie, arata spre calut
            if (!_mihaiPointed && Mihai != null && Mihai.gameObject.activeInHierarchy && Vector3.Distance(_player.position, Mihai.transform.position) < 9f)
            {
                _mihaiPointed = true;
                if (MihaiAnimator != null) MihaiAnimator.SetTrigger("Point");
                Story.I.Say("Mihai", "Calutul meu... l-am pierdut in namol, langa apa...", 4.5f);
                if (Toy != null) Toy.SetActive(true);
            }

            // Dupa ritual, in coliba goala a Ilincai raman painea si vinul (ofranda pentru iele)
            if (!_offeringShown && Story.I.RitualEscaped && Offering != null)
            {
                _offeringShown = true;
                Offering.SetActive(true);
                StartCoroutine(OfferingHint());
            }

            // Fara ambuscada: daca nu bea ceaiul, ritualul porneste cand Andrei ia cheia lui Grigore (OnKey).
            // Spre poiana si spre deal nu se poate trece fara ritual (IeleGuard il intoarce din drum).
        }

        System.Collections.IEnumerator OfferingHint()
        {
            yield return new WaitForSeconds(9f); // dupa replicile de la finalul ritualului
            if (Story.I.IeleDone || Story.I.IsGameOver) yield break;
            Story.I.Say("Andrei (in gand)", "Coliba Ilincai e goala acum... Bunica zicea ca ielele nu se ating de cine le lasa o ofranda.", 5f);
            UpdateSide();
        }

        void OnOffering()
        {
            Story.I.Say("", "Ai luat painea si vinul Ilincai. Pune-le pe masa ielelor, in poiana.", 4f);
            UpdateSide();
        }

        void OnFireLit()
        {
            Story.I.FireLit = true;
            Story.I.SetObjective("Focul arde. Esti in siguranta...");
            Story.I.Finish(Story.I.HasToy && Story.I.RitualEscaped ? Story.Ending.Liberation : Story.Ending.Survivor);
        }
    }
}
