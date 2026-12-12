namespace SkiSafe
{
    /// <summary>
    /// One fixed per-frame order for everything that moves (used by every [DefaultExecutionOrder] in SkiSafe):
    /// lift (chairs, bars) → lesson logic → instructor cue/turn → gestures → posture → arm IK → (Animator + rig solve,
    /// root-moving coroutines run before it) → kid pose rig → instructor head → poles in hands → camera → watchdog.
    /// IK targets are children of the character, so a root moved later in the frame carries them along.
    /// </summary>
    public static class ExecOrder
    {
        public const int Lift = -200;
        public const int Lesson = -150;
        public const int Instructor = -100;
        public const int Gestures = -90;
        public const int Posture = -50;
        public const int ArmIK = -40;
        public const int KidPose = 100;
        public const int Poles = 200;
        public const int Camera = 500;
        public const int Watchdog = 900;
    }
}
