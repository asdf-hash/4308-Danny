namespace SkiSafe.Tests
{
    /// <summary>
    /// Limits for the polish checks (<see cref="PolishWatch"/>), measured at a fixed 1/60 s frame
    /// (<c>GameClock.Fix</c>). One line per limit: what, unit, why. While <see cref="Enforce"/> is false the
    /// checks only report (ranked list in the log and in <c>$TMPDIR/skisafe-tests/polish/</c>).
    /// </summary>
    public static class PolishTolerances
    {
        /// <summary>false = report only. true = the run fails on any event above its <see cref="Allowed"/> residual
        /// (the limits below stay the targets: every event over them is still reported and ranked).</summary>
        public static bool Enforce = true;

        public const float Dt = 1f / 60f;

        // ── jitter (per frame at 60 fps) ──
        /// <summary>A jump = this frame's move is this many times the median move of the ±<see cref="Window"/> frames around it…</summary>
        public const float JumpK = 4f;
        public const int Window = 6;
        /// <summary>…and above these floors (m per frame): small enough to catch a visible pop, big enough to ignore float noise.</summary>
        public const float JumpFloorLimb = 0.015f, JumpFloorRoot = 0.02f, JumpFloorCam = 0.02f;
        /// <summary>Camera / root rotation jump floor (degrees per frame).</summary>
        public const float JumpFloorDeg = 1.5f;

        /// <summary>Snap = acceleration over this (m/s²): eases that start/stop at full speed, restarted tweens, mode switches.
        /// Limbs in the character's own frame; roots and camera in world space. A kid glide eased in over 0.5 s to 2 m/s ≈ 8 m/s² peak.</summary>
        public const float SnapLimb = 25f, SnapRoot = 15f, SnapCam = 10f;
        /// <summary>Rotation snap (deg/s²): camera and roots.</summary>
        public const float SnapDeg = 600f;

        /// <summary>Flip-flop = the per-frame move reverses this many frames in a row, each move over <see cref="FlipMin"/> (m).</summary>
        public const int FlipFrames = 3;
        public const float FlipMin = 0.003f;

        // ── clipping (metres) ──
        /// <summary>Skis into the snow / deck / ramp (ray down onto the ground meshes): GroundSink + SkiBottom × character
        /// scale. The skis_1/skis_2 mesh bottom sits 2.04 cm below the root at scale 1 (measured from the baked bind
        /// pose), and painted lines (Load/Wait/Unload Line) stand 1.2 cm proud of the snow.</summary>
        public const float GroundSink = 0.02f, SkiBottom = 0.0204f;
        /// <summary>Skis above the ground while standing / gliding on it (not riding the chair): the lowest point of each
        /// ski (a tip reaching out over an edge, and the upturned tip itself, are fine).</summary>
        public const float GroundFloat = 0.04f;
        public static float SinkLimit(float scale) => GroundSink + SkiBottom * scale;
        /// <summary>Forearm / hand points inside the torso core.</summary>
        public const float SelfClip = 0.01f;
        /// <summary>Character core capsules into a prop's mesh (chair frame, bar, signs, towers…), and riders into each other.</summary>
        public const float PropClip = 0.02f, RiderClip = 0.0f;
        /// <summary>Broken leg: the leg chain ends this far (m, × character scale) from the planted foot (a healthy pose: under 1 cm).</summary>
        public const float LegReach = 0.03f;
        /// <summary>Hand away from its forearm: degrees between the forearm and the mitt's axis while the kid grips the bar (a mitt hooked over the bar reads at about 48° + the arm's own angle, so up to 75°; a hand pointing off the arm is over 90°).</summary>
        public const float WristBend = 75f;
        /// <summary>The seated instructor's legs while he slides onto his seat: his ankles are planted, so the leg chain falls short by up to 16 cm for ~0.7 s (m).</summary>
        public const float AllowCoachLeg = 0.2f;
        /// <summary>Camera closer than this to any visible mesh surface.</summary>
        public const float CamNear = 0.15f;

        // ── lock-in: known residuals (Docs/polish-findings.md), each = worst seen after the polish pass × 1.25 ──
        // Anything above these fails the run; lower them as residuals get fixed (never raise them to pass).
        /// <summary>Limb pop (m/frame, character space): kid elbows when the Lift Off bar goes up (7.4 cm).</summary>
        public const float AllowJumpLimb = 0.095f;
        /// <summary>Limb acceleration (m/s², character space): kid elbows following the moving bar (282), instructor
        /// hands as he stands up (198), heads (124).</summary>
        public const float AllowSnapLimb = 355f;
        /// <summary>Root / chair acceleration (m/s²): chairs easing to a stop at the waits (84, the riders move with them).</summary>
        public const float AllowSnapRoot = 105f;
        /// <summary>Root turn acceleration (deg/s²): Gear Up "no" wiggle and finale spin (2520, smooth), instructor turns
        /// (2026). (The spin read up to 4900 while Gear Up applied the outfit's turn a frame late, in Update.)</summary>
        public const float AllowSnapRootDeg = 3200f;
        /// <summary>Camera (m/s², deg/s²): moves to the results shot (50, 1744).</summary>
        public const float AllowSnapCam = 62f, AllowSnapCamDeg = 2200f;
        /// <summary>Ski float off the chair (m): none left (was 4.7 cm over the ramp's kink before the smoothed-pitch fix).</summary>
        public const float AllowGroundFloat = GroundFloat;
        /// <summary>Seat rules (m): the kid's reaching hand on the armrest while sitting down (3.1 cm).</summary>
        public const float AllowSeat = 0.04f;
        /// <summary>Forearm into the torso core (m): the seated instructor's left elbow while he twists toward a cue (13.5 cm; check by eye).</summary>
        public const float AllowSelf = 0.17f;

        /// <summary>Largest peak a reported event may have while <see cref="Enforce"/> passes (its own limit = no residual allowed).</summary>
        public static float Allowed(PolishEvent e)
        {
            bool rot = e.track.Contains(" rot"), local = e.track.Contains("(local)"), cam = e.track.StartsWith("camera");
            switch (e.kind)
            {
                case "jump": return local ? AllowJumpLimb : e.limit;
                case "snap":
                    if (cam) return rot ? AllowSnapCamDeg : AllowSnapCam;
                    if (rot) return AllowSnapRootDeg;
                    return local ? AllowSnapLimb : AllowSnapRoot;
                case "ground-float": return AllowGroundFloat;
                case "seat": return AllowSeat;
                case "leg": return e.track.StartsWith("coach") ? AllowCoachLeg : e.limit;
                case "self": return AllowSelf;
                default: return e.limit;   // flip, ground-sink, prop, rider, cam-inside: none allowed
            }
        }

        /// <summary>Share of a bone's measured mesh radius used as its "core" (skin and clothes may touch things, the core must not).</summary>
        public const float CoreShare = 0.6f;
        /// <summary>The same for the head: the helmet is hard, so nearly all of it counts.</summary>
        public const float HeadShare = 0.85f;
    }
}
