using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>Roteste incet un grup in jurul centrului (hora ielelor). Viteza in grade pe secunda.</summary>
    public class SlowSpin : MonoBehaviour
    {
        public float DegreesPerSecond = 8f;
        public float BobAmplitude = 0.12f;
        public float BobSpeed = 0.8f;
        Vector3 _origin;

        void Awake() => _origin = transform.position;

        void Update()
        {
            transform.Rotate(0f, DegreesPerSecond * Time.deltaTime, 0f, Space.World);
            transform.position = _origin + Vector3.up * (Mathf.Sin(Time.time * BobSpeed) * BobAmplitude);
        }
    }
}
