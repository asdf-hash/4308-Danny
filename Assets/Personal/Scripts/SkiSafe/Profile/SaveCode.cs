using System;
using System.Text;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Export/import save code for parents (Safari can wipe browser storage after ~7 days).
    /// Format: <c>SKI1-</c> + URL-safe base64 of (UTF-8 JSON of <see cref="SaveFile"/> + 4-byte FNV-1a checksum).
    /// Whitespace and line breaks in a pasted code are ignored. No compression: System.IO.Compression
    /// needs a native zlib that WebGL builds don't have.
    /// </summary>
    public static class SaveCode
    {
        public const string Prefix = "SKI1-";

        /// <summary>Copy without the account fields (and, for the cloud, without the PIN): nothing that guards the settings leaves the device.</summary>
        public static SaveFile Strip(SaveFile file, bool alsoPin)
        {
            var c = JsonUtility.FromJson<SaveFile>(JsonUtility.ToJson(file));
            c.parentMode = 0;
            c.parentEmail = c.parentPwHash = c.parentPwSalt = "";
            if (alsoPin) c.parentPinHash = c.parentPinSalt = "";
            return c;
        }

        public static string Encode(SaveFile file)
        {
            var json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(file));
            var bytes = new byte[json.Length + 4];
            Buffer.BlockCopy(json, 0, bytes, 0, json.Length);
            uint h = Fnv1a(json, json.Length);
            bytes[json.Length] = (byte)(h >> 24);
            bytes[json.Length + 1] = (byte)(h >> 16);
            bytes[json.Length + 2] = (byte)(h >> 8);
            bytes[json.Length + 3] = (byte)h;
            return Prefix + Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static bool TryDecode(string code, out SaveFile file, out string error)
        {
            file = null;
            error = null;
            if (string.IsNullOrWhiteSpace(code)) { error = "empty"; return false; }

            var sb = new StringBuilder(code.Length);
            foreach (char c in code) if (!char.IsWhiteSpace(c)) sb.Append(c);
            string s = sb.ToString();
            if (!s.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) { error = "not a Ski Safe code"; return false; }
            s = s.Substring(Prefix.Length).Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4) { case 2: s += "=="; break; case 3: s += "="; break; }

            byte[] bytes;
            try { bytes = Convert.FromBase64String(s); }
            catch (FormatException) { error = "not valid base64"; return false; }
            if (bytes.Length < 6) { error = "too short"; return false; }

            int n = bytes.Length - 4;
            uint want = ((uint)bytes[n] << 24) | ((uint)bytes[n + 1] << 16) | ((uint)bytes[n + 2] << 8) | bytes[n + 3];
            if (Fnv1a(bytes, n) != want) { error = "checksum mismatch (code was cut or mistyped)"; return false; }

            try { file = JsonUtility.FromJson<SaveFile>(Encoding.UTF8.GetString(bytes, 0, n)); }
            catch (Exception) { error = "bad data"; return false; }
            if (file == null || file.profiles == null) { error = "bad data"; file = null; return false; }
            if (file.version > SaveFile.CurrentVersion) { error = "made by a newer version of the game"; file = null; return false; }
            file.Sanitize();
            return true;
        }

        static uint Fnv1a(byte[] data, int count)
        {
            uint h = 2166136261;
            for (int i = 0; i < count; i++) { h ^= data[i]; h *= 16777619; }
            return h;
        }
    }
}
