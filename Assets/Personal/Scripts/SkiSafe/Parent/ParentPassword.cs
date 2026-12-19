using System;
using System.Security.Cryptography;
using System.Text;

namespace SkiSafe
{
    /// <summary>
    /// Account-mode gate secret: the account password, checked offline against a salted PBKDF2-SHA256 hash saved at
    /// sign-in / account creation. The password itself is never stored. The hash stays on the device (never uploaded).
    /// </summary>
    public static class ParentPassword
    {
        public const int MinLength = 6;   // Firebase's minimum
        const int Iterations = 10000;

        public static bool IsSet(SaveFile f) => f != null && !string.IsNullOrEmpty(f.parentPwHash);

        public static bool IsValid(string pw) => pw != null && pw.Length >= MinLength;

        public static bool Set(SaveFile f, string email, string pw)
        {
            if (f == null || !IsValid(pw)) return false;
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            f.parentPwSalt = ToHex(salt);
            f.parentPwHash = Hash(f.parentPwSalt, pw);
            f.parentEmail = email ?? "";
            Log.Info("parentpw", "set");
            return true;
        }

        public static bool Check(SaveFile f, string pw)
        {
            if (!IsSet(f) || string.IsNullOrEmpty(pw)) return false;
            return Hash(f.parentPwSalt, pw) == f.parentPwHash;
        }

        public static void Clear(SaveFile f)
        {
            if (f == null) return;
            f.parentPwHash = f.parentPwSalt = f.parentEmail = "";
        }

        static string Hash(string saltHex, string pw)
        {
            using (var kdf = new Rfc2898DeriveBytes(pw, FromHex(saltHex), Iterations, HashAlgorithmName.SHA256))
                return ToHex(kdf.GetBytes(32));
        }

        static string ToHex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        static byte[] FromHex(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length % 2 != 0) return new byte[0];
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }
    }
}
