using System.Collections.Generic;
using UnityEngine;

namespace Furtuna.Inamici
{
    /// <summary>
    /// Pus pe fiecare foc (vatra, focul colibei, torta). Lupii si pricoliciul il folosesc ca sa stie de ce sa fuga.
    /// </summary>
    public class FireRegistry : MonoBehaviour
    {
        public static readonly List<FireRegistry> Fires = new List<FireRegistry>();
        void OnEnable() => Fires.Add(this);
        void OnDisable() => Fires.Remove(this);
    }
}
