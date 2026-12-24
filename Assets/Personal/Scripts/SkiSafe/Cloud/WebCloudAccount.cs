using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Firebase email / password sign-in and the cloud save over Firebase's web API (no SDK: the Unity SDK has no WebGL
    /// version). Same account and same Firestore document (users/{uid}, "saveCode") as the Android backend.
    /// Stays signed in between visits: only the refresh token, uid and email are kept (PlayerPrefs), never the password.
    /// </summary>
    public sealed class WebCloudAccount : ICloudAccount
    {
        const string Area = "cloud", Json = "application/json", Form = "application/x-www-form-urlencoded";
        public const string SessionKey = "SkiSafe.Cloud.Session";

        readonly IWebRequester web;
        readonly List<Action> waiting = new List<Action>();   // calls made before the config file arrived
        FirebaseWebConfig config;
        bool configTried;
        Session session;
        string idToken;
        double idTokenUntil;

        /// <summary>Seconds on a clock that only moves forward (tests replace it).</summary>
        public Func<double> Now = () => Time.realtimeSinceStartupAsDouble;

#if UNITY_WEBGL
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            if (Application.isBatchMode) return;   // tests bring their own account
            var web = WebRequester.Create();
            var acct = new WebCloudAccount(web);
            CloudAccount.Current = acct;
            string url = Application.streamingAssetsPath + "/" + FirebaseWebConfig.FileName;
            if (!url.Contains("://")) url = new Uri(url).AbsoluteUri;   // editor: a plain file path
            web.Send("GET", url, null, null, null, (code, text) => acct.Configure(code >= 200 && code < 300 ? FirebaseWebConfig.Parse(text) : null));
        }
