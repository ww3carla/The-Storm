using UnityEngine;

namespace Furtuna.Atmosfera
{
    /// <summary>
    /// Morfism de aparitie / disparitie pentru fantome (shaderul Furtuna/Ghost, proprietatea _Dissolve).
    /// Appear() si Vanish() fac trecerea lin; Visible e starea dorita.
    /// </summary>
    public class Dissolve : MonoBehaviour
    {
        public float Seconds = 1.8f;
        public bool Visible = true;
        public bool DisableWhenGone = false;

        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        float _value;

        void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _block = new MaterialPropertyBlock();
            _value = Visible ? 0f : 1f;
            Apply();
        }

        public void Appear() { Visible = true; enabled = true; }
        public void Vanish() { Visible = false; enabled = true; }
        public void Toggle() { if (Visible) Vanish(); else Appear(); }

        void Update()
        {
            float target = Visible ? 0f : 1f;
            _value = Mathf.MoveTowards(_value, target, Time.deltaTime / Mathf.Max(Seconds, 0.01f));
            Apply();
            if (!Visible && DisableWhenGone && _value >= 1f) gameObject.SetActive(false);
        }

        void Apply()
        {
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetFloat(DissolveId, _value);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
