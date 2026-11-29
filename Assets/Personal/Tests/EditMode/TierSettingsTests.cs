using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class TierSettingsTests
    {
        [Test]
        public void Little_TwoChoices_TextOff_ExtraHelp()
        {
            Assert.AreEqual(2, AgeTierRules.ChoiceCount(AgeTier.Little));
            Assert.IsFalse(AgeTierRules.DefaultTextOn(AgeTier.Little));
            Assert.IsTrue(AgeTierRules.ExtraHelpPrompts(AgeTier.Little));
        }

        [Test]
        public void Big_FourChoices_TextOn_FewerPrompts()
        {
            Assert.AreEqual(4, AgeTierRules.ChoiceCount(AgeTier.Big));
            Assert.IsTrue(AgeTierRules.DefaultTextOn(AgeTier.Big));
            Assert.IsFalse(AgeTierRules.ExtraHelpPrompts(AgeTier.Big));
        }

        [Test]
        public void Scales_AndFreeze_AreSane()
        {
            Assert.Less(AgeTierRules.CharacterScale(AgeTier.Little), AgeTierRules.CharacterScale(AgeTier.Big));
            foreach (AgeTier t in System.Enum.GetValues(typeof(AgeTier)))
                Assert.That(AgeTierRules.FreezeTimeScale(t), Is.GreaterThan(0f).And.LessThan(0.5f));
        }

        [Test]
        public void Apply_SetsTierAndResetsTextDefault()
        {
            var p = ProfileData.Create(new ProfileAvatar(AvatarAnimal.Bear, 1), AgeTier.Little, Lang.En);
            Assert.IsFalse(p.textOn);
            AgeTierRules.Apply(p, AgeTier.Big);
            Assert.AreEqual(AgeTier.Big, p.tier);
            Assert.IsTrue(p.textOn);
            AgeTierRules.Apply(p, AgeTier.Little);
            Assert.IsFalse(p.textOn);
            Assert.DoesNotThrow(() => AgeTierRules.Apply(null, AgeTier.Big));
        }

        [Test]
        public void Subtitle_ShownWhenTextOnOrNotVoiced()
        {
            Assert.IsTrue(SubtitleBar.ShouldShow(true, true));
            Assert.IsTrue(SubtitleBar.ShouldShow(false, false));
            Assert.IsTrue(SubtitleBar.ShouldShow(true, false));
            Assert.IsFalse(SubtitleBar.ShouldShow(false, true));
        }

        [Test]
        public void LostRules_CycleAndKeys()
        {
            Assert.AreEqual(LostRules.Default, LostRules.Ids[0]);
            string id = LostRules.Default;
            for (int i = 0; i < LostRules.Ids.Length; i++) id = LostRules.Next(id);
            Assert.AreEqual(LostRules.Default, id, "cycles back");
            Assert.AreEqual("lost.rule.default", LostRules.Key("bogus"));
        }

        [Test]
        public void ReadAloud_TierDefaults_AndExplicitChoice()
        {
            var p = new ProfileData { tier = AgeTier.Little };
            Assert.AreEqual(ReadAloudMode.Everything, AgeTierRules.ReadAloud(p));
            p.tier = AgeTier.Big;
            Assert.AreEqual(ReadAloudMode.Instructor, AgeTierRules.ReadAloud(p));
            p.readAloud = ReadAloudMode.Off;
            Assert.AreEqual(ReadAloudMode.Off, AgeTierRules.ReadAloud(p));
            AgeTierRules.Apply(p, AgeTier.Little);   // tier change resets to the tier default
            Assert.AreEqual(ReadAloudMode.Everything, AgeTierRules.ReadAloud(p));
            Assert.AreEqual(ReadAloudMode.Instructor, AgeTierRules.ReadAloud(null));
        }
    }
}
