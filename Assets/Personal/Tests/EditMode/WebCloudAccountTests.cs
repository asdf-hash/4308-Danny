using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>The WebGL Firebase backend against scripted answers, plus its error lines and form checks. No network.</summary>
    public class WebCloudAccountTests
    {
        sealed class FakeWeb : IWebRequester
        {
            public readonly List<string> Calls = new List<string>();
            public readonly List<string> Bodies = new List<string>();
            public readonly List<string> Bearers = new List<string>();
            public readonly Queue<(long, string)> Answers = new Queue<(long, string)>();
            public void Send(string method, string url, string body, string contentType, string bearer, Action<long, string> done)
            {
                Calls.Add(method + " " + url); Bodies.Add(body); Bearers.Add(bearer);
                var (c, t) = Answers.Dequeue();
                done(c, t);
            }
        }

        const string Config = "{\"project_info\":{\"project_id\":\"demo\"},\"client\":[{\"api_key\":[{\"current_key\":\"K\"}]}]}";
        const string SignedIn = "{\"idToken\":\"T1\",\"refreshToken\":\"R1\",\"expiresIn\":\"3600\",\"localId\":\"u1\",\"email\":\"a@b.ca\"}";

        FakeWeb web;
        WebCloudAccount acct;
        double now;
        string savedSession;
        bool ok; string msg; int done;
        void Done(bool o, string m) { ok = o; msg = m; done++; }

        [SetUp]
        public void SetUp()
        {
            savedSession = PlayerPrefs.GetString(WebCloudAccount.SessionKey, "");
            PlayerPrefs.DeleteKey(WebCloudAccount.SessionKey);
            web = new FakeWeb(); now = 0; done = 0;
            acct = New();
            acct.Configure(FirebaseWebConfig.Parse(Config));
        }

        [TearDown]
        public void TearDown()
        {
            if (savedSession.Length > 0) PlayerPrefs.SetString(WebCloudAccount.SessionKey, savedSession);
            else PlayerPrefs.DeleteKey(WebCloudAccount.SessionKey);
        }

        WebCloudAccount New() => new WebCloudAccount(web) { Now = () => now };

        void SignIn() { web.Answers.Enqueue((200, SignedIn)); acct.SignIn("a@b.ca", "secret1", Done); Assert.IsTrue(ok, msg); }

        [Test]
        public void Config_MissingOrBroken_IsNull_AndTurnsAccountsOff()
        {
            Assert.IsNull(FirebaseWebConfig.Parse(null));
            Assert.IsNull(FirebaseWebConfig.Parse("<html>404</html>"));
            Assert.IsNull(FirebaseWebConfig.Parse("{}"));
            var a = New();
            Assert.IsTrue(a.IsAvailable, "still loading: the lock must not fall back to a new PIN");
            a.SignIn("a@b.ca", "secret1", Done);
            Assert.AreEqual(0, done, "waits for the config");
            a.Configure(null);
            Assert.AreEqual(1, done);
            Assert.IsFalse(ok);
            Assert.IsFalse(a.IsAvailable);
        }

        [Test]
        public void SignIn_StaysSignedIn_NeverStoresThePassword()
        {
            SignIn();
            StringAssert.Contains("accounts:signInWithPassword?key=K", web.Calls[0]);
            var next = New();   // next visit
            next.Configure(FirebaseWebConfig.Parse(Config));
            Assert.IsTrue(next.IsSignedIn);
            Assert.AreEqual("a@b.ca", next.Email);
            StringAssert.DoesNotContain("secret1", PlayerPrefs.GetString(WebCloudAccount.SessionKey));
            next.SignOut();
            Assert.IsFalse(next.IsSignedIn);
            Assert.IsFalse(PlayerPrefs.HasKey(WebCloudAccount.SessionKey));
        }

        [Test]
        public void Create_ExistingEmail_SaysSo()
        {
            web.Answers.Enqueue((400, "{\"error\":{\"code\":400,\"message\":\"EMAIL_EXISTS\"}}"));
            acct.CreateAccount("a@b.ca", "secret1", Done);
            StringAssert.Contains("accounts:signUp", web.Calls[0]);
            Assert.IsFalse(ok);
            Assert.IsFalse(acct.IsSignedIn);
            Assert.AreEqual("cloud.err.exists", CloudErrors.Key(msg));
        }

        [Test]
        public void UploadDownload_UseOwnDocumentAndToken()
        {
            SignIn();
            web.Answers.Enqueue((200, "{}"));
            acct.Upload("SKI1-abc", Done);
            Assert.IsTrue(ok, msg);
            StringAssert.StartsWith("PATCH https://firestore.googleapis.com/v1/projects/demo/databases/(default)/documents/users/u1?", web.Calls[1]);
            StringAssert.Contains("\"saveCode\":{\"stringValue\":\"SKI1-abc\"}", web.Bodies[1]);
            Assert.AreEqual("T1", web.Bearers[1]);
            web.Answers.Enqueue((200, "{\"name\":\"x\",\"fields\":{\"saveCode\":{\"stringValue\":\"SKI1-abc\"}}}"));
            acct.Download(Done);
            Assert.IsTrue(ok);
            Assert.AreEqual("SKI1-abc", msg);
            web.Answers.Enqueue((404, "{\"error\":{\"message\":\"not found\"}}"));
            acct.Download(Done);
            Assert.IsFalse(ok);
            Assert.AreEqual("none", msg);
        }

        [Test]
        public void ExpiredToken_IsRefreshed_AndARefusedOneSignsOut()
        {
            SignIn();
            now = 4000;
            web.Answers.Enqueue((200, "{\"id_token\":\"T2\",\"refresh_token\":\"R2\",\"expires_in\":\"3600\"}"));
            web.Answers.Enqueue((200, "{}"));
            acct.Upload("SKI1-abc", Done);
            Assert.IsTrue(ok, msg);
            StringAssert.Contains("refresh_token=R1", web.Bodies[1]);
            Assert.AreEqual("T2", web.Bearers[2]);

            now = 9000;
            web.Answers.Enqueue((0, ""));   // offline: keep the session
            acct.Upload("SKI1-abc", Done);
            Assert.IsFalse(ok);
            Assert.AreEqual("cloud.err.network", CloudErrors.Key(msg));
            Assert.IsTrue(acct.IsSignedIn);
            web.Answers.Enqueue((400, "{\"error\":{\"message\":\"TOKEN_EXPIRED\"}}"));
            acct.Upload("SKI1-abc", Done);
            Assert.IsFalse(acct.IsSignedIn);
            Assert.AreEqual("cloud.err.expired", CloudErrors.Key(msg));
        }

        [Test]
        public void Delete_ChecksPassword_ThenBackup_ThenAccount()
        {
            SignIn();
            web.Answers.Enqueue((400, "{\"error\":{\"message\":\"INVALID_LOGIN_CREDENTIALS\"}}"));
            acct.DeleteAccount("wrong12", Done);
            Assert.IsFalse(ok);
            Assert.AreEqual("cloud.err.wrong", CloudErrors.Key(msg));
            Assert.AreEqual(2, web.Calls.Count, "a wrong password deletes nothing");
            Assert.IsTrue(acct.IsSignedIn);

            web.Answers.Enqueue((200, SignedIn.Replace("T1", "T9")));
            web.Answers.Enqueue((200, "{}"));
            web.Answers.Enqueue((200, "{}"));
            acct.DeleteAccount("secret1", Done);
            Assert.IsTrue(ok, msg);
            StringAssert.Contains("accounts:signInWithPassword", web.Calls[2]);
            Assert.AreEqual("DELETE https://firestore.googleapis.com/v1/projects/demo/databases/(default)/documents/users/u1", web.Calls[3]);
            Assert.AreEqual("T9", web.Bearers[3]);
            StringAssert.Contains("accounts:delete?key=K", web.Calls[4]);
            StringAssert.Contains("\"idToken\":\"T9\"", web.Bodies[4]);
            Assert.IsFalse(acct.IsSignedIn);
            Assert.IsFalse(PlayerPrefs.HasKey(WebCloudAccount.SessionKey));
        }

        [Test]
        public void Delete_BackupFails_KeepsTheAccount()
        {
            SignIn();
            web.Answers.Enqueue((200, SignedIn));
            web.Answers.Enqueue((0, ""));
            acct.DeleteAccount("secret1", Done);
            Assert.IsFalse(ok);
            Assert.AreEqual("cloud.err.network", CloudErrors.Key(msg));
            Assert.AreEqual(3, web.Calls.Count, "the account itself is not touched");
            Assert.IsTrue(acct.IsSignedIn);
        }

        [Test]
        public void Errors_WebCodesAndSdkNames_HaveALine()
        {
            foreach (var (m, key) in new[] { ("INVALID_LOGIN_CREDENTIALS", "wrong"), ("WrongPassword", "wrong"), ("EmailAlreadyInUse", "exists"), ("NetworkRequestFailed", "network"),
                ("WEAK_PASSWORD : Password should be at least 6 characters", "weak"), ("TOO_MANY_ATTEMPTS_TRY_LATER : later", "too_many"), ("TooManyRequests", "too_many"), ("InvalidEmail", "email") })
            {
                Assert.AreEqual("cloud.err." + key, CloudErrors.Key(m), m);
                Assert.IsTrue(Loc.Has(CloudErrors.Key(m)), "no text for " + CloudErrors.Key(m));
            }
            Assert.AreEqual("cloud.failed", CloudErrors.Key("HTTP 500"));
        }

        [Test]
        public void Form_CatchesSlipsBeforeSending()
        {
            Assert.IsNull(CloudPanel.Problem("mom@mail.ca", "secret1", "secret1", true, true));
            Assert.IsNull(CloudPanel.Problem("mom@mail.ca", "", "", false, false));
            Assert.IsNotNull(CloudPanel.Problem("", "", "", true, false));
            Assert.IsNotNull(CloudPanel.Problem("mom@mail", "secret1", "", true, false));
            Assert.IsNotNull(CloudPanel.Problem("mom@mail.ca", "abc", "", true, false));
            Assert.AreEqual(Loc.Get("cloud.err.mismatch"), CloudPanel.Problem("mom@mail.ca", "secret1", "secret2", true, true));
        }
    }
}
