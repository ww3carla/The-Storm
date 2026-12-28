using System.Collections;
using Furtuna.Atmosfera;
using Furtuna.Player;
using UnityEngine;

namespace Furtuna.Joc
{
    /// <summary>
    /// Obstacolul 2: ielele din poiana. Te prind daca ai lanterna aprinsa in poiana,
    /// daca fulgera si nu esti ascuns (copac sau piatra intre tine si ele) sau daca treci prea aproape de hora.
    /// Ofranda (painea si vinul din coliba Ilincai, puse pe masa ielelor) le tine ocupate: atunci doar lumina te da de gol.
    /// Cand te prind, se transforma (morfism: siluete intunecate cu contur rosu) si te trag inapoi.
    /// </summary>
    public class IeleGuard : MonoBehaviour
    {
        public float Radius = 22f;
        public Transform Entrance;   // unde esti aruncat inapoi (sudul poienii)
        public Transform Exit;       // iesirea spre cabana (nordul poienii)
        public float ExitRadius = 6f;
        public float Damage = 15f;
        public Weather Weather;
        public Renderer[] IeleRenderers;
        public PricoliciAI Pricolici;
        public LayerMask Blockers = ~0;

        [Header("Hora (ielele se misca prin poiana)")]
        [Tooltip("Cat de aproape (m) te simt ielele chiar si pe intuneric; creste dupa fiecare prindere")]
        public float SenseRadius = 5f;
        public float SenseGrowPerCatch = 1.5f;
        [Tooltip("Hora se deplaseaza spre tine, dar nu iese din acest cerc in jurul centrului")]
        public float HoraRoam = 7f;
        public float HoraDrift = 0.7f;
        public float HoraSpin = 0.9f;
        public float HoraSize = 3.2f;
        [Tooltip("Ca sa treci de iele trebuie sa fi traversat poiana: macar o data la cel mult atatia metri de centru")]
        public float CrossRadius = 18f;
        [Tooltip("Cu cati metri inainte sa te simta apare avertismentul rosu")]
        public float WarnMargin = 3f;

        [Header("Ofranda: paine si vin pe masa ielelor")]
        public string OfferingItem = "paine si vin";
        public Transform OfferingTable;
        public float FeastHoraSize = 2.2f;
        public bool OfferingPlaced { get; private set; }

        [Header("Dealul cabanei (nu se poate urca pe ocolite)")]
        [Tooltip("Pana treci de iele, ceata te intoarce daca ajungi la mai putin de atatia metri de cabana")]
        public float HillRadius = 38f;
        [Tooltip("...sau la mai putin de atatia metri de cararea serpuita")]
        public float TrailMargin = 9f;
        [Tooltip("Ceata din jurul dealului: dispare dupa ce treci de iele")]
        public ParticleSystem[] HillFog;

