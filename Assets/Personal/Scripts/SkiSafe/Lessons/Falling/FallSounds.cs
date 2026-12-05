namespace SkiSafe
{
    /// <summary>
    /// Asset paths of lesson 2's sounds (CC0, see Assets/Imported/Sounds/Falling/CREDITS.md). Shared by
    /// FallingSceneBuilder (assigns the clips), FallingLesson.OnValidate (editor fallback) and the tests.
    /// </summary>
    public static class FallSounds
    {
        public const string Dir = "Assets/Imported/Sounds/Falling/";
        public const string GlideSwoosh = Dir + "fall_glide_swoosh.ogg";
        public const string GlideLoop = Dir + "fall_ski_glide_loop.ogg";
        public const string SnowThump = Dir + "fall_snow_thump.ogg";
        public const string SkisClick = Dir + "fall_skis_click.ogg";
        public const string SnowCrunch = Dir + "fall_snow_crunch.ogg";
        public const string SnowStep = Dir + "fall_snow_step.ogg";
        public const string WindLoop = Dir + "fall_wind_loop.ogg";
        public const string Pop = "Assets/Imported/Sounds/pop.wav";
        public const string Wrong = "Assets/Imported/Sounds/wrong.wav";

        public static readonly string[] All = { GlideSwoosh, GlideLoop, SnowThump, SkisClick, SnowCrunch, SnowStep, WindLoop, Pop, Wrong };

        public const float WindVolume = 0.25f;
    }
}
