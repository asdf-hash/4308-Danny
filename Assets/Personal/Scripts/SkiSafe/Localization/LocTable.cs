using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The string table as an asset. Generated from <c>Assets/Personal/Localization/strings.csv</c> by the editor
    /// (SkiSafe.EditorTools.LocTableBuilder) into <c>Resources/SkiSafe/LocTable.asset</c>. Never edit the asset; edit the CSV.
    /// </summary>
    public class LocTable : ScriptableObject
    {
        public const string ResourcePath = "SkiSafe/LocTable";

        [SerializeField] List<LocEntry> entries = new List<LocEntry>();
        Dictionary<string, LocEntry> map;

        public IReadOnlyList<LocEntry> Entries => entries;

        public void SetEntries(List<LocEntry> list)
        {
            entries = list ?? new List<LocEntry>();
            map = null;
        }

        public LocEntry Find(string key)
        {
            if (map == null)
            {
                map = new Dictionary<string, LocEntry>();
                foreach (var e in entries) if (e != null && !string.IsNullOrEmpty(e.key)) map[e.key] = e;
            }
            return key != null && map.TryGetValue(key, out var r) ? r : null;
        }

        void OnEnable() { map = null; }
    }
}
