using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Tine un efect (ploaia, ceata joasa) deasupra camerei, fara sa preia rotatia ei,
    /// ca ploaia sa cada mereu vertical.
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        public Vector3 Offset = new Vector3(0f, 14f, 0f);
        [Tooltip("Cat de mult in fata camerei se muta efectul (m)")]
        public float Lead = 6f;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f) fwd.Normalize();
            transform.SetPositionAndRotation(cam.transform.position + Offset + fwd * Lead, Quaternion.identity);
        }
    }
}
