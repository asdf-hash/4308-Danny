using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Localized strings. <c>Loc.Get("gearup.title")</c> returns the current language's text, falling back to
    /// English when the translation is blank. Every UI string and spoken line goes through here.
    /// A missing key returns the key itself (so it shows up on screen) and logs a warning once.
    /// </summary>
    public static class Loc
    {
        const string Area = "loc";

        static LocTable table;
        static Lang current = Lang.En;
        static readonly HashSet<string> warned = new HashSet<string>();

        public static event Action<Lang> Changed;

        public static Lang Current
        {
            get => current;
            set
            {
                if (value == current) return;
                Log.State(Area + ".lang", LangInfo.Code(current), LangInfo.Code(value));
                current = value;
                Changed?.Invoke(value);
            }
        }

        /// <summary>The table in use; loaded from Resources on first use unless set with <see cref="UseTable"/>.</summary>
        public static LocTable Table
        {
            get
            {
                if (table == null)
                {
                    table = Resources.Load<LocTable>(LocTable.ResourcePath);
                    if (table == null)
                    {
                        Log.Error(Area, "no LocTable at Resources/" + LocTable.ResourcePath + " (menu: Ski Safe > Rebuild Localization)");
                        table = ScriptableObject.CreateInstance<LocTable>();
                    }
                }
                return table;
            }
        }

        /// <summary>For tests and tools: use a specific table (null = reload from Resources next time).</summary>
        public static void UseTable(LocTable t)
        {
            table = t;
            warned.Clear();
        }

        public static bool Has(string key) => Table.Find(key) != null;

        public static string Get(string key) => Get(key, current);

        public static string Get(string key, Lang lang)
        {
            var e = Table.Find(key);
            if (e == null)
            {
                if (warned.Add(key)) Log.Warn(Area, "missing key '" + key + "'");
                return key;
            }
            var s = e.Get(lang);
            if (!string.IsNullOrEmpty(s)) return s;
            return string.IsNullOrEmpty(e.en) ? key : e.en;
        }

        /// <summary>Get + string.Format, e.g. <c>Loc.Format("gearup.worn", 3)</c>.</summary>
        public static string Format(string key, params object[] args)
        {
            var s = Get(key);
            try { return string.Format(s, args); }
            catch (FormatException)
            {
                Log.Warn(Area, "bad format in '" + key + "' for " + LangInfo.Code(current));
                return s;
            }
        }
    }
}
