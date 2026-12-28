using UnityEngine;

namespace Furtuna.UI
{
    /// <summary>
    /// Scara comuna pentru tot textul de pe ecran (IMGUI): totul se deseneaza intr-un ecran "virtual"
    /// de Ui.W x Ui.H si se mareste cu Ui.Scale, ca scrisul sa fie mare si lizibil la orice rezolutie.
    /// Fiecare OnGUI incepe cu Ui.Begin().
    /// </summary>
    public static class Ui
    {
        /// <summary>Cat de mare e textul fata de designul initial (1 = ca inainte).</summary>
        public static float UserScale = 1.35f;

        /// <summary>Un meniu (taste, morfisme) e deschis: camera nu mai prinde mouse-ul la click.</summary>
        public static bool MenuOpen;

        public static float Scale => Mathf.Max(1f, Screen.height / 760f) * UserScale;
        public static float W => Screen.width / Scale;
        public static float H => Screen.height / Scale;

        public static void Begin()
        {
            float s = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        }
    }
}
