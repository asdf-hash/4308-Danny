using NUnit.Framework;
using SkiSafe.EditorTools;

namespace SkiSafe.Tests
{
    /// <summary>Every string key the 1b systems use exists in the CSV with English.</summary>
    public class LocKeys1bTests
    {
        static readonly string[] Keys =
        {
            "ui.ok", "ui.close", "parent.gate.title", "parent.gate.question", "parent.gate.wrong",
            "parent.pin.enter", "parent.pin.create", "parent.pin.confirm", "parent.pin.wrong", "parent.pin.length",
            "parent.pin.mismatch", "parent.pin.forgot", "settings.change_pin",
            "settings.title", "settings.no_profile", "settings.profile", "settings.switch_profile", "settings.tier",
            "settings.tier.little", "settings.tier.big", "settings.text", "settings.on", "settings.off",
            "settings.language", "settings.lost_rule", "settings.more", "settings.skip_level", "settings.reset_progress",
            "settings.delete_profile", "settings.tap_again", "settings.savecode", "settings.savecode.help",
            "settings.savecode.export", "settings.savecode.import", "settings.savecode.copied", "settings.savecode.empty",
            "settings.savecode.confirm", "settings.savecode.imported", "settings.savecode.bad",
            "instructor.hello", "instructor.look", "instructor.good", "instructor.try_again", "stars.unlocked",
        };

        [Test]
        public void KeysExistWithEnglish()
        {
            var r = LocCsv.Parse(System.IO.File.ReadAllText(LocTableBuilder.CsvPath));
            var missing = new System.Collections.Generic.List<string>();
            foreach (var k in Keys)
            {
                var e = r.entries.Find(x => x.key == k);
                if (e == null || string.IsNullOrWhiteSpace(e.en)) missing.Add(k);
            }
            foreach (AvatarAnimal a in System.Enum.GetValues(typeof(AvatarAnimal)))
                if (!r.entries.Exists(x => x.key == "avatar." + a.ToString().ToLowerInvariant())) missing.Add("avatar." + a);
            foreach (var id in LostRules.Ids)
            {
                if (!r.entries.Exists(x => x.key == LostRules.Key(id))) missing.Add(LostRules.Key(id));
                if (!r.entries.Exists(x => x.key == LostRules.Key(id) + ".name")) missing.Add(LostRules.Key(id) + ".name");
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }
    }
}
