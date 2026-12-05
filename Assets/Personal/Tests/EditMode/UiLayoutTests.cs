using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Option tiles pick the layout with the biggest squares for the screen shape.</summary>
    public class UiLayoutTests
    {
        [Test]
        public void Tiles_FourOptions_OneRowInLandscape_TwoByTwoInPortrait()
        {
            float landscape = UiTiles.Best(new Vector2(1800, 700), 4, 380, 40, out int colsL);
            Assert.AreEqual(4, colsL);
            Assert.LessOrEqual(landscape, 380);
            float portrait = UiTiles.Best(new Vector2(1000, 1250), 4, 380, 40, out int colsP);
            Assert.AreEqual(2, colsP);
            Assert.Greater(portrait, 300);
        }

        [Test]
        public void Tiles_FitInsideTheBox()
        {
            foreach (var box in new[] { new Vector2(900, 500), new Vector2(1000, 1300), new Vector2(2200, 600), new Vector2(600, 600) })
            {
                float s = UiTiles.Best(box, 4, 420, 40, out int cols);
                int rows = (4 + cols - 1) / cols;
                Assert.LessOrEqual(cols * s + (cols - 1) * 40, box.x + 0.01f, box.ToString());
                Assert.LessOrEqual(rows * s + (rows - 1) * 40, box.y + 0.01f, box.ToString());
            }
        }
    }
}
