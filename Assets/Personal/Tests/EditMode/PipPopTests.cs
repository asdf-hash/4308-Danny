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
        public void Tilts45Clockwise_AndPopsAlongTheAxis_FeetBehindTheDisc()
        {
            var c = new Vector2(600, 500);
            var p = PipPop.For(c, D, H, Safe);
            Assert.AreEqual(1, p.side);
            Assert.AreEqual(45f, p.roll, 0.01f, "clockwise");
            Assert.AreEqual(1f, p.axis.magnitude, 0.001f);
            Assert.AreEqual(p.axis.x, p.axis.y, 0.001f, "45° up-right");
            Assert.IsTrue(PipPop.FeetBehindDisc(p.feet, c, D), "the disc hides his feet");
            var tip = p.feet + p.axis * H;
            Assert.AreEqual(D * PipPop.ReachShare, Vector2.Dot(tip - c, p.axis), 0.5f, "head top is ReachShare beyond the centre along the axis");
            Assert.AreEqual(0f, Vector2.Dot(tip - c, new Vector2(-p.axis.y, p.axis.x)), 0.5f, "the axis passes through the disc's centre");
            Assert.Greater(Vector2.Distance(tip, c), D * 0.5f + D * 0.3f, "head clears the disc's edge");
            var chin = p.feet + p.axis * H * PipPop.ChinShare;
            Assert.GreaterOrEqual(Vector2.Dot(chin - c, p.axis), D * 0.5f, "the whole head (chin too) is past the disc's edge");
        }

        [Test]
        public void NearTop_WholeHeadStillClearsTheDisc()
        {
            var c = new Vector2(500, 900);
            var p = PipPop.For(c, D, H, Safe);
            var chin = p.feet + p.axis * H * PipPop.ChinShare;
            Assert.GreaterOrEqual(Vector2.Dot(chin - c, p.axis), D * 0.5f - 0.5f, "showing less of him never hides his head");
        }

        [Test]
        public void Head_IsAbadgeWidthFromTheBadge()
        {
            // badge: top-left of the disc, 64 wide, its centre 50 px in from the disc's corner
            var c = new Vector2(600, 500);
            var p = PipPop.For(c, D, H, Safe);
            var badge = new Vector2(c.x - D * 0.5f + 50, c.y + D * 0.5f - 50);
            var head = p.feet + p.axis * H * 0.8f;
            Assert.GreaterOrEqual(Vector2.Distance(head, badge), 64f);
        }

        [Test]
        public void NearRightEdge_TiltsCounterClockwise_UpLeft_AndStaysInside()
        {
            var p = PipPop.For(new Vector2(1850, 500), D, H, Safe);
            Assert.AreEqual(-1, p.side);
            Assert.AreEqual(-45f, p.roll, 0.01f);
            Assert.Less(p.axis.x, 0f);
            var tip = p.feet + p.axis * H;
            Assert.GreaterOrEqual(tip.x - H * 0.2f, Safe.xMin);
            Assert.LessOrEqual(tip.x + H * 0.2f, Safe.xMax);
        }

        [Test]
        public void NearTop_HeadStaysOnScreen()
        {
            var p = PipPop.For(new Vector2(500, 900), D, H, Safe);   // a disc near the top of the screen: he shows less of himself
            var tip = p.feet + p.axis * H;
            Assert.LessOrEqual(tip.y + D * PipPop.OvershootShare * p.axis.y, Safe.yMax + 1f);
        }
    }
}
