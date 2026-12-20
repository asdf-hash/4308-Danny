using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    public class MapArtTests
    {
        [Test]
        public void OneTrailPointPerLesson_BottomToTop()
        {
            Assert.AreEqual(LessonCatalog.Spots.Length, MapArt.TrailCount);
            Assert.Less(MapArt.TrailPoint(0).y, MapArt.TrailPoint(MapArt.TrailCount - 1).y, "the trail goes up the hill");
        }

        [Test]
        public void SameAspect_PictureMapsOntoTheScreen()
        {
            var p = MapArt.TrailPoint(2);
            var s = MapArt.ToScreen(p, MapArt.PictureAspect, MapArt.Focus);
            Assert.AreEqual(p.x, s.x, 1e-4f);
            Assert.AreEqual(p.y, s.y, 1e-4f);
        }

        [Test]
        public void FocusStaysPut_AndEveryShapeCoversTheScreen()
        {
            foreach (float aspect in new[] { 4f / 3f, 16f / 10f, 16f / 9f, 19.5f / 9f, 21f / 9f })
            {
                var f = MapArt.ToScreen(MapArt.Focus, aspect, MapArt.Focus);
                Assert.AreEqual(MapArt.Focus.x, f.x, 1e-4f);
                Assert.AreEqual(MapArt.Focus.y, f.y, 1e-4f);
                var lo = MapArt.ToScreen(Vector2.zero, aspect, MapArt.Focus);
                var hi = MapArt.ToScreen(Vector2.one, aspect, MapArt.Focus);
                Assert.LessOrEqual(lo.x, 1e-4f); Assert.LessOrEqual(lo.y, 1e-4f);
                Assert.GreaterOrEqual(hi.x, 1f - 1e-4f); Assert.GreaterOrEqual(hi.y, 1f - 1e-4f);
            }
        }

        [Test]
        public void LandscapeScreens_EveryTrailSpotIsOnScreen()
        {
            foreach (float aspect in new[] { 4f / 3f, 16f / 10f, 16f / 9f, 19.5f / 9f })
                for (int i = 0; i < MapArt.TrailCount; i++)
                {
                    var s = MapArt.ToScreen(MapArt.TrailPoint(i), aspect, MapArt.Focus);
                    Assert.That(s.x, Is.InRange(0.05f, 0.95f), "spot " + i + " x at aspect " + aspect);
                    Assert.That(s.y, Is.InRange(0.03f, 0.97f), "spot " + i + " y at aspect " + aspect);
                }
        }
    }
}
