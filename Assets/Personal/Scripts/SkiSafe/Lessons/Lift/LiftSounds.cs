namespace SkiSafe
{
    /// <summary>
    /// Asset paths of lesson 3's sounds: lift clips in Assets/Imported/Sounds/Lift/ (CC0, see CREDITS.md there), wind,
    /// swoosh and answer pops shared with lesson 2. Shared by LiftSceneBuilder (assigns the clips) and the tests.
    /// </summary>
    public static class LiftSounds
    {
        const string Dir = "Assets/Imported/Sounds/Lift/";
        public const string Wind = FallSounds.WindLoop;
        public const string Pop = FallSounds.Pop;
        public const string Wrong = FallSounds.Wrong;
        public const string ChairBump = Dir + "lift_chair_bump.ogg";       // the seat touching the legs / sitting down
        public const string BarClunk = Dir + "lift_bar_clunk.ogg";         // the safety bar closing
        public const string MotorLoop = Dir + "lift_motor_loop.ogg";       // lift engine hum, follows the lift's speed
        public const string Sheave = Dir + "lift_sheave_rattle.ogg";       // the chair rattling round the bull wheel
        public const string Swoosh = FallSounds.GlideSwoosh;              // gliding to the red line

        /// <summary>Motor loop volume at full speed and when the lift stands still (idling).</summary>
        public const float MotorVolume = 0.4f, MotorIdleVolume = 0.1f;

        public static readonly string[] All = { Wind, Pop, Wrong, ChairBump, BarClunk, MotorLoop, Sheave, Swoosh };
    }
}
