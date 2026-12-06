namespace SkiSafe
{
    /// <summary>
    /// Asset paths of lesson 4's sounds: CC0 lift clips in Assets/Imported/Sounds/LiftOff/ (CREDITS.md) plus lesson 2's
    /// CC0 clips (Assets/Imported/Sounds/Falling/) for the swoosh, glide, steps and wind.
    /// Shared by LiftOffSceneBuilder (assigns the clips) and the tests.
    /// </summary>
    public static class LiftOffSounds
    {
        public const string Wind = FallSounds.WindLoop;
        public const string Pop = FallSounds.Pop;
        public const string Wrong = FallSounds.Wrong;
        public const string Dir = "Assets/Imported/Sounds/LiftOff/";
        public const string BarClunk = Dir + "liftoff_bar_clunk.ogg";        // the safety bar opening
        public const string SkisTouch = Dir + "liftoff_skis_touch.ogg";      // skis landing on the unload deck
        public const string LiftLoop = Dir + "liftoff_lift_loop.ogg";        // chairlift hum / creaks while it runs
        public const string TowerClatter = Dir + "liftoff_tower_clatter.ogg";  // the chair rolling over a tower
        public const string Swoosh = FallSounds.GlideSwoosh;    // stand-in: pushing off the chair
        public const string GlideLoop = FallSounds.GlideLoop;   // skis sliding down the ramp
        public const string Step = FallSounds.SnowStep;         // side steps at the clear spot

        public static readonly string[] All = { Wind, Pop, Wrong, BarClunk, SkisTouch, LiftLoop, TowerClatter, Swoosh, GlideLoop, Step };
    }
}
