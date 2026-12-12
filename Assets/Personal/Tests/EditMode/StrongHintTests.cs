using NUnit.Framework;

namespace SkiSafe.Tests
{
    /// <summary>The shared "hint really hard after 2 wrong answers" counter.</summary>
    public class StrongHintTests
    {
        [Test]
        public void HintsOnce_OnTheSecondWrongAnswer()
        {
            var h = new StrongHint();
            Assert.IsFalse(h.RecordWrong(), "1st wrong: no strong hint yet");
            Assert.IsTrue(h.RecordWrong(), "2nd wrong: strong hint");
            Assert.IsTrue(h.Hinted);
            Assert.IsFalse(h.RecordWrong(), "only once per step");
            Assert.AreEqual(3, h.WrongCount);
            h.Reset();
            Assert.IsFalse(h.Hinted);
            Assert.IsFalse(h.RecordWrong());
            Assert.IsTrue(h.RecordWrong(), "counts again on the next step");
            Assert.AreEqual(2, StrongHint.AfterWrong);
        }

        [Test]
        public void HintLine_InTheStringTable()
        {
            var r = LocCsv.Parse(System.IO.File.ReadAllText(SkiSafe.EditorTools.LocTableBuilder.CsvPath));
            var e = r.entries.Find(x => x.key == StrongHint.LineKey);
            Assert.IsNotNull(e);
            Assert.IsFalse(string.IsNullOrWhiteSpace(e.en));
        }
    }
}
