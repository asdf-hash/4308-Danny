namespace SkiSafe
{
    public enum ParentMode { Guest = 0, Account = 1 }

    /// <summary>
    /// Which lock guards the settings. Guest (default, and always when no cloud backend exists, e.g. WebGL): the PIN,
    /// nothing online. Account: email + password (Firebase), checked offline via <see cref="ParentPassword"/>.
    /// </summary>
    public static class ParentLock
    {
        public static bool CloudAvailable => CloudAccount.Current.IsAvailable;

        public static ParentMode Mode(SaveFile f) =>
            f != null && f.parentMode == (int)ParentMode.Account && ParentPassword.IsSet(f) && CloudAvailable
                ? ParentMode.Account : ParentMode.Guest;

        public static bool UsesPassword(SaveFile f) => Mode(f) == ParentMode.Account;

        /// <summary>First-time setup (no PIN, no account) on a device that can sign in: offer both.</summary>
        public static bool NeedsChoice(SaveFile f) => f != null && CloudAvailable && !ParentPin.IsSet(f) && !UsesPassword(f);

        public static void EnterAccountMode(SaveFile f, string email, string password)
        {
            if (!ParentPassword.Set(f, email, password)) return;
            f.parentMode = (int)ParentMode.Account;
            Log.State("parentlock", "guest", "account");
        }

        /// <summary>Back to the PIN; the caller signs out and asks for a new PIN.</summary>
        public static void EnterGuestMode(SaveFile f)
        {
            if (f == null) return;
            f.parentMode = (int)ParentMode.Guest;
            ParentPassword.Clear(f);
            ParentPin.Clear(f);
            Log.State("parentlock", "account", "guest");
        }
    }
}