#endif

        public WebCloudAccount(IWebRequester web)
        {
            this.web = web;
            string saved = PlayerPrefs.GetString(SessionKey, "");
            if (saved.Length > 0) session = Parse<Session>(saved);
            if (session != null && string.IsNullOrEmpty(session.refreshToken)) session = null;
        }

        /// <summary>The config file arrived (null = there is none: no accounts in this build).</summary>
        public void Configure(FirebaseWebConfig c)
        {
            config = c;
            configTried = true;
            if (c != null) Log.Info(Area, "firebase web ready" + (string.IsNullOrEmpty(c.AuthEmulator) ? "" : " (emulator)"));
            else Log.Warn(Area, "firebase web unavailable: no usable " + FirebaseWebConfig.FileName);
            var calls = waiting.ToArray();
            waiting.Clear();
            foreach (var call in calls) call();
        }

        // true while the config is still loading, so the grown-ups' lock never falls back to "choose a new PIN" for a moment
        public bool IsAvailable => config != null || !configTried;
        public bool IsSignedIn => session != null && IsAvailable;
        public string Email => session != null ? session.email ?? "" : "";

        void WhenReady(Action<bool, string> done, Action call)
        {
            if (!configTried) { waiting.Add(() => WhenReady(done, call)); return; }
            if (config == null) { done?.Invoke(false, "unavailable"); return; }
            call();
        }

        // ───────────── account ─────────────

        public void SignIn(string email, string password, Action<bool, string> done) => Enter("signInWithPassword", "sign in", email, password, done);

        public void CreateAccount(string email, string password, Action<bool, string> done) => Enter("signUp", "create account", email, password, done);

        void Enter(string method, string what, string email, string password, Action<bool, string> done) => WhenReady(done, () =>
        {
            string body = JsonUtility.ToJson(new Credentials { email = email, password = password, returnSecureToken = true });
            web.Send("POST", config.AccountUrl(method), body, Json, null, (code, text) =>
            {
                var r = Ok(code) ? Parse<SignedIn>(text) : null;
                if (r == null || string.IsNullOrEmpty(r.idToken) || string.IsNullOrEmpty(r.refreshToken)) { Fail(what, code, text, done); return; }
                Keep(r.idToken, r.expiresIn, new Session { refreshToken = r.refreshToken, uid = r.localId, email = string.IsNullOrEmpty(r.email) ? email : r.email });
                Log.State(Area, "signed out", "signed in");
                done?.Invoke(true, "");
            });
        });

        public void SendPasswordReset(string email, Action<bool, string> done) => WhenReady(done, () =>
            web.Send("POST", config.AccountUrl("sendOobCode"), JsonUtility.ToJson(new ResetRequest { requestType = "PASSWORD_RESET", email = email }), Json, null, (code, text) =>
            {
                if (!Ok(code)) { Fail("password reset", code, text, done); return; }
                Log.Info(Area, "password reset sent");
                done?.Invoke(true, "");
            }));

        public void SignOut()
        {
            if (session == null) return;
            session = null;
            idToken = null;
            PlayerPrefs.DeleteKey(SessionKey);
            PlayerPrefs.Save();
            Log.State(Area, "signed in", "signed out");
        }

        /// <summary>Fresh sign-in (checks the password), then the backup, then the account. A failure on the way leaves the account usable, so it can be tried again.</summary>
        public void DeleteAccount(string password, Action<bool, string> done) => WhenReady(done, () =>
        {
            if (session == null) { done?.Invoke(false, "not signed in"); return; }
            string body = JsonUtility.ToJson(new Credentials { email = session.email, password = password, returnSecureToken = true });
            web.Send("POST", config.AccountUrl("signInWithPassword"), body, Json, null, (code, text) =>
            {
                var r = Ok(code) ? Parse<SignedIn>(text) : null;
                if (r == null || string.IsNullOrEmpty(r.idToken) || string.IsNullOrEmpty(r.localId)) { Fail("delete account (password)", code, text, done); return; }
                web.Send("DELETE", config.UserDocUrl(r.localId), null, null, r.idToken, (code2, text2) =>
                {
                    if (!Ok(code2) && code2 != 404) { Fail("delete backup", code2, text2, done); return; }
                    web.Send("POST", config.AccountUrl("delete"), JsonUtility.ToJson(new DeleteRequest { idToken = r.idToken }), Json, null, (code3, text3) =>
                    {
                        if (!Ok(code3)) { Fail("delete account", code3, text3, done); return; }
                        Log.Info(Area, "account deleted");
                        SignOut();
                        done?.Invoke(true, "");
                    });
                });
            });
        });

        void Keep(string token, string seconds, Session s)
        {
            idToken = token;
            idTokenUntil = Now() + (int.TryParse(seconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 3600) - 60;
            session = s;
            PlayerPrefs.SetString(SessionKey, JsonUtility.ToJson(s));
            PlayerPrefs.Save();
        }

        /// <summary>Runs the call with a valid token (they last an hour; a new one comes from the refresh token).</summary>
        void WithToken(Action<bool, string> done, Action<string> call) => WhenReady(done, () =>
        {
            if (session == null) { done?.Invoke(false, "not signed in"); return; }
            if (idToken != null && Now() < idTokenUntil) { call(idToken); return; }
            var asked = session;
            web.Send("POST", config.TokenUrl, "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(asked.refreshToken), Form, null, (code, text) =>
            {
                if (session != asked) { done?.Invoke(false, "not signed in"); return; }   // signed out meanwhile
                var r = Ok(code) ? Parse<Refreshed>(text) : null;
                if (r == null || string.IsNullOrEmpty(r.id_token))
                {
                    if (code == 400 || code == 403) SignOut();   // password changed, account deleted or disabled
                    Fail("refresh sign-in", code, text, done);
                    return;
                }
                Keep(r.id_token, r.expires_in, new Session { refreshToken = string.IsNullOrEmpty(r.refresh_token) ? asked.refreshToken : r.refresh_token, uid = asked.uid, email = asked.email });
                call(idToken);
            });
        });

        // ───────────── cloud save ─────────────

        public void Upload(string saveCode, Action<bool, string> done) => WithToken(done, token =>
        {
            var doc = new Doc { fields = new Fields { saveCode = new Str { stringValue = saveCode }, updated = new Stamp { timestampValue = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) } } };
            string url = config.UserDocUrl(session.uid) + "?updateMask.fieldPaths=saveCode&updateMask.fieldPaths=updated";
            web.Send("PATCH", url, JsonUtility.ToJson(doc), Json, token, (code, text) =>
            {
                if (!Ok(code)) { Fail("upload", code, text, done); return; }
                Log.Info(Area, "uploaded " + saveCode.Length + " chars");
                done?.Invoke(true, "");
            });
        });

        public void Download(Action<bool, string> done) => WithToken(done, token =>
            web.Send("GET", config.UserDocUrl(session.uid), null, null, token, (code, text) =>
            {
                string save = Ok(code) ? Parse<Doc>(text)?.fields?.saveCode?.stringValue : null;
                if (code == 404 || (Ok(code) && string.IsNullOrEmpty(save))) { Log.Info(Area, "no backup found"); done?.Invoke(false, "none"); return; }
                if (!Ok(code)) { Fail("download", code, text, done); return; }
                Log.Info(Area, "downloaded " + save.Length + " chars");
                done?.Invoke(true, save);
            }));

        // ───────────── answers ─────────────

        static bool Ok(long code) => code >= 200 && code < 300;

        static void Fail(string what, long code, string text, Action<bool, string> done)
        {
            var e = code == 0 ? null : Parse<ErrorReply>(text)?.error;
            string msg = code == 0 ? "NETWORK" : !string.IsNullOrEmpty(e?.message) ? e.message : "HTTP " + code;
            Log.Warn(Area, what + " failed: " + msg);
            done?.Invoke(false, msg);
        }

        static T Parse<T>(string json) where T : class
        {
            try { return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

#pragma warning disable 0649   // filled by JsonUtility
        [Serializable] class Session { public string refreshToken, uid, email; }
        [Serializable] class Credentials { public string email, password; public bool returnSecureToken; }
        [Serializable] class ResetRequest { public string requestType, email; }
        [Serializable] class DeleteRequest { public string idToken; }
        [Serializable] class SignedIn { public string idToken, refreshToken, expiresIn, localId, email; }
        [Serializable] class Refreshed { public string id_token, refresh_token, expires_in; }
        [Serializable] class ErrorReply { public ErrorBody error; }
        [Serializable] class ErrorBody { public string message; }
        [Serializable] class Doc { public Fields fields; }
        [Serializable] class Fields { public Str saveCode; public Stamp updated; }
        [Serializable] class Str { public string stringValue; }
        [Serializable] class Stamp { public string timestampValue; }
#pragma warning restore 0649
    }
}
