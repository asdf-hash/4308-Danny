using System;
using System.IO;
using NUnit.Framework;
using SkiSafe.EditorTools;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe.Tests
{
    /// <summary>The casual-game theme: glossy sprites, icons, the rounded font and its presets, button building.</summary>
    public class UiThemeTests
    {
        [Test]
        public void ButtonSprite_SlicedWithLip_CachedPerColour()
        {
            UiSprites.ClearCache();
            var a = UiSprites.Button(UiTheme.Green);
            Assert.AreSame(a, UiSprites.Button(UiTheme.Green), "same colour must reuse the sprite");
            Assert.AreNotSame(a, UiSprites.Button(UiTheme.Blue));
            Assert.Greater(a.border.y, a.border.w, "bottom border holds the 3D lip");
            Assert.GreaterOrEqual(a.border.x, UiTheme.ButtonRadius);
            // corners are transparent, the centre opaque
            var tex = a.texture;
            Assert.Less(tex.GetPixel(0, 0).a, 0.05f);
            Assert.Greater(tex.GetPixel(tex.width / 2, tex.height / 2).a, 0.99f);
        }

        [Test]
        public void ButtonSprite_HasDarkOutlineAndLighterTop()
        {
            var tex = UiSprites.Button(UiTheme.Blue).texture;
            int cx = tex.width / 2;
            Color edge = tex.GetPixel(cx, tex.height - 2), mid = tex.GetPixel(cx, tex.height / 2);
            Assert.Less(UiTheme.Luma(edge), UiTheme.Luma(mid), "outline darker than the face");
            Color lowFace = tex.GetPixel(cx, UiTheme.Lip + UiTheme.Outline + 4);
            Color highFace = tex.GetPixel(cx, tex.height - UiTheme.Outline - 8);
            Assert.Greater(UiTheme.Luma(highFace), UiTheme.Luma(lowFace), "gloss/gradient: top lighter than bottom");
        }

        [Test]
        public void Disc_Card_Shadow_Stars_Build()
        {
            Assert.IsNotNull(UiSprites.Disc(UiTheme.Red));
            var card = UiSprites.Card(UiTheme.Sky, UiTheme.Paper);
            Assert.Greater(card.border.x, 0);
            Assert.IsNotNull(UiSprites.Shadow);
            Assert.AreNotSame(UiSprites.StarIcon(true), UiSprites.StarIcon(false));
        }

        [Test]
        public void LabelColour_InkOnLightFaces()
        {
            Assert.AreEqual(UiTheme.Ink, UiTheme.LabelOn(UiTheme.Cream));
            Assert.AreEqual(Color.white, UiTheme.LabelOn(UiTheme.Blue));
            Assert.AreEqual(Color.white, UiTheme.LabelOn(UiTheme.Green));
        }

        [Test]
        public void EveryIcon_LoadsFromResources()
        {
            foreach (UiIcon id in Enum.GetValues(typeof(UiIcon)))
            {
                if (id == UiIcon.None) continue;
                Assert.IsNotNull(UiIcons.FileName(id), id + " has no file name");
                Assert.IsTrue(UiIcons.Exists(id), "missing Resources/" + UiIcons.Folder + UiIcons.FileName(id) + ".png");
            }
        }

        [Test]
        public void RoundedFont_Baked_HasEveryLatinChar_AndPresets()
        {
            var fa = UiTheme.Font;
            Assert.IsNotNull(fa, "Fredoka SDF missing: run Ski Safe > Rebuild Latin Font");
            Assert.AreSame(fa, UiText.Font, "UI text must use the rounded font");
            var entries = LocCsv.Parse(File.ReadAllText(LocTableBuilder.CsvPath)).entries;
            string missing = LatinFontBaker.Missing(fa, LatinFontBaker.Charset(entries));
            Assert.AreEqual("", missing, "Fredoka SDF lacks these (run Ski Safe > Rebuild Latin Font)");
            foreach (UiTextStyle s in Enum.GetValues(typeof(UiTextStyle)))
                Assert.IsNotNull(UiTheme.Preset(s), "missing preset " + UiTheme.PresetName(s));
            Assert.IsTrue(UiTheme.Preset(UiTextStyle.Title).IsKeywordEnabled(ShaderUtilities.Keyword_Outline));
        }

        [Test]
        public void KitButton_LabelFirst_IconAndPress()
        {
            var go = new GameObject("t", typeof(RectTransform));
            try
            {
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(400, 120);
                var b = UiKit.Button(rt, UiTheme.Green, "GO", 48, null, UiIcon.Play);
                Assert.AreEqual("GO", b.GetComponentInChildren<TMP_Text>().text, "label must be the first TMP child");
                Assert.IsNotNull(go.GetComponent<UiPress>());
                var content = go.GetComponent<UiButtonContent>();
                Assert.IsNotNull(content.Icon);
                Assert.AreSame(UiSprites.Button(UiTheme.Green), ((Image)b.targetGraphic).sprite);
                UiKit.Recolor(b, UiTheme.Red);
                Assert.AreSame(UiSprites.Button(UiTheme.Red), ((Image)b.targetGraphic).sprite, "Recolor swaps the glossy sprite");
                Assert.AreEqual(Color.white, b.targetGraphic.color, "glossy sprites are never tinted");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
