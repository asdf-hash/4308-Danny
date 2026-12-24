using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class CloudAccountTests
    {
        sealed class Fake : ICloudAccount
        {
            public bool IsAvailable => true;
            public bool IsSignedIn => false;
            public string Email => "";
            public void SignIn(string e, string p, System.Action<bool, string> d) { }
            public void CreateAccount(string e, string p, System.Action<bool, string> d) { }
            public void SendPasswordReset(string e, System.Action<bool, string> d) { }
            public void SignOut() { }
            public void DeleteAccount(string p, System.Action<bool, string> d) { }
            public void Upload(string c, System.Action<bool, string> d) { }
            public void Download(System.Action<bool, string> d) { }
        }

        ICloudAccount saved;
        [SetUp] public void SetUp() => saved = CloudAccount.Current;
        [TearDown] public void TearDown() => CloudAccount.Current = saved;

        [Test]
        public void Default_IsNull_Unavailable()
        {
            CloudAccount.Current = null;
            Assert.IsInstanceOf<NullCloudAccount>(CloudAccount.Current);
            Assert.IsFalse(CloudAccount.Current.IsAvailable);
            Assert.IsFalse(CloudAccount.Current.IsSignedIn);
            Assert.IsFalse(CloudAccount.ShowSettingsRow);
        }

        [Test]
        public void NullAccount_CallsFail()
        {
            var n = new NullCloudAccount();
            int calls = 0;
            n.SignIn("a", "b", (ok, m) => { Assert.IsFalse(ok); calls++; });
            n.CreateAccount("a", "b", (ok, m) => { Assert.IsFalse(ok); calls++; });
            n.Upload("x", (ok, m) => { Assert.IsFalse(ok); calls++; });
            n.Download((ok, m) => { Assert.IsFalse(ok); calls++; });
            n.SendPasswordReset("a", (ok, m) => { Assert.IsFalse(ok); calls++; });
            n.DeleteAccount("b", (ok, m) => { Assert.IsFalse(ok); calls++; });
            n.SignOut();
            Assert.AreEqual(6, calls);
        }

        [Test]
        public void SettingsRow_ShownOnlyWhenAvailable()
        {
            CloudAccount.Current = new Fake();
            Assert.IsTrue(CloudAccount.ShowSettingsRow);
            CloudAccount.Current = new NullCloudAccount();
            Assert.IsFalse(CloudAccount.ShowSettingsRow);
        }
    }
}
