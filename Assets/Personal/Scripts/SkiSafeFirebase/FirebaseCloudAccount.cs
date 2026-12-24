using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using UnityEngine;

namespace SkiSafe.Cloud
{
    /// <summary>
    /// Firebase email/password sign-in plus the save code in Firestore document users/{uid} (field "saveCode").
    /// Android + editor (not with the WebGL target: that uses <see cref="WebCloudAccount"/>); compiled only when SKISAFE_FIREBASE is defined (Firebase DLLs present). No analytics.
    /// </summary>
    public sealed class FirebaseCloudAccount : ICloudAccount
    {
        const string Area = "cloud";
        bool ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            var acct = new FirebaseCloudAccount();
            CloudAccount.Current = acct;
            acct.Init();
        }

        void Init()
        {
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(t =>
            {
                ready = !t.IsFaulted && !t.IsCanceled && t.Result == DependencyStatus.Available;
                if (ready) Log.Info(Area, "firebase ready");
                else Log.Warn(Area, "firebase unavailable: " + (t.Exception != null ? t.Exception.GetBaseException().Message : t.Result.ToString()));
            });
        }

        FirebaseUser User => ready ? FirebaseAuth.DefaultInstance.CurrentUser : null;

        public bool IsAvailable => ready;
        public bool IsSignedIn => User != null;
        public string Email => User?.Email ?? "";

        public void SignIn(string email, string password, Action<bool, string> done)
        {
            if (!ready) { done?.Invoke(false, "unavailable"); return; }
            FirebaseAuth.DefaultInstance.SignInWithEmailAndPasswordAsync(email, password)
                .ContinueWithOnMainThread(t => Finish(t, "signed in", done));
        }

        public void CreateAccount(string email, string password, Action<bool, string> done)
        {
            if (!ready) { done?.Invoke(false, "unavailable"); return; }
            FirebaseAuth.DefaultInstance.CreateUserWithEmailAndPasswordAsync(email, password)
                .ContinueWithOnMainThread(t => Finish(t, "account created", done));
        }

        void Finish(System.Threading.Tasks.Task t, string what, Action<bool, string> done)
        {
            if (t.IsFaulted || t.IsCanceled)
            {
                string msg = Describe(t.Exception);
                Log.Warn(Area, what + " failed: " + msg);
                done?.Invoke(false, msg);
                return;
            }
            Log.State(Area, "signed out", "signed in");
            done?.Invoke(true, "");
        }

        /// <summary>The AuthError name (e.g. EmailAlreadyInUse), which <see cref="CloudErrors"/> turns into a readable line.</summary>
        static string Describe(AggregateException e)
        {
            var b = e?.GetBaseException();
            return b is FirebaseException f ? ((AuthError)f.ErrorCode).ToString() : b != null ? b.Message : "cancelled";
        }

        public void SendPasswordReset(string email, Action<bool, string> done)
        {
            if (!ready) { done?.Invoke(false, "unavailable"); return; }
            FirebaseAuth.DefaultInstance.SendPasswordResetEmailAsync(email).ContinueWithOnMainThread(t =>
            {
                bool ok = !t.IsFaulted && !t.IsCanceled;
                Log.Info(Area, ok ? "password reset sent" : "password reset failed");
                done?.Invoke(ok, ok ? "" : Describe(t.Exception));
            });
        }

        public void SignOut()
        {
            if (!IsSignedIn) return;
            FirebaseAuth.DefaultInstance.SignOut();
            Log.State(Area, "signed in", "signed out");
        }

        /// <summary>Password check (fresh sign-in), then the backup, then the account. A failure on the way leaves the account usable, so it can be tried again.</summary>
        public void DeleteAccount(string password, Action<bool, string> done)
        {
            var user = User;
            if (user == null) { done?.Invoke(false, "not signed in"); return; }
            var doc = Doc();
            void Then(System.Threading.Tasks.Task task, string what, Action next) => task.ContinueWithOnMainThread(t =>
            {
                if (!t.IsFaulted && !t.IsCanceled) { next(); return; }
                string msg = Describe(t.Exception);
                Log.Warn(Area, what + " failed: " + msg);
                done?.Invoke(false, msg);
            });
            Then(user.ReauthenticateAsync(EmailAuthProvider.GetCredential(user.Email, password)), "delete account (password)", () =>
                Then(doc.DeleteAsync(), "delete backup", () =>
                    Then(user.DeleteAsync(), "delete account", () =>
                    {
                        Log.Info(Area, "account deleted");
                        SignOut();
                        done?.Invoke(true, "");
                    })));
        }

        DocumentReference Doc() => FirebaseFirestore.DefaultInstance.Collection("users").Document(User.UserId);

        public void Upload(string saveCode, Action<bool, string> done)
        {
            if (!IsSignedIn) { done?.Invoke(false, "not signed in"); return; }
            var data = new Dictionary<string, object> { { "saveCode", saveCode }, { "updated", FieldValue.ServerTimestamp } };
            Doc().SetAsync(data).ContinueWithOnMainThread(t =>
            {
                bool ok = !t.IsFaulted && !t.IsCanceled;
                Log.Info(Area, ok ? "uploaded " + saveCode.Length + " chars" : "upload failed");
                done?.Invoke(ok, ok ? "" : (t.Exception != null ? t.Exception.GetBaseException().Message : "cancelled"));
            });
        }

        public void Download(Action<bool, string> done)
        {
            if (!IsSignedIn) { done?.Invoke(false, "not signed in"); return; }
            Doc().GetSnapshotAsync().ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled)
                {
                    done?.Invoke(false, t.Exception != null ? t.Exception.GetBaseException().Message : "cancelled");
                    return;
                }
                if (!t.Result.Exists || !t.Result.TryGetValue("saveCode", out string code) || string.IsNullOrEmpty(code))
                {
                    Log.Info(Area, "no backup found");
                    done?.Invoke(false, "none");
                    return;
                }
                Log.Info(Area, "downloaded " + code.Length + " chars");
                done?.Invoke(true, code);
            });
        }
    }
}
