using System.IO;
using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class SaveCodeTests
    {
        static SaveFile Sample()
        {
            var f = new SaveFile();
            var a = ProfileData.Create(new ProfileAvatar(AvatarAnimal.Penguin, 3), AgeTier.Little, Lang.ZhHans);
            a.RecordStars("gearup", 3);
            a.Unlock("poles.gold");
            var b = ProfileData.Create(new ProfileAvatar(AvatarAnimal.Beaver, 1), AgeTier.Big, Lang.En);
            f.profiles.Add(a);
            f.profiles.Add(b);
            f.activeId = b.id;
            return f;
        }

        [Test]
        public void RoundTrip()
        {
            var f = Sample();
            string code = SaveCode.Encode(f);
            StringAssert.StartsWith(SaveCode.Prefix, code);
            Assert.IsTrue(SaveCode.TryDecode(code, out var g, out var err), err);
            Assert.AreEqual(2, g.profiles.Count);
            Assert.AreEqual(f.activeId, g.activeId);
            Assert.AreEqual(f.profiles[0].id, g.profiles[0].id);
            Assert.AreEqual(Lang.ZhHans, g.profiles[0].Lang);
            Assert.AreEqual(3, g.profiles[0].GetStars("gearup"));
            Assert.IsTrue(g.profiles[0].IsUnlocked("poles.gold"));
            Assert.AreEqual(f.profiles[1].avatar, g.profiles[1].avatar);
        }

        [Test]
        public void PastedWithWhitespace_StillDecodes()
        {
            string code = SaveCode.Encode(Sample());
            string messy = "  " + code.Substring(0, 20) + "\n" + code.Substring(20, 15) + " \r\n" + code.Substring(35) + "\n";
            Assert.IsTrue(SaveCode.TryDecode(messy, out _, out var err), err);
        }

        [Test]
        public void CutOrMistyped_Rejected()
        {
            string code = SaveCode.Encode(Sample());
            Assert.IsFalse(SaveCode.TryDecode(code.Substring(0, code.Length - 6), out _, out _), "truncated");
            char c = code[code.Length / 2];
            string typo = code.Substring(0, code.Length / 2) + (c == 'A' ? 'B' : 'A') + code.Substring(code.Length / 2 + 1);
            Assert.IsFalse(SaveCode.TryDecode(typo, out _, out _), "one char changed");
            Assert.IsFalse(SaveCode.TryDecode("hello", out _, out _));
            Assert.IsFalse(SaveCode.TryDecode("", out _, out _));
        }

        [Test]
        public void StoreExportImport_AcrossDevices()
        {
            string d1 = Path.Combine(Path.GetTempPath(), "SkiSafeA_" + System.Guid.NewGuid().ToString("N"));
            string d2 = Path.Combine(Path.GetTempPath(), "SkiSafeB_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var phone = new ProfileStore(d1); phone.Load();
                var p = phone.Create(new ProfileAvatar(AvatarAnimal.Rabbit, 5), AgeTier.Little);
                p.RecordStars("gearup", 2);
                phone.Save();

                var tablet = new ProfileStore(d2); tablet.Load();
                tablet.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Big);
                Assert.IsTrue(tablet.ImportCode(phone.ExportCode(), out var err), err);
                Assert.AreEqual(1, tablet.Profiles.Count, "import replaces");
                Assert.AreEqual(p.id, tablet.Active.id);

                var reload = new ProfileStore(d2); reload.Load();
                Assert.AreEqual(2, reload.Active.GetStars("gearup"), "import was saved");
                Assert.IsFalse(reload.ImportCode("SKI1-garbage", out _));
                Assert.AreEqual(1, reload.Profiles.Count, "bad code leaves data alone");
            }
            finally
            {
                if (Directory.Exists(d1)) Directory.Delete(d1, true);
                if (Directory.Exists(d2)) Directory.Delete(d2, true);
            }
        }
    }
}
