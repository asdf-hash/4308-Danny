using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// One complete "look" of the world: cel steps, shadow tint, sun, ambient, sky, fog, outline. Edit the numbers in
    /// <c>Resources/SkiSafe/ToonLook.asset</c> (or here for the shipped defaults). Colours are linear-looking sRGB
    /// values as typed in the inspector.
    /// </summary>
    [Serializable]
    public class ToonPreset
    {
        public string name = "Soft Candy";

        [Header("Cel steps (same meaning as SkiSafe/Pip Toon)")]
        public float shadowStep = 0.02f;
        public float midStep = 0.45f;
        public float midLevel = 0.55f;
        public float bandSoftness = 0.1f;

        [Header("Shade")]
        [Tooltip("Multiplies the ambient light where the sun does not reach: the colour of shade.")]
        public Color shadowTint = new Color(0.88f, 0.86f, 1f);
        [Tooltip("Shade colour indoors (the lodge).")]
        public Color indoorShadowTint = new Color(0.92f, 0.84f, 0.8f);
        [Tooltip("Scales every material's height gradient (dark base, light top). 0 = flat.")]
        public float gradient = 1f;

        [Header("Outdoor light")]
        public Color sunColor = new Color(1f, 0.95f, 0.86f);
        public float sunIntensity = 1f;
        public Color ambientSky = new Color(0.66f, 0.72f, 0.88f);
        public Color ambientEquator = new Color(0.62f, 0.62f, 0.74f);
        public Color ambientGround = new Color(0.52f, 0.5f, 0.6f);

        [Header("Sky and fog")]
        public Color skyHorizon = new Color(0.86f, 0.94f, 1f);
        public Color skyZenith = new Color(0.42f, 0.66f, 0.96f);
        public Color skyGround = new Color(0.85f, 0.9f, 0.96f);
        public Color sunGlow = new Color(1f, 0.93f, 0.75f);
        public float sunGlowStrength = 0.6f;
        public float fogStart = 60f;
        public float fogEnd = 260f;

        [Header("Outline (characters and tappable things)")]
        [Tooltip("Largest width as a share of the screen height. 0 = no outline.")]
        public float outlineScreen = 0.0075f;
        [Tooltip("Width when far away (world units on screen at 1 m).")]
        public float outlineWorld = 0.034f;
        public Color outlineColor = new Color(0.18f, 0.18f, 0.36f);

        public ToonPreset Clone() => (ToonPreset)MemberwiseClone();
    }

    /// <summary>The three shipped looks. <see cref="ToonLookSettings"/> holds editable copies.</summary>
    public static class ToonPresets
    {
        /// <summary>Bump when the numbers below change: the editor re-seeds the settings asset.</summary>
        public const string Version = "toon-3";

        public static ToonPreset[] Defaults() => new[]
        {
            new ToonPreset(),   // Soft Candy: the class defaults
            new ToonPreset
            {
                name = "Bold Cartoon",
                shadowStep = 0.05f, midStep = 0.5f, midLevel = 0.35f, bandSoftness = 0.06f,
                shadowTint = new Color(0.72f, 0.77f, 1f), indoorShadowTint = new Color(0.86f, 0.76f, 0.72f), gradient = 1.3f,
                sunColor = new Color(1f, 0.93f, 0.8f), sunIntensity = 1.15f,
                ambientSky = new Color(0.55f, 0.65f, 0.9f), ambientEquator = new Color(0.5f, 0.56f, 0.75f), ambientGround = new Color(0.4f, 0.4f, 0.55f),
                skyHorizon = new Color(0.75f, 0.9f, 1f), skyZenith = new Color(0.2f, 0.5f, 0.95f), skyGround = new Color(0.8f, 0.88f, 0.96f),
                sunGlow = new Color(1f, 0.9f, 0.6f), sunGlowStrength = 0.8f, fogStart = 70f, fogEnd = 280f,
                outlineScreen = 0.011f, outlineWorld = 0.05f, outlineColor = new Color(0.1f, 0.12f, 0.3f),
            },
            new ToonPreset
            {
                name = "Storybook",
                shadowStep = 0f, midStep = 0.4f, midLevel = 0.65f, bandSoftness = 0.15f,
                shadowTint = new Color(0.92f, 0.88f, 0.95f), indoorShadowTint = new Color(0.94f, 0.86f, 0.8f), gradient = 0.8f,
                sunColor = new Color(1f, 0.86f, 0.68f), sunIntensity = 0.95f,
                ambientSky = new Color(0.72f, 0.72f, 0.78f), ambientEquator = new Color(0.7f, 0.64f, 0.62f), ambientGround = new Color(0.55f, 0.5f, 0.48f),
                skyHorizon = new Color(0.98f, 0.88f, 0.78f), skyZenith = new Color(0.55f, 0.72f, 0.9f), skyGround = new Color(0.92f, 0.86f, 0.8f),
                sunGlow = new Color(1f, 0.8f, 0.55f), sunGlowStrength = 0.7f, fogStart = 40f, fogEnd = 200f,
                outlineScreen = 0.0055f, outlineWorld = 0.026f, outlineColor = new Color(0.3f, 0.2f, 0.2f),
            },
        };
    }
}
