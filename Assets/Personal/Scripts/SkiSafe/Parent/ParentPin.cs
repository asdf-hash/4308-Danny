using System;
using System.Security.Cryptography;
using System.Text;

namespace SkiSafe
{
    /// <summary>
    /// Parent PIN (4–6 digits, set by the parent on first use) that guards the settings. Stored in the save
    /// file as a salted SHA-256, so it travels with the save code. Kids can't type text, and the PIN is entered
    /// on a keypad. Forgotten PIN: answer the multiplication question (<see cref="GateProblem"/>) to set a new one.
    /// </summary>
    public static class ParentPin
    {
        const string Area = "parentpin";
        public const int MinLength = 4;
        public const int MaxLength = 6;

        public static bool IsSet(SaveFile f) => f != null && !string.IsNullOrEmpty(f.parentPinHash);

        /// <summary>4–6 digits only.</summary>
        public static bool IsValid(string pin)
        {
            if (pin == null || pin.Length < MinLength || pin.Length > MaxLength) return false;
            foreach (char c in pin) if (c < '0' || c > '9') return false;
            return true;
        }

        public static bool Set(SaveFile f, string pin)
        {
            if (f == null || !IsValid(pin)) return false;
            var salt = new byte[8];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            f.parentPinSalt = ToHex(salt);
            f.parentPinHash = Hash(f.parentPinSalt, pin);
            Log.Info(Area, "set");
            return true;
        }

        public static bool Check(SaveFile f, string pin)
        {
            if (!IsSet(f) || !IsValid(pin)) return false;
            return Hash(f.parentPinSalt, pin) == f.parentPinHash;
        }

        public static void Clear(SaveFile f)
        {
            if (f == null) return;
            f.parentPinHash = "";
            f.parentPinSalt = "";
            Log.Info(Area, "cleared");
        }

        static string Hash(string salt, string pin)
        {
            using (var sha = SHA256.Create())
                return ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(salt + ":" + pin)));
        }

        static string ToHex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }
    }
}
