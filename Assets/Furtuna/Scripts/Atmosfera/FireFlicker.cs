using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Face o lumina sa paplaie ca un foc: intensitatea si pozitia variaza dupa zgomot Perlin.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FireFlicker : MonoBehaviour
    {
        public float BaseIntensity = 2.5f;
        [Range(0f, 1f)] public float Amount = 0.35f;
        public float Speed = 9f;
        public float Wobble = 0.06f;

        Light _light;
        Vector3 _origin;
        float _seed;

        void Awake()
        {
            _light = GetComponent<Light>();
            _origin = transform.localPosition;
            _seed = Random.value * 100f;
        }

        void Update()
        {
            float t = Time.time * Speed + _seed;
            float n = Mathf.PerlinNoise(t, _seed) * 0.7f + Mathf.PerlinNoise(t * 2.7f, _seed + 5f) * 0.3f;
            _light.intensity = BaseIntensity * (1f - Amount + Amount * 2f * n);
            transform.localPosition = _origin + new Vector3(
                (Mathf.PerlinNoise(t * 0.6f, 1f) - 0.5f) * Wobble,
                (Mathf.PerlinNoise(t * 0.6f, 2f) - 0.5f) * Wobble,
                (Mathf.PerlinNoise(t * 0.6f, 3f) - 0.5f) * Wobble);
        }
    }
}
