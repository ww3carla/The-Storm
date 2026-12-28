using System.Collections;
using Furtuna.Atmosfera;
using Furtuna.Player;
using UnityEngine;
using UnityEngine.AI;

namespace Furtuna.Joc
{
    /// <summary>
    /// Obstacolul 3: pricoliciul (sotul mort al Ilincai, lup urias). Porneste dupa o liniste scurta,
    /// accelereaza treptat, musca tare. In cabana nu poate intra cu usa inchisa;
    /// cand se aprinde focul, fuge si se preface in cenusa.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class PricoliciAI : MonoBehaviour
    {
        public float StartSpeed = 5.5f;
        public float MaxSpeed = 8f;
        public float RampSeconds = 20f;
        public float SpawnBehind = 30f;
        public float BiteDamage = 35f;
        public float KnockBack = 8f;
        public float CatchDistance = 1.9f;
        public Bounds CabinZone;          // interiorul cabanei (in lume)
        public Transform CabinPatrol;     // punct langa fereastra, unde da tarcoale
        public Weather Weather;
        public Animator Animator;
        public ParticleSystem Ash;
        public AudioSource Howl;

        NavMeshAgent _agent;
        Transform _player;
        PlayerController _pc;
        PlayerHealth _health;
        bool _active, _fleeing;
        float _chaseStart, _cooldown;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            gameObject.SetActive(false);
        }

        public void Begin()
        {
            if (Story.I.PricoliciStarted) return;
            Story.I.PricoliciStarted = true;
            var p = GameObject.FindWithTag("Player");
            _player = p.transform;
            _pc = p.GetComponent<PlayerController>();
            _health = p.GetComponent<PlayerHealth>();
            var safety = p.GetComponent<PlayerSafety>();
            if (safety != null) safety.OnRespawned += ResetBehindPlayer;
            Story.I.OnChapterRestart += ResetBehindPlayer;
            Story.I.StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            // Linistea dinaintea urmaririi: ploaia se opreste cateva secunde
            float rain = Weather != null ? Weather.RainTarget : 0f;
            if (Weather != null) { Weather.RainTarget = 0f; Weather.RainRampSeconds = 2f; }
            yield return new WaitForSeconds(4f);
            gameObject.SetActive(true);
            ResetBehindPlayer();
            if (Howl != null) Howl.Play();
            Story.I.Say("", "Un urlet sfasie linistea. Ceva urias vine dupa tine... FUGI!", 4f);
            Story.I.SetObjective("FUGI pe carare, sus la cabana! Intra, inchide usa (E) si aprinde focul (E)", "cabana");
            if (Weather != null) { Weather.RainRampSeconds = 18f; Weather.RainTarget = Mathf.Max(rain, 1f); }
            _active = true;
        }

        void ResetBehindPlayer()
        {
            if (_player == null || !gameObject.activeInHierarchy || _fleeing) return;
            Vector3 behind = _player.position - _player.forward * SpawnBehind;
            if (NavMesh.SamplePosition(behind, out var hit, 15f, NavMesh.AllAreas)) _agent.Warp(hit.position);
            _chaseStart = Time.time;
        }

        bool PlayerInCabin() => CabinZone.Contains(_player.position);

        void Update()
        {
            if (!_active || _player == null || !_agent.isOnNavMesh) return;

            if (Story.I.FireLit && !_fleeing) { StartCoroutine(FleeAndBurn()); return; }
            if (_fleeing) return;
            if (_stunned) { if (Animator != null) Animator.SetFloat(SpeedId, 0f, 0.15f, Time.deltaTime); return; }

            float t = Mathf.Clamp01((Time.time - _chaseStart) / RampSeconds);
            _agent.speed = Mathf.Lerp(StartSpeed, MaxSpeed, t);

            if (PlayerInCabin())
            {
                // Nu poate intra: da tarcoale pe la fereastra
                if (CabinPatrol != null) _agent.SetDestination(CabinPatrol.position);
                _agent.speed = 2.5f;
            }
            else
            {
                _agent.SetDestination(_player.position);
                float d = Vector3.Distance(transform.position, _player.position);
                if (d < CatchDistance && Time.time > _cooldown)
                {
                    _cooldown = Time.time + 2.5f;
                    var inv = _player.GetComponent<Inventory>();
                    if (inv != null && inv.Count("cutit de argint") > 0)
                    {
                        // Cutitul de argint al lui Mos Toma il opreste o singura data
                        inv.Remove("cutit de argint");
                        StartCoroutine(Stunned());
                        return;
                    }
                    if (Animator != null) Animator.SetTrigger(AttackId);
                    if (_health != null) _health.TakeDamage(BiteDamage, "Pricoliciul te-a doborat...");
                    if (_pc != null)
                    {
                        Vector3 push = _player.position - transform.position; push.y = 0f;
                        _pc.AddImpulse(push.normalized * KnockBack + Vector3.up * 2.5f);
                    }
                }
            }
            if (Animator != null) Animator.SetFloat(SpeedId, _agent.velocity.magnitude, 0.15f, Time.deltaTime);
        }

        bool _stunned;

        IEnumerator Stunned()
        {
            _stunned = true;
            Story.I.Say("", "Infigi cutitul de argint! Pricoliciul urla si se da inapoi... FUGI!", 4f);
            Vector3 away = transform.position - _player.position; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -_player.forward;
            if (NavMesh.SamplePosition(transform.position + away.normalized * 15f, out var hit, 10f, NavMesh.AllAreas))
                _agent.Warp(hit.position);
            _agent.isStopped = true;
            yield return new WaitForSeconds(4f);
            if (_agent.isOnNavMesh) _agent.isStopped = false;
            _chaseStart = Time.time;
            _stunned = false;
        }

        IEnumerator FleeAndBurn()
        {
            _fleeing = true;
            Story.I.Say("", "Pricoliciul urla de durere si fuge de lumina focului...", 4f);
            Vector3 away = transform.position - _player.position; away.y = 0f;
            if (NavMesh.SamplePosition(transform.position + away.normalized * 14f, out var hit, 10f, NavMesh.AllAreas))
            {
                _agent.speed = 6f;
                _agent.SetDestination(hit.position);
            }
            yield return new WaitForSeconds(2.5f);
            // Morfism final: lupul se face cenusa
            if (Ash != null) { Ash.transform.SetParent(null); Ash.transform.position = transform.position + Vector3.up * 0.8f; Ash.Play(); }
            Furtuna.Atmosfera.Sunete.MonstruMoare(transform.position);
            gameObject.SetActive(false);
        }
    }
}
