using NUnit.Framework;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Pip on the results card is sized so his whole body, the highest jump included, stays on screen (any aspect ratio).</summary>
    public class PipOnCardFitTests
    {
        static readonly (int w, int h, string name)[] Screens =
        {
            (1080, 1920, "phone portrait"), (1170, 2532, "tall phone"), (1920, 1080, "phone landscape"), (2532, 1170, "wide phone"),
            (844, 390, "short landscape phone"), (1024, 768, "tablet landscape"), (768, 1024, "tablet portrait"),
            (2560, 1440, "desktop"), (1366, 768, "laptop"), (3440, 1440, "ultrawide"),
        };

        [Test]
        public void WholeBody_StaysOnScreen_AllAspects_AllCardHeights()
        {
            foreach (var (w, h, name) in Screens)
                foreach (float cardShare in new[] { 0.25f, 0.4f, 0.55f, 0.7f, 0.85f })
                {
                    float cardTop = cardShare * h, cx = w * 0.5f;
                    PipOnCard.Fit(w, h, h, cx, cardTop, out float px, out float feet);
                    string why = $"{name} {w}x{h}, card top {cardShare:P0}";
                    Assert.Greater(px, 0f, why);
                    Assert.LessOrEqual(feet + PipOnCard.TopReach * px, h + 0.5f, why + ": head at the top of the highest jump is on screen");
                    Assert.GreaterOrEqual(cx - PipOnCard.SideReach * px, 0f, why + ": left reach");
                    Assert.LessOrEqual(cx + PipOnCard.SideReach * px, w, why + ": right reach");
                    Assert.GreaterOrEqual(feet, 0f, why + ": feet on screen");
                    Assert.GreaterOrEqual(feet, cardTop - 0.25f * px, why + ": at most a little way into the card");
                    Assert.LessOrEqual(px, 0.3f * h + 0.01f, why);
                }
        }

        [Test]
        public void Title_WholeBodyOnScreen_StandsOnTheCard_AllAspects()
        {
            foreach (var (w, h, name) in Screens)
                foreach (float cardShare in new[] { 0.4f, 0.55f, 0.7f })
                {
                    float cardTop = cardShare * h, cx = w * 0.5f;
                    PipOnCard.Fit(w, h, h, cx, cardTop, out float px, out float feet, PipOnCard.TitleReach);
                    PipOnCard.Fit(w, h, h, cx, cardTop, out float pxJump, out _);
                    string why = $"title {name} {w}x{h}, card top {cardShare:P0}";
                    Assert.LessOrEqual(feet + PipOnCard.TitleReach * px, h + 0.5f, why + ": head on screen");
                    Assert.GreaterOrEqual(feet, cardTop - 0.06f * px, why + ": stands on the card, not behind it");
                    Assert.GreaterOrEqual(px, pxJump - 0.01f, why + ": no smaller than on the results card");
                }
        }

        [Test]
        public void RoomToSpare_StandsOnTheCardTop()
        {
            PipOnCard.Fit(1080, 1920, 1920, 540, 700, out float px, out float feet);
            Assert.AreEqual(704f, feet, 0.01f);
            Assert.Greater(px, 300f);
        }

        [Test]
        public void KeepsClearOfTheCornerButtons()
        {
            PipOnCard.Fit(1080, 1920, 1920, 540, 700, out float px, out _);
            Assert.GreaterOrEqual(540 - PipOnCard.SideReach * px, 0.21f * 1080 - 0.5f);
        }

        [Test]
        public void SafeAreaTop_IsRespected()
        {
            PipOnCard.Fit(1170, 2532, 2532 - 120, 585, 1200, out float px, out float feet);   // notch
            Assert.LessOrEqual(feet + PipOnCard.TopReach * px, 2532 - 120);
        }
    }
}
