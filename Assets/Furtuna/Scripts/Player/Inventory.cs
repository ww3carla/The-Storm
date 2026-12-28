using System.Collections.Generic;
using UnityEngine;

namespace Furtuna.Player
{
    /// <summary>
    /// Inventar simplu: obiecte numarate dupa nume (ex. "lemne" x3, "scandura" x3, "jucaria lui Mihai").
    /// Se afiseaza discret in coltul din stanga jos.
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        readonly Dictionary<string, int> _items = new Dictionary<string, int>();
        GUIStyle _style;

        public void Add(string item, int count = 1)
        {
            _items.TryGetValue(item, out int n);
            _items[item] = n + count;
        }

        public bool Has(string item, int count = 1) => _items.TryGetValue(item, out int n) && n >= count;
        public int Count(string item) => _items.TryGetValue(item, out int n) ? n : 0;

        public bool Remove(string item, int count = 1)
        {
            if (!Has(item, count)) return false;
            _items[item] -= count;
            if (_items[item] <= 0) _items.Remove(item);
            return true;
        }

        void OnGUI()
        {
            Furtuna.UI.Ui.Begin();
            if (_items.Count == 0) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            // deasupra butonului "H Taste" din coltul stanga-jos
            float y = Furtuna.UI.Ui.H - 58f - 22f * _items.Count;
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(13, y - 21, 400, 24), "Ai la tine:", _style);
            _style.normal.textColor = new Color(1f, 0.75f, 0.45f);
            GUI.Label(new Rect(12, y - 22, 400, 24), "Ai la tine:", _style);
            foreach (var kv in _items)
            {
                string t = kv.Value > 1 ? $"{kv.Key} x{kv.Value}" : kv.Key;
                _style.normal.textColor = Color.black;
                GUI.Label(new Rect(13, y + 1, 400, 24), t, _style);
                _style.normal.textColor = new Color(1f, 0.93f, 0.8f);
                GUI.Label(new Rect(12, y, 400, 24), t, _style);
                y += 22f;
            }
        }
    }
}
