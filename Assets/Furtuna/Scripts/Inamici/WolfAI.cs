using Furtuna.Player;
using UnityEngine;
using UnityEngine.AI;

namespace Furtuna.Inamici
{
    /// <summary>
    /// Lupul: patruleaza; cand il vede pe Andrei se opreste, maraie si ochii i se aprind (avertizare),
    /// apoi il urmareste. Daca ajunge langa el, il musca (ranire + impingere) si se retrage.
    /// Fuge de lanterna (din fata, de aproape) si de foc.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class WolfAI : MonoBehaviour
    {
        public enum State { Patrol, Alert, Chase, Retreat, Flee }

        [Header("Viteze (m/s) - Andrei alearga cu 6.5")]
        public float PatrolSpeed = 1.4f;
        public float ChaseSpeed = 5.2f;
        public float FleeSpeed = 7f;

        [Header("Simturi")]
        public float SightRange = 16f;
        public float SightAngle = 100f;
        public float HearRunningRange = 7f;
        public float AlertSeconds = 1.6f;
        public float LoseInterestRange = 28f;
        public float GiveUpSeconds = 12f;
        public float CatchDistance = 1.3f;
        public LayerMask SightBlockers = ~0;

        [Header("Muscatura")]
        public float BiteDamage = 22f;
        public float KnockBack = 6f;
        public float RetreatSeconds = 4f;

        [Header("Frica")]
        public float LanternFearRange = 12f;
        public float FireFearRange = 7f;
        public float FleeSeconds = 5f;

        [Header("Patrulare")]
        public Transform[] Waypoints;
        public float WaitAtWaypoint = 2f;

        public Animator Animator;
        public Light EyeGlow;
        public Renderer[] EyeMeshes;
        public AudioSource Growl;
        public State Current { get; private set; } = State.Patrol;

        NavMeshAgent _agent;
        Transform _player;
        PlayerController _pc;
        PlayerHealth _health;
        Lantern _lantern;
        int _wp;
        float _waitUntil, _stateUntil, _chaseStarted;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");

        void Start()
        {
            _agent = GetComponent<NavMeshAgent>();
            var p = GameObject.FindWithTag("Player");
            if (p != null) { _player = p.transform; _pc = p.GetComponent<PlayerController>(); _lantern = p.GetComponent<Lantern>(); _health = p.GetComponent<PlayerHealth>(); }
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            _wp = Random.Range(0, Mathf.Max(1, Waypoints?.Length ?? 1));
            _home = transform.position;
            if (Furtuna.Joc.Story.I != null) Furtuna.Joc.Story.I.OnChapterRestart += ResetWolf;
            GoToWaypoint();
        }

        Vector3 _home;

        /// <summary>Dupa Game Over: lupul se intoarce la locul lui si patruleaza linistit.</summary>
        void ResetWolf()
        {
            if (this == null || _agent == null || !isActiveAndEnabled) return;
            _agent.Warp(_home);
            _waitUntil = 0f;
            SetState(State.Patrol);
            GoToWaypoint();
        }

        void SetState(State s, float seconds = 0f)
        {
            Current = s;
            _stateUntil = Time.time + seconds;
            if (s == State.Chase) _chaseStarted = Time.time;
            if (s == State.Alert && Growl != null) Growl.Play();
        }

        void Update()
        {
            if (_player == null || !_agent.isOnNavMesh) return;
            float dist = Vector3.Distance(transform.position, _player.position);

            if (Current != State.Flee && (LitByLantern(dist) || NearFire())) StartFleeing();

            switch (Current)
            {
                case State.Patrol:
                    _agent.speed = PatrolSpeed;
                    if (CanSensePlayer(dist)) { SetState(State.Alert, AlertSeconds); _agent.ResetPath(); break; }
                    if (!_agent.pathPending && _agent.remainingDistance < 0.6f)
                    {
                        if (_waitUntil <= 0f) _waitUntil = Time.time + WaitAtWaypoint;
                        else if (Time.time > _waitUntil) { _waitUntil = 0f; _wp = (_wp + 1) % Mathf.Max(1, Waypoints.Length); GoToWaypoint(); }
                    }
                    break;

                case State.Alert:
                    // Se opreste, se uita la Andrei si maraie, apoi porneste
                    FaceTarget(_player.position);
                    if (Time.time > _stateUntil) SetState(State.Chase);
                    break;

                case State.Chase:
                    _agent.speed = ChaseSpeed;
                    _agent.SetDestination(_player.position);
                    if (dist < CatchDistance) Bite();
                    else if (dist > LoseInterestRange || Time.time - _chaseStarted > GiveUpSeconds) { SetState(State.Patrol); GoToWaypoint(); }
                    break;

                case State.Retreat:
                case State.Flee:
                    _agent.speed = FleeSpeed;
                    if (Time.time > _stateUntil) { SetState(State.Patrol); GoToWaypoint(); }
                    break;
            }

            if (EyeGlow != null)
            {
                bool angry = Current == State.Alert || Current == State.Chase;
                EyeGlow.intensity = Mathf.MoveTowards(EyeGlow.intensity, angry ? 0.6f : 0f, Time.deltaTime * 3f);
                EyeGlow.enabled = EyeGlow.intensity > 0.01f;
                if (EyeMeshes != null) foreach (var r in EyeMeshes) if (r != null) r.enabled = EyeGlow.enabled;
            }
            if (Animator != null) Animator.SetFloat(SpeedId, _agent.velocity.magnitude, 0.15f, Time.deltaTime);
        }

        void FaceTarget(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * Time.deltaTime);
        }

