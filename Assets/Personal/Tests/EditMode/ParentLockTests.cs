using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class ParentLockTests
    {
        sealed class Online : ICloudAccount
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
        public void Password_HashVerifies_NotStoredPlain()
        {
            var f = new SaveFile();
            Assert.IsFalse(ParentPassword.Set(f, "a@b.c", "short"));
            Assert.IsTrue(ParentPassword.Set(f, "a@b.c", "hunter22"));
            Assert.IsTrue(ParentPassword.Check(f, "hunter22"));
            Assert.IsFalse(ParentPassword.Check(f, "hunter23"));
            Assert.IsFalse(ParentPassword.Check(f, ""));
            StringAssert.DoesNotContain("hunter22", f.parentPwHash);
            Assert.AreEqual("a@b.c", f.parentEmail);
            ParentPassword.Clear(f);
            Assert.IsFalse(ParentPassword.IsSet(f));
        }

        [Test]
        public void Mode_GuestWhenCloudUnavailable_AccountWhenAvailable()
        {
            var f = new SaveFile();
            CloudAccount.Current = new NullCloudAccount();
            ParentLock.EnterAccountMode(f, "a@b.c", "hunter22");
            Assert.AreEqual(ParentMode.Guest, ParentLock.Mode(f), "no backend: always PIN");
            Assert.IsFalse(ParentLock.NeedsChoice(f));
            CloudAccount.Current = new Online();
            Assert.AreEqual(ParentMode.Account, ParentLock.Mode(f));
            ParentLock.EnterGuestMode(f);
            Assert.AreEqual(ParentMode.Guest, ParentLock.Mode(f));
            Assert.IsFalse(ParentPassword.IsSet(f));
            Assert.IsFalse(ParentPin.IsSet(f));
        }

        [Test]
        public void FirstUse_OffersChoice_OnlyWhenOnlineAndNothingSet()
        {
            var f = new SaveFile();
            CloudAccount.Current = new NullCloudAccount();
            Assert.IsFalse(ParentLock.NeedsChoice(f));
            CloudAccount.Current = new Online();
            Assert.IsTrue(ParentLock.NeedsChoice(f));
            ParentPin.Set(f, "1234");
            Assert.IsFalse(ParentLock.NeedsChoice(f), "existing PIN keeps the PIN gate");
        }

        [Test]
        public void CloudCode_HasNoGateFields_ManualCodeKeepsPinOnly()
        {
            var f = new SaveFile();
            ParentPin.Set(f, "1234");
            ParentLock.EnterAccountMode(f, "a@b.c", "hunter22");
            Assert.IsTrue(SaveCode.TryDecode(SaveCode.Encode(SaveCode.Strip(f, true)), out var cloud, out _));
            Assert.AreEqual("", cloud.parentPinHash);
            Assert.AreEqual("", cloud.parentPwHash);
            Assert.AreEqual("", cloud.parentEmail);
            Assert.AreEqual(0, cloud.parentMode);
            var manual = SaveCode.Strip(f, false);
            Assert.AreEqual(f.parentPinHash, manual.parentPinHash);
            Assert.AreEqual("", manual.parentPwHash);
            Assert.IsTrue(ParentPassword.IsSet(f), "source untouched");
        }

        [Test]
        public void Restore_KeepsDeviceGateFields()
        {
            var d1 = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "skisafe-lock-" + System.Guid.NewGuid().ToString("N"));
            var d2 = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "skisafe-lock-" + System.Guid.NewGuid().ToString("N"));
            var phone = new ProfileStore(d1); phone.Load();
            var tablet = new ProfileStore(d2); tablet.Load();
            ParentPin.Set(phone.Data, "1234");
            ParentPin.Set(tablet.Data, "9999");
            ParentLock.EnterAccountMode(tablet.Data, "a@b.c", "hunter22");
            Assert.IsTrue(tablet.ImportCode(phone.ExportCloudCode(), out var err, true), err);
            Assert.IsTrue(ParentPin.Check(tablet.Data, "9999"));
            Assert.IsTrue(ParentPassword.Check(tablet.Data, "hunter22"));
            Assert.AreEqual(1, tablet.Data.parentMode);
        }
    }
}
