namespace SkiSafe
{
    /// <summary>Turns a backend's error (web API code such as EMAIL_EXISTS, or the SDK's AuthError name) into a CSV key a parent can act on.</summary>
    public static class CloudErrors
    {
        static readonly (string part, string key)[] Table =
        {
            ("emailexists", "cloud.err.exists"), ("emailalreadyinuse", "cloud.err.exists"),
            ("invalidlogincredentials", "cloud.err.wrong"), ("invalidcredential", "cloud.err.wrong"), ("wrongpassword", "cloud.err.wrong"),
            ("invalidpassword", "cloud.err.wrong"), ("emailnotfound", "cloud.err.wrong"), ("usernotfound", "cloud.err.wrong"),
            ("invalidemail", "cloud.err.email"), ("missingemail", "cloud.err.email"),
            ("weakpassword", "cloud.err.weak"), ("passworddoesnotmeet", "cloud.err.weak"),
            ("toomany", "cloud.err.too_many"),
            ("userdisabled", "cloud.err.disabled"),
            ("network", "cloud.err.network"),
            ("tokenexpired", "cloud.err.expired"), ("invalidrefreshtoken", "cloud.err.expired"), ("notsignedin", "cloud.err.expired"),
        };

        public static string Key(string message)
        {
            string m = (message ?? "").Replace("_", "").Replace(" ", "").Replace("-", "").ToLowerInvariant();
            foreach (var (part, key) in Table) if (m.Contains(part)) return key;
            return "cloud.failed";
        }

        /// <summary>Good enough to catch typing slips; Firebase has the final word.</summary>
        public static bool LooksLikeEmail(string e)
        {
            if (string.IsNullOrEmpty(e) || e.IndexOf(' ') >= 0) return false;
            int at = e.IndexOf('@');
            return at > 0 && at == e.LastIndexOf('@') && e.IndexOf('.', at) > at + 1 && !e.EndsWith(".");
        }
    }
}
