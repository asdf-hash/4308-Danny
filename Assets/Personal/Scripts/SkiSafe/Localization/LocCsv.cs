using System.Collections.Generic;
using System.Text;

namespace SkiSafe
{
    /// <summary>
    /// Parses the string table CSV (RFC 4180: quoted fields may hold commas, quotes as "" and line breaks).
    /// Header must include <c>key,en,fr,zh-Hans</c> (any order; extra columns like <c>notes</c> are ignored).
    /// Blank lines and lines whose key starts with <c>#</c> are skipped. Write "\n" in a cell for a line break.
    /// </summary>
    public static class LocCsv
    {
        public class Result
        {
            public readonly List<LocEntry> entries = new List<LocEntry>();
            public readonly List<string> errors = new List<string>();
        }

        public static Result Parse(string text)
        {
            var res = new Result();
            var rows = SplitRows(text ?? "");
            if (rows.Count == 0) { res.errors.Add("empty CSV"); return res; }

            var header = rows[0];
            int ki = -1, ei = -1, fi = -1, zi = -1;
            for (int i = 0; i < header.Count; i++)
            {
                switch (header[i].Trim().TrimStart('﻿').ToLowerInvariant())
                {
                    case "key": ki = i; break;
                    case "en": ei = i; break;
                    case "fr": fi = i; break;
                    case "zh-hans": zi = i; break;
                }
            }
            if (ki < 0 || ei < 0 || fi < 0 || zi < 0) { res.errors.Add("header must have key,en,fr,zh-Hans"); return res; }

            var seen = new HashSet<string>();
            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                string key = Cell(row, ki).Trim();
                if (key.Length == 0 || key.StartsWith("#")) continue;
                if (!seen.Add(key)) { res.errors.Add("duplicate key '" + key + "' (row " + (r + 1) + ")"); continue; }
                res.entries.Add(new LocEntry
                {
                    key = key,
                    en = Unescape(Cell(row, ei)),
                    fr = Unescape(Cell(row, fi)),
                    zh = Unescape(Cell(row, zi)),
                });
            }
            return res;
        }

        static string Cell(List<string> row, int i) => i < row.Count ? row[i] : "";

        static string Unescape(string s) => s.Replace("\\n", "\n");

        static List<List<string>> SplitRows(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false, any = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cell.Append(c);
                    continue;
                }
                switch (c)
                {
                    case '"': quoted = true; any = true; break;
                    case ',': row.Add(cell.ToString()); cell.Clear(); any = true; break;
                    case '\r': break;
                    case '\n':
                        row.Add(cell.ToString()); cell.Clear();
                        if (any || row.Count > 1 || row[0].Length > 0) rows.Add(row);
                        row = new List<string>(); any = false;
                        break;
                    default: cell.Append(c); any = true; break;
                }
            }
            if (any || cell.Length > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
