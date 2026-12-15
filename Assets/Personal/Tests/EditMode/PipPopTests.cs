using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Where Pip pops out of a tapped level icon (pure geometry): behind the disc, head and top of the body up-right.</summary>
    public class PipPopTests
    {
        static readonly Rect Safe = new Rect(0, 0, 1920, 1080);
        const float D = 180, H = D * PipPop.HeightShare;

        [Test]
        public void Pops_UpAndRight_FeetBehindTheDisc_HeadAboveIt()
        {
            var c = new Vector2(600, 500);
            var f = PipPop.FeetTarget(c, D, H, Safe, out int side);
            Assert.AreEqual(1, side);
            Assert.Greater(f.x, c.x, "shifted to the right");
            Assert.IsTrue(PipPop.FeetBehindDisc(f, c, D), "the disc hides his feet");
            Assert.Greater(f.y + H, c.y + D * 0.5f + D * 0.3f, "his head clears the disc's top");
            Assert.Less(f.y + H, c.y + D * 0.5f + D * 0.6f, "only head and top of the body, not all of him");
        }

        [Test]
        public void Head_IsAbadgeWidthFromTheBadge()
        {
            // badge: top-left of the disc, 64 wide, its centre 50 px in from the disc's corner
            var c = new Vector2(600, 500);
            var f = PipPop.FeetTarget(c, D, H, Safe, out _);
            var badge = new Vector2(c.x - D * 0.5f + 50, c.y + D * 0.5f - 50);
            var head = f + Vector2.up * H * 0.7f;
            Assert.GreaterOrEqual(Vector2.Distance(head, badge), 64f);
        }

        [Test]
        public void NearRightEdge_MirrorsLeft_AndStaysInside()
        {
            var f = PipPop.FeetTarget(new Vector2(1850, 500), D, H, Safe, out int side);
            Assert.AreEqual(-1, side);
            Assert.Less(f.x, 1850);
            Assert.GreaterOrEqual(f.x - H * PipPop.HalfWidthShare, Safe.xMin);
            Assert.LessOrEqual(f.x + H * PipPop.HalfWidthShare, Safe.xMax);
        }

        [Test]
        public void NearTop_StaysOnScreen()
        {
            var f = PipPop.FeetTarget(new Vector2(500, 1050), D, H, Safe, out _);
            Assert.LessOrEqual(f.y + H * 1.2f, Safe.yMax + 0.01f);
        }
    }
}
