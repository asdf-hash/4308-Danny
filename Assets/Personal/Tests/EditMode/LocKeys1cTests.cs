using System.Collections.Generic;
using NUnit.Framework;
using SkiSafe.EditorTools;

namespace SkiSafe.Tests
{
    /// <summary>Every string key Gear Up, boot and map use (1c) exists in the CSV with English.</summary>
    public class LocKeys1cTests
    {
        static readonly string[] Keys =
        {
            "ui.map", "ui.grownups", "ui.cancel", "ui.list_sep", "ui.done", "ui.try_again", "ui.start", "ui.play_again",
            "ui.home", "ui.new_best", "ui.remember", "ui.tips_header", "ui.score",
            "gearup.title", "gearup.subtitle", "gearup.wardrobe", "gearup.worn", "gearup.finish_anyway",
            "gearup.tip.1", "gearup.tip.2", "gearup.tip.3", "gearup.hint", "gearup.hint.little",
            "gearup.toast.wrong_penalty", "gearup.toast.missing_one", "gearup.toast.missing_many",
            "gearup.result.1", "gearup.result.2", "gearup.result.3",
            "gearup.remember.forgot_safety", "gearup.remember.forgot_warm", "gearup.remember.leave_out",
            "gearup.remember.all_good", "gearup.remember.also_warm",
            "gearup.coach.intro.big", "gearup.coach.intro.little", "gearup.coach.try_other", 
            "gearup.coach.missing_one", "gearup.coach.missing_many",
            "boot.title", "boot.who", "boot.start", "boot.first_time", "boot.new_player", "boot.create", "menu.play", "menu.settings", "menu.about", "menu.about.body", "menu.about.credits",
            "map.title", "map.soon", "map.switch_player",
        };

        [Test]
        public void KeysExistWithEnglish()
        {
            var r = LocCsv.Parse(System.IO.File.ReadAllText(LocTableBuilder.CsvPath));
            var keys = new List<string>(Keys);
            foreach (var i in GearUpRules.Items) { keys.Add(GearUpRules.NameKey(i.id)); keys.Add(GearUpRules.WhyKey(i.id)); }
            foreach (var p in GearUpRules.Pairs) keys.Add(GearUpRules.PairKey(p.good));
            foreach (var s in LessonCatalog.Spots) keys.Add(s.NameKey);
            var missing = new List<string>();
            foreach (var k in keys)
            {
                var e = r.entries.Find(x => x.key == k);
                if (e == null || string.IsNullOrWhiteSpace(e.en)) missing.Add(k);
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }
    }
}
