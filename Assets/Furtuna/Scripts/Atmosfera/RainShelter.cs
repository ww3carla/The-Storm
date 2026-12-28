using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Interiorul unei case: o cutie invizibila (BoxCollider trigger, stratul Ignore Raycast)
    /// in care picaturile de ploaie dispar. Asa ploaia nu mai trece prin acoperis.
    /// La pornire se inscrie in modulul Trigger al sistemului de ploaie (Weather.Rain).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class RainShelter : MonoBehaviour
    {
        void Start()
        {
            var col = GetComponent<BoxCollider>();
            col.isTrigger = true;
            gameObject.layer = 2; // Ignore Raycast: nu incurca interactiunile (E)

            var weather = FindAnyObjectByType<Weather>();
            if (weather == null || weather.Rain == null) return;
            var trig = weather.Rain.trigger;
            trig.enabled = true;
            trig.inside = ParticleSystemOverlapAction.Kill;
            trig.enter = ParticleSystemOverlapAction.Kill;
            trig.outside = ParticleSystemOverlapAction.Ignore;
            trig.exit = ParticleSystemOverlapAction.Ignore;
            trig.radiusScale = 1f;
            for (int i = 0; i < trig.colliderCount; i++)
                if (trig.GetCollider(i) == col) return;
            trig.AddCollider(col);
        }

        void OnDrawGizmosSelected()
        {
            var col = GetComponent<BoxCollider>();
            if (col == null) return;
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(col.center, col.size);
        }
    }
}
