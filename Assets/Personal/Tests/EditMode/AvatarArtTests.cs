using System;
using System.Linq;
using NUnit.Framework;

namespace SkiSafe.Tests
{
    public class AvatarArtTests
    {
        [Test]
        public void EveryPickableAnimal_HasAPictureAndAName()
        {
            foreach (var a in AvatarBadge.Pickable)
            {
                Assert.IsNotNull(AvatarBadge.Picture(a), "picture " + AvatarBadge.PicturePath(a));
                Assert.AreNotEqual(AvatarBadge.NameKey(a), Loc.Get(AvatarBadge.NameKey(a)), "name " + a);
            }
        }

        [Test]
        public void Pickable_IsEveryAnimalButOwl_NoRepeats()
        {
            var all = ((AvatarAnimal[])Enum.GetValues(typeof(AvatarAnimal))).Where(a => a != AvatarAnimal.Owl);
            CollectionAssert.AreEquivalent(all, AvatarBadge.Pickable);
        }

        [Test]
        public void OldOwlProfile_IsStillValid()
        {
            Assert.IsTrue(new ProfileAvatar(AvatarAnimal.Owl, 2).IsValid);
            Assert.IsTrue(new ProfileAvatar(AvatarAnimal.Deer, 0).IsValid);
        }
    }
}
