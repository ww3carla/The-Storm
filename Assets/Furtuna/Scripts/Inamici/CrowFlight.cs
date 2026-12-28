using UnityEngine;

namespace Furtuna.Inamici
{
    /// <summary>
    /// Corbul Ilincai: zboara in cercuri largi deasupra lui Andrei, cu mici abateri,
    /// urmarindu-l prin padure. Animatorul primeste "flying" si directia de zbor.
    /// </summary>
    public class CrowFlight : MonoBehaviour
    {
        public float Radius = 14f;
        public float Height = 15f;
        public float Speed = 7f;
        public float FollowLag = 0.6f;
        public Animator Animator;
        public AudioSource Caw;
        public Vector2 CawInterval = new Vector2(8f, 20f);

        Transform _target;
        Vector3 _center;
        float _angle;
        float _nextCaw;

        static readonly int FlyingId = Animator.StringToHash("flying");
        static readonly int DirXId = Animator.StringToHash("flyingDirectionX");
        static readonly int DirYId = Animator.StringToHash("flyingDirectionY");

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) _target = p.transform;
            _center = _target != null ? _target.position : transform.position;
            _angle = Random.value * Mathf.PI * 2f;
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            if (Animator != null) Animator.SetBool(FlyingId, true);
            _nextCaw = Time.time + Random.Range(CawInterval.x, CawInterval.y);
        }

        void Update()
        {
            if (_target != null) _center = Vector3.Lerp(_center, _target.position, 1f - Mathf.Exp(-FollowLag * Time.deltaTime));
            _angle += Speed / Radius * Time.deltaTime;
            float wobble = Mathf.Sin(Time.time * 0.37f) * 3f;
            float r = Radius + wobble;
            Vector3 pos = _center + new Vector3(Mathf.Cos(_angle) * r, Height + Mathf.Sin(Time.time * 0.5f) * 2f, Mathf.Sin(_angle) * r);
            Vector3 vel = pos - transform.position;
            if (vel.sqrMagnitude > 0.0001f)
            {
                var look = Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, -18f); // inclinat in viraj
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-4f * Time.deltaTime));
            }
            transform.position = pos;
            if (Animator != null)
            {
                Animator.SetFloat(DirXId, -0.4f);
                Animator.SetFloat(DirYId, Mathf.Clamp(vel.y * 4f, -1f, 1f));
            }
            if (Caw != null && Time.time > _nextCaw) { Caw.Play(); _nextCaw = Time.time + Random.Range(CawInterval.x, CawInterval.y); }
        }
    }
}
