using UnityEngine;

namespace Furtuna.World
{
    /// <summary>
    /// Trimite cerul curent catre shaderul apei (reflexia de pe lac si parau).
    /// Ciclul zi-noapte va schimba Sky si Intensity cand se lasa seara sau vine furtuna.
    /// </summary>
    [ExecuteAlways]
    public class SkyReflection : MonoBehaviour
    {
        static readonly int SkyCubeId = Shader.PropertyToID("_FurtunaSkyCube");
        static readonly int SkyIntensityId = Shader.PropertyToID("_FurtunaSkyIntensity");
        static readonly int SkyRotationId = Shader.PropertyToID("_FurtunaSkyRotation");

        [Tooltip("Cerul care se reflecta in apa")]
        public Cubemap Sky;

        [Range(0f, 2f)] public float Intensity = 1f;

        [Tooltip("Aceeasi rotatie ca a materialului de skybox (grade)")]
        public float Rotation;

        void OnEnable() => Apply();
        void OnValidate() => Apply();
        void Update() => Apply();

        public void Apply()
        {
            if (Sky != null) Shader.SetGlobalTexture(SkyCubeId, Sky);
            Shader.SetGlobalFloat(SkyIntensityId, Intensity);
            Shader.SetGlobalFloat(SkyRotationId, Rotation * Mathf.Deg2Rad);
        }
    }
}
