using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    public class ParentPinTests
    {
        [TestCase("1234", true)]
        [TestCase("123456", true)]
        [TestCase("123", false)]
        [TestCase("1234567", false)]
        [TestCase("12a4", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsValid(string pin, bool want) => Assert.AreEqual(want, ParentPin.IsValid(pin));

        [Test]
        public void SetCheckClear()
        {
            var f = new SaveFile();
            Assert.IsFalse(ParentPin.IsSet(f));
            Assert.IsFalse(ParentPin.Check(f, "1234"), "no PIN set: nothing passes");
            Assert.IsFalse(ParentPin.Set(f, "12"));
            Assert.IsTrue(ParentPin.Set(f, "4821"));
            Assert.IsTrue(ParentPin.IsSet(f));
            Assert.IsTrue(ParentPin.Check(f, "4821"));
            Assert.IsFalse(ParentPin.Check(f, "4822"));
            Assert.IsFalse(ParentPin.Check(f, "48210"));
            StringAssert.DoesNotContain("4821", f.parentPinHash, "not stored in plain text");
            ParentPin.Clear(f);
            Assert.IsFalse(ParentPin.IsSet(f));
        }

        [Test]
        public void SameDigits_DifferentSalt_DifferentHash()
        {
            var a = new SaveFile();
            var b = new SaveFile();
            ParentPin.Set(a, "1111");
            ParentPin.Set(b, "1111");
            Assert.AreNotEqual(a.parentPinHash, b.parentPinHash);
        }

        [Test]
        public void SurvivesJsonAndSaveCode()
        {
            var f = new SaveFile();
            ParentPin.Set(f, "2468");
            var back = JsonUtility.FromJson<SaveFile>(JsonUtility.ToJson(f));
            Assert.IsTrue(ParentPin.Check(back, "2468"));
            Assert.IsTrue(SaveCode.TryDecode(SaveCode.Encode(f), out var decoded, out var err), err);
            Assert.IsTrue(ParentPin.Check(decoded, "2468"));
        }

        [Test]
        public void OldSave_WithoutPinFields_LoadsUnset()
        {
            var f = JsonUtility.FromJson<SaveFile>("{\"version\":1,\"profiles\":[]}");
            f.Sanitize();
            Assert.IsFalse(ParentPin.IsSet(f));
        }
    }
}