        Transform _player;
        PlayerController _pc;
        int _catches;
        Lantern _lantern;
        PlayerHealth _health;
        PlayerSafety _safety;
        RitualSequence _ritual;
        bool _warned, _catching, _crossed, _fogCleared, _near;
        GUIStyle _warnStyle;
        Transform[] _iele;
        Vector3 _horaCenter;
        float _spin;
        MaterialPropertyBlock _block;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int RimId = Shader.PropertyToID("_RimColor");

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            _player = p.transform;
            _lantern = p.GetComponent<Lantern>();
            _pc = p.GetComponent<PlayerController>();
            if (Story.I != null) Story.I.OnChapterRestart += OnRestart;
            _health = p.GetComponent<PlayerHealth>();
            _safety = p.GetComponent<PlayerSafety>();
            _ritual = FindAnyObjectByType<RitualSequence>();
            _block = new MaterialPropertyBlock();
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in transform) if (c.GetComponentInChildren<Animator>() != null) list.Add(c);
            _iele = list.ToArray();
            _horaCenter = transform.position;
        }

        /// <summary>Hora se roteste si aluneca prin poiana, spre jucator (dar ramane in poiana).</summary>
        void MoveHora()
        {
            if (_iele == null || _iele.Length == 0) return;
            Vector3 target = transform.position;
            float size = HoraSize, drift = HoraDrift;
            if (OfferingPlaced && OfferingTable != null)
            {
                // Ielele se strang in jurul mesei si mananca
                target = OfferingTable.position;
                size = FeastHoraSize;
                drift = HoraDrift * 2.5f;
            }
            else if (_warned && !_catching)
            {
                Vector3 toPlayer = Flat(_player.position) - Flat(transform.position);
                target = transform.position + Vector3.ClampMagnitude(toPlayer, HoraRoam);
            }
            else
            {
                // cand nu e nimeni, hora se plimba incet in cerc
                float a = Time.time * 0.15f;
                target = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (HoraRoam * 0.6f);
            }
            target.y = transform.position.y;
            _horaCenter = Vector3.MoveTowards(_horaCenter, target, drift * Time.deltaTime);
            _spin += HoraSpin * Time.deltaTime;
            var terrain = Terrain.activeTerrain;
            for (int i = 0; i < _iele.Length; i++)
            {
                float ang = _spin + i * Mathf.PI * 2f / _iele.Length;
                Vector3 p = _horaCenter + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * size;
                if (terrain != null) p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
                Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                _iele[i].SetPositionAndRotation(p, Quaternion.LookRotation(tangent));
            }
        }

        float NearestIele()
        {
            float best = float.MaxValue;
            if (_iele == null) return best;
            foreach (var t in _iele) best = Mathf.Min(best, Vector3.Distance(Flat(t.position), Flat(_player.position)));
            return best;
        }

        float SenseNow => SenseRadius + SenseGrowPerCatch * _catches;

        bool SensedClose() => NearestIele() < SenseNow;

        bool HasOffering()
        {
            var inv = _player != null ? _player.GetComponent<Inventory>() : null;
            return inv != null && inv.Has(OfferingItem);
        }

        /// <summary>Andrei a pus painea si vinul pe masa ielelor: cat mananca, nu-l mai simt (doar lumina il da de gol).</summary>
        public void PlaceOffering()
        {
            if (OfferingPlaced) return;
            OfferingPlaced = true;
            _near = false;
            Story.I.Say("", "Ielele se opresc din hora si se strang in jurul mesei... gusta din paine si din vin.", 4f);
            Story.I.Say("Mihai (in soapta)", "Acum nu te mai simt! Traverseaza poiana spre nord-est. Doar lumina sa n-o aprinzi.", 5f);
            Story.I.SetObjective("Ielele mananca: traverseaza poiana spre iesirea de nord-est (busola). Fara lumina (L, X)!", "poiana_iesire");
        }

        /// <summary>Obiectivul din poiana, dupa cum ai sau nu ofranda.</summary>
        void ClearingObjective()
        {
            if (OfferingPlaced)
                Story.I.SetObjective("Ielele mananca: traverseaza poiana spre iesirea de nord-est (busola). Fara lumina (L, X)!", "poiana_iesire");
            else if (HasOffering() && OfferingTable != null)
                Story.I.SetObjective("Pune painea si vinul pe masa ielelor (butucul din poiana), fara sa te simta. Fara lumina (L, X)!", OfferingTable.position);
            else
                Story.I.SetObjective("Traverseaza poiana spre iesirea de nord-est (busola), departe de hora din cercul de ciuperci. Fara lumina (L, X), nu alerga!", "poiana_iesire");
        }

        void Update()
        {
            if (Story.I == null) return;
            MoveHora();
            _near = false;
            if (Story.I.IeleDone) { ClearHillFog(); return; }
            if (_catching || Story.I.IsGameOver || (_ritual != null && _ritual.Running)) return;
            float dist = Vector3.Distance(Flat(_player.position), Flat(transform.position));

            // Ai trecut de iele: ai intrat in poiana si acum esti la iesire sau dincolo de ea (spre cabana, nord)
            bool atExit = Exit != null && Vector3.Distance(Flat(_player.position), Flat(Exit.position)) < ExitRadius * 2f;

            // Inainte de ritual (adica fara cheie) nu poti intra nici in poiana, nici pe deal
            if (!Story.I.RitualStarted)
            {
                if (dist < Radius || atExit || InHillZone())
                {
                    string why, fade;
                    NotReadyHint(out why, out fade);
                    StartCoroutine(TurnedBack(why, fade, false));
                }
                return;
            }

            // Pe deal se ajunge doar prin poiana: orice alt drum e inchis de ceata
            if (!atExit && InHillZone())
            {
                StartCoroutine(TurnedBack(
                    "Ceata ielelor coboara pe deal si te inconjoara... drumul spre cabana trece doar prin poiana.",
                    "Ceata ielelor te-a intors din drum...", true));
                return;
            }
            bool beyond = Exit != null && _warned && _player.position.z > Exit.position.z - 2f && dist > Radius * 0.5f && dist < Radius + 15f;
            if ((atExit || beyond) && Story.I.RitualStarted && !_catching && !_crossed)
            {
                // Ai incercat sa ocolesti poiana pe la margine: ceata te intoarce la intrare
                StartCoroutine(TurnedBack(
                    "O ceata deasa se ridica in fata ta... drumul trece prin poiana, nu pe langa ea.",
                    "Ceata ielelor te-a intors din drum...", true));
                return;
            }
            if ((atExit || beyond) && Story.I.RitualStarted && !_catching)
            {
                Story.I.IeleDone = true;
                Story.I.Say("", "Ai trecut de iele! Hora lor ramane in urma, in ceata...", 3.5f);
                Vector3 fwd = Exit.position - transform.position; fwd.y = 0f;
                Story.I.StartChapter("Capitolul 5: Pricoliciul", Exit.position, Quaternion.LookRotation(fwd));
                Story.I.SetObjective("Urca pe cararea serpuita pana la cabana de pe deal!", "cabana");
                if (Pricolici != null) Pricolici.Begin();
                return;
            }
            if (dist > Radius) return;

            if (!_warned)
            {
                _warned = true;
                if (Entrance != null)
                {
                    Vector3 face = transform.position - Entrance.position; face.y = 0f;
                    Story.I.StartChapter("Capitolul 4: Poiana ielelor", Entrance.position, Quaternion.LookRotation(face));
                }
                Story.I.Say("Mihai (in soapta)", "Ielele danseaza in cercul de ciuperci. Stinge lumina si torta (L, X), nu alerga, iar cand fulgera ascunde-te dupa un copac.", 6f);
                if (HasOffering())
                    Story.I.Say("Mihai (in soapta)", "Vezi butucul din poiana? E masa ielelor. Pune painea si vinul pe el fara sa te simta: cat mananca, nu te mai vad.", 6f);
                else
                    Story.I.Say("Mihai (in soapta)", "Traverseaza poiana spre nord-est, departe de hora. Butucul din poiana e masa ielelor: cu o ofranda pe el, te-ar lasa in pace...", 6f);
                ClearingObjective();
            }

            if (dist < CrossRadius) _crossed = true;

            bool lanternOn = (_lantern != null && _lantern.IsOn) || Torch.PlayerTorchLit(_player.gameObject);
            if (lanternOn) { StartCoroutine(Catch("Ielele au vazut lumina...")); return; }
            if (OfferingPlaced) return; // ielele mananca: nu te mai simt, nu te mai aud, nu se uita dupa fulger

            bool flashSeen = Weather != null && Weather.Flash > 0.5f && Visible();
            // Dupa prima prindere ielele sunt mai atente: te aud si cand alergi
            bool heardRunning = _catches >= 1 && _pc != null && _pc.IsRunning && _pc.CurrentSpeed > _pc.WalkSpeed * 1.3f;
            float nearest = NearestIele();
            _near = nearest < SenseNow + WarnMargin;
            if (flashSeen) StartCoroutine(Catch("Fulgerul te-a dat de gol..."));
            else if (heardRunning) StartCoroutine(Catch("Ielele ti-au auzit pasii grabiti..."));
            else if (nearest < SenseNow) StartCoroutine(Catch("Ai trecut prea aproape de hora... ielele te-au simtit."));
        }

        void OnGUI()
        {
            if (!_near || _catching) return;
            Furtuna.UI.Ui.Begin();
            if (_warnStyle == null)
                _warnStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _warnStyle.normal.textColor = new Color(1f, 0.3f, 0.25f, 0.65f + 0.35f * Mathf.Sin(Time.time * 10f));
            GUI.Label(new Rect(0f, Furtuna.UI.Ui.H * 0.55f, Furtuna.UI.Ui.W, 40f), "Ielele te simt... departeaza-te de hora!", _warnStyle);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Ce ii mai lipseste lui Andrei ca sa poata trece spre poiana (inainte de ritual).</summary>
        void NotReadyHint(out string why, out string fade)
        {
            why = "Ceata ielelor e prea deasa ca sa treci...";
            if (Story.I.HelpedIlinca) fade = "Batrana Ilinca te asteapta cu ierburile, la coliba ei.";
            else if (Story.I.RefusedIlinca) fade = "Cabana de pe deal e incuiata. Intai cheia, din ruinele cetatii.";
            else fade = "Mai bine te intorci la rascruce: o batrana te striga de langa troita.";
        }

        void NotReadyObjective()
        {
            if (Story.I.HelpedIlinca)
                Story.I.SetObjective("Aduna ierburile de pe malurile lacului si du-le la coliba Ilincai (est).", "coliba");
            else if (Story.I.RefusedIlinca)
                Story.I.SetObjective("Gaseste cheia cabanei in ruinele cetatii (vest de rascruce). Atentie la lupi!", "ruine");
            else
                Story.I.SetObjective("Intoarce-te la rascruce: o batrana te striga de langa troita.", "rascruce");
        }

        /// <summary>Zona dealului cabanei: cercul din jurul ei si cararea serpuita (fara iesirea din poiana).</summary>
        bool InHillZone()
        {
            Vector2 p = new Vector2(_player.position.x, _player.position.z);
            if (Exit != null && Vector2.Distance(p, new Vector2(Exit.position.x, Exit.position.z)) < ExitRadius * 2f) return false;
            if (Vector2.Distance(p, Furtuna.World.WorldLayout.Cabin) < HillRadius) return true;
            return Furtuna.World.WorldLayout.DistanceToPolyline(p, Furtuna.World.WorldLayout.CabinTrail) < TrailMargin;
        }

        void ClearHillFog()
        {
            if (_fogCleared) return;
            _fogCleared = true;
            if (HillFog == null) return;
            foreach (var ps in HillFog)
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Ceata te intoarce la intrarea in poiana. towardClearing: cu fata spre poiana (altfel spre rascruce).</summary>
        IEnumerator TurnedBack(string why, string fadeText, bool towardClearing)
        {
            _catching = true;
            Story.I.Say("", why, 4f);
            if (Entrance != null)
            {
                Vector3 face = transform.position - Entrance.position; face.y = 0f;
                if (!towardClearing) face = -face;
                yield return _safety.FadeTeleport(Entrance.position, Quaternion.LookRotation(face), fadeText, 1.2f);
            }
            if (Story.I.RitualStarted)
                ClearingObjective();
            else
                NotReadyObjective();
            yield return new WaitForSeconds(1f);
            _catching = false;
        }

        bool Visible()
        {
            Vector3 from = _horaCenter + Vector3.up * 1.8f;
            Vector3 to = _player.position + Vector3.up * 1.2f;
            if (Physics.Linecast(from, to, out var hit, Blockers, QueryTriggerInteraction.Ignore))
                return hit.transform == _player || hit.transform.IsChildOf(_player);
            return true;
        }

        IEnumerator Catch(string why)
        {
            _catching = true;
            Story.I.Say("", why, 3f);
            // Morfism: ielele devin siluete intunecate cu contur rosu
            SetLook(new Color(0.08f, 0.05f, 0.06f, 0.75f), new Color(1f, 0.15f, 0.1f));
            if (_lantern != null) _lantern.SetOn(false);
            var torch = _player.GetComponentInChildren<Torch>();
            if (torch != null) torch.SetLit(false);
            yield return new WaitForSeconds(1.2f);
            _catches++;
            // Se stinge o lumanare; la a treia, ielele te iau in hora (Game Over, se reia poiana)
            if (Story.I.LoseLife("Ielele te-au luat in hora pana in zori..."))
            {
                SetLook(new Color(0.9f, 0.95f, 1f, 0.32f), new Color(0.85f, 0.92f, 1f));
                yield break; // _catching ramane true pana la reluare (OnRestart)
            }
            if (Entrance != null)
            {
                Vector3 face = transform.position - Entrance.position; face.y = 0f;
                yield return _safety.FadeTeleport(Entrance.position, Quaternion.LookRotation(face), "Ielele te-au prins in hora...", 1.5f);
            }
            SetLook(new Color(0.9f, 0.95f, 1f, 0.32f), new Color(0.85f, 0.92f, 1f));
            if (_catches == 1) Story.I.Say("Mihai (in soapta)", "Acum sunt atente... te aud si cand alergi. Mergi incet.", 5f);
            yield return new WaitForSeconds(1.5f);
            _catching = false;
        }

        void OnRestart()
        {
            if (Story.I.IeleDone) return;
            StopAllCoroutines();
            _catches = 0;
            _catching = false;
            SetLook(new Color(0.9f, 0.95f, 1f, 0.32f), new Color(0.85f, 0.92f, 1f));
        }

        void SetLook(Color body, Color rim)
        {
            if (IeleRenderers == null) return;
            foreach (var r in IeleRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor(ColorId, body);
                _block.SetColor(RimId, rim);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
