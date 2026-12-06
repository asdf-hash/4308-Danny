using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Keeps a fixed UI label in the current language: sets the text now and again on every <see cref="Loc.Changed"/>.
    /// For labels whose text depends on game state (counters, toasts, results), the owner refreshes them instead.
    /// </summary>
    public class LocLabel : MonoBehaviour
    {
        public string key;
        TMP_Text text;

        public static TMP_Text Bind(TMP_Text t, string key)
        {
            if (t == null) return null;
            var l = t.GetComponent<LocLabel>() ?? t.gameObject.AddComponent<LocLabel>();
            l.key = key;
            l.text = t;
            l.Refresh();
            return t;
        }

        void OnEnable()
        {
            Loc.Changed += OnChanged;
            if (text == null) text = GetComponent<TMP_Text>();   // saved in a scene (built by an editor builder): find it again
            if (text != null) Refresh();
        }
        void OnDisable() => Loc.Changed -= OnChanged;
        void OnChanged(Lang _) => Refresh();
        void Refresh() { if (text != null && !string.IsNullOrEmpty(key)) text.text = Loc.Get(key); }
    }
}
