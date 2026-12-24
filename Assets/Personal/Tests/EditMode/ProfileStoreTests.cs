using System.IO;
using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class ProfileStoreTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "SkiSafeTests_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        ProfileStore Fresh()
        {
            var s = new ProfileStore(dir);
            s.Load();
            return s;
        }

        [Test]
        public void Name_IsCleaned()
        {
            Assert.AreEqual("", ProfileName.Clean(null));
            Assert.AreEqual("Zoé-Anne", ProfileName.Clean("  Zoé-Anne  "));
            Assert.AreEqual("bMia", ProfileName.Clean("<b>Mia"));
            Assert.AreEqual(ProfileName.MaxLength, ProfileName.Clean(new string('a', 40)).Length);
        }

        [Test]
        public void EmptyFolder_LoadsEmptySave()
        {
            var s = Fresh();
            Assert.AreEqual(0, s.Profiles.Count);
            Assert.IsNull(s.Active);
        }

        [Test]
        public void SaveLoad_RoundTripsAllFields()
        {
            var s = Fresh();
            var p = s.Create(new ProfileAvatar(AvatarAnimal.Owl, 2), AgeTier.Big, Lang.Fr);
            Assert.IsNotNull(p);
            p.RecordStars("gearup", 2);
            p.Unlock("skis.stripes");
            p.outfit.Add(new OutfitPiece { slot = "jacket", item = "jacket", color = 3, pattern = 1 });
            p.skinTone = 4;
            p.lostRule = "resortA";
            p.textOn = false;
            s.Save();

            var t = Fresh();
            Assert.AreEqual(1, t.Profiles.Count);
            var q = t.Active;
            Assert.AreEqual(p.id, q.id);
            Assert.AreEqual(new ProfileAvatar(AvatarAnimal.Owl, 2), q.avatar);
            Assert.AreEqual(AgeTier.Big, q.tier);
            Assert.AreEqual(Lang.Fr, q.Lang);
            Assert.AreEqual(2, q.GetStars("gearup"));
            Assert.IsTrue(q.IsUnlocked("skis.stripes"));
            Assert.AreEqual(1, q.outfit.Count);
            Assert.AreEqual(3, q.outfit[0].color);
            Assert.AreEqual(4, q.skinTone);
            Assert.AreEqual("resortA", q.lostRule);
            Assert.IsFalse(q.textOn);
        }

        [Test]
        public void TierSetsTextDefault()
        {
            var s = Fresh();
            Assert.IsFalse(s.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Little).textOn);
            Assert.IsTrue(s.Create(new ProfileAvatar(AvatarAnimal.Fox, 1), AgeTier.Big).textOn);
        }

        [Test]
        public void MultiProfile_SwitchRemovePersist()
        {
            var s = Fresh();
            var a = s.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Little);
            var b = s.Create(new ProfileAvatar(AvatarAnimal.Bear, 4), AgeTier.Big);
            Assert.AreEqual(b.id, s.Active.id, "new profile becomes active");
            Assert.IsTrue(s.SetActive(a.id));
            a.RecordStars("gearup", 3);
            s.Save();

            var t = Fresh();
            Assert.AreEqual(2, t.Profiles.Count);
            Assert.AreEqual(a.id, t.Active.id);
            Assert.AreEqual(3, t.Active.GetStars("gearup"));
            Assert.AreEqual(0, t.Profiles[1].GetStars("gearup"), "stars are per profile");

            Assert.IsTrue(t.Remove(a.id));
            Assert.AreEqual(b.id, t.Active.id, "removing the active profile picks another");
            Assert.AreEqual(1, Fresh().Profiles.Count);
        }

        [Test]
        public void DuplicateOrInvalidAvatar_Rejected()
        {
            var s = Fresh();
            Assert.IsNotNull(s.Create(new ProfileAvatar(AvatarAnimal.Moose, 1), AgeTier.Little));
            Assert.IsNull(s.Create(new ProfileAvatar(AvatarAnimal.Moose, 1), AgeTier.Big));
            Assert.IsNull(s.Create(new ProfileAvatar(AvatarAnimal.Moose, 99), AgeTier.Big));
            Assert.IsNotNull(s.Create(new ProfileAvatar(AvatarAnimal.Moose, 2), AgeTier.Big));
        }

        [Test]
        public void MaxProfiles_Enforced()
        {
            var s = Fresh();
            for (int i = 0; i < ProfileStore.MaxProfiles; i++)
                Assert.IsNotNull(s.Create(new ProfileAvatar((AvatarAnimal)i, 0), AgeTier.Little));
            Assert.IsNull(s.Create(new ProfileAvatar(AvatarAnimal.Raccoon, 5), AgeTier.Little));
        }

        [Test]
        public void StarsKeepBest()
        {
            var p = ProfileData.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Little, Lang.En);
            Assert.IsTrue(p.RecordStars("gearup", 2));
            Assert.IsFalse(p.RecordStars("gearup", 1));
            Assert.IsTrue(p.RecordStars("gearup", 5));
            Assert.AreEqual(3, p.GetStars("gearup"), "clamped to 3");
        }

        [Test]
        public void CorruptFile_FallsBackToBackup()
        {
            var s = Fresh();
            var a = s.Create(new ProfileAvatar(AvatarAnimal.Fox, 0), AgeTier.Little);
            s.Create(new ProfileAvatar(AvatarAnimal.Owl, 0), AgeTier.Little); // second save makes a .bak with 1 profile
            File.WriteAllText(s.FilePath, "{ not json");

            var t = Fresh();
            Assert.AreEqual(1, t.Profiles.Count);
            Assert.AreEqual(a.id, t.Profiles[0].id);
            Assert.IsTrue(File.Exists(s.FilePath + ".corrupt"));
        }
    }
}