        bool CanSensePlayer(float dist)
        {
            if (_pc != null && _pc.IsRunning && dist < HearRunningRange) return true;
            if (dist > SightRange) return false;
            Vector3 to = _player.position - transform.position;
            if (Vector3.Angle(transform.forward, to) > SightAngle * 0.5f) return false;
            Vector3 eye = transform.position + Vector3.up * 0.8f;
            Vector3 target = _player.position + Vector3.up * 1.2f;
            if (Physics.Linecast(eye, target, out var hit, SightBlockers, QueryTriggerInteraction.Ignore))
                return hit.transform == _player || hit.transform.IsChildOf(_player);
            return true;
        }

        bool LitByLantern(float dist)
        {
            if (_lantern == null || !_lantern.IsOn || _lantern.Spot == null || dist > LanternFearRange) return false;
            Vector3 toWolf = (transform.position + Vector3.up * 0.5f) - _lantern.Spot.transform.position;
            return Vector3.Angle(_lantern.Spot.transform.forward, toWolf) < _lantern.Spot.spotAngle * 0.5f;
        }

        bool NearFire()
        {
            foreach (var f in FireRegistry.Fires)
                if (f != null && f.isActiveAndEnabled && Vector3.Distance(f.transform.position, transform.position) < FireFearRange) return true;
            return false;
        }

        void RunAwayFromPlayer(float distance)
        {
            Vector3 away = transform.position - _player.position; away.y = 0f;
            Vector3 target = transform.position + away.normalized * distance;
            if (NavMesh.SamplePosition(target, out var hit, 8f, NavMesh.AllAreas)) _agent.SetDestination(hit.position);
        }

        void StartFleeing()
        {
            SetState(State.Flee, FleeSeconds);
            RunAwayFromPlayer(18f);
        }

        void Bite()
        {
            if (Animator != null) Animator.SetTrigger(AttackId);
            if (_health != null) _health.TakeDamage(BiteDamage, "Lupii te-au doborat...");
            if (_pc != null)
            {
                Vector3 push = _player.position - transform.position; push.y = 0f;
                _pc.AddImpulse(push.normalized * KnockBack + Vector3.up * 2f);
            }
            SetState(State.Retreat, RetreatSeconds);
            RunAwayFromPlayer(10f);
        }

        void GoToWaypoint()
        {
            if (Waypoints == null || Waypoints.Length == 0 || !_agent.isOnNavMesh) return;
            _agent.SetDestination(Waypoints[_wp].position);
        }
    }
}
