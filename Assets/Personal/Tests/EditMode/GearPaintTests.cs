using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>Goggles and skis worn in Gear Up: real models that take the card's colour (SlopeSmart is reached by reflection).</summary>
    public class GearPaintTests
    {
        const string Dir = "Assets/Personal/Models/Gear/";
        static readonly Type Paint = Type.GetType("SlopeSmart.GearPaint, Assembly-CSharp");

        static Color Mix(Color map, Color tint) => (Color)Paint.GetMethod("Mix").Invoke(null, new object[] { map, tint });

        [TestCase("goggles.fbx", "Goggles", "Strap Helmet", "Strap Bare")]
        [TestCase("skis.fbx")]
        public void Model_IsImportedWithItsParts(string file, params string[] parts)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + file);
            Assert.IsNotNull(go, file);
            foreach (var p in parts) Assert.IsNotNull(go.transform.Find(p), file + " lacks " + p);
        }

        [Test]
        public void Mix_ColoursTheGear_ButKeepsStripesAndBlackParts()
        {
            var tint = new Color(0.1f, 0.6f, 0.9f);
            var body = Mix(new Color(1, 0, 0), tint);
            Assert.AreEqual(tint.r, body.r, 1e-4f); Assert.AreEqual(tint.b, body.b, 1e-4f);
            var stripe = Mix(new Color(0.9f, 1, 0), tint);
            Assert.AreEqual(0.9f, stripe.r, 1e-4f); Assert.AreEqual(0.9f, stripe.b, 1e-4f);
        }

        [TestCase("goggles_paint.png")]
        [TestCase("skis_paint.png")]
        public void PaintedTexture_ChangesWithTheTint(string file)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + file);
            Assert.IsTrue(map != null && map.isReadable, file + " must be readable");
            var mat = ToonMaterials.Flat(Color.white);
            var paint = Activator.CreateInstance(Paint, mat, map);
            var set = Paint.GetMethod("SetTint");
            var tex = (Texture2D)mat.GetTexture("_BaseMap");
            set.Invoke(paint, new object[] { Color.red });
            var red = Average(tex);
            set.Invoke(paint, new object[] { Color.blue });
            var blue = Average(tex);
            Assert.Greater(red.r, red.b + 0.1f, "red gear looks red");
            Assert.Greater(blue.b, blue.r + 0.1f, "blue gear looks blue");
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(mat);
        }

        static Color Average(Texture2D t)
        {
            var sum = Color.clear;
            var px = t.GetPixels();
            foreach (var p in px) sum += p;
            return sum / px.Length;
        }
    }
}
