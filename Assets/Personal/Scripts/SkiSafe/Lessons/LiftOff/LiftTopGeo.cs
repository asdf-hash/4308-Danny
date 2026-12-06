using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Layout of the top station for lesson 4 (Getting off the lift), shared by LiftOffSceneBuilder (geometry) and
    /// <see cref="LiftOffLesson"/> (riding, standing, gliding). Pure, unit-tested.
    /// The cable is a <see cref="LiftPath"/> with a NEGATIVE climb: its "down line" (x = <see cref="DownX"/>) is the
    /// arriving line here. Chairs come UP the hill toward −Z, level out over the unload deck at z ≤
    /// <see cref="FlatEndZ"/>, swing round the bull wheel at <see cref="WheelZ"/> and leave down the hill on x = 0.
    /// Riding −Z, a chair's local +X (the kid's right seat) is world −X, so the kid moves clear to −X.
    /// Heights: unload deck top <see cref="DeckY"/> (= where the seated kid's skis are under a level cable), ramp down
    /// to the yard at <see cref="YardY"/>, hill dropping away beyond the deck.
    /// </summary>
    public static class LiftTopGeo
    {
        public const float UpX = 0f, DownX = -3.2f, WheelZ = -10f, FlatEndZ = 6f, CableY = 3.2f;
        public const float ClimbDeg = -14f, ClimbLength = 140f;

        public const float DeckY = 0f, YardY = -0.9f;
        /// <summary>Deck from the hill edge (z = FlatEndZ) to the ramp top; the ramp runs down to RampBottomZ.</summary>
        public const float RampTopZ = 1.5f, RampBottomZ = -3.5f, RampWidth = 3f;
        /// <summary>Lip in front of the deck, following the arriving cable down, so the ski tips slide onto the deck.</summary>
        public const float LipLength = 1.5f;
        public const float HillDeg = 20f;

        /// <summary>"Raise the bar" sign (grip z where it is passed), the chair waits a bit past it.</summary>
        public const float SignZ = 13f, SignStopZ = 11.5f;
        /// <summary>Where the chair starts the ride, where the skis touch the deck, the "unload here" point (the chair waits).</summary>
        public const float StartZ = 24f, TouchZ = FlatEndZ, UnloadZ = 3f;
        /// <summary>The glide stops just past the ramp bottom (in the chairs' way: the danger spot).</summary>
        public const float GlideEndZ = -4.3f;

        /// <summary>Seated kid's feet (character root) in chair space: under the seat front, skis on the deck under a level cable.</summary>
        public static Vector3 KidRootLocal => new Vector3(LiftChairGeo.KidSeatX, LiftChairGeo.SeatTopY - SkiDrop, LiftChairGeo.SeatFrontZ - LiftChairGeo.KidLegBackZ);
        /// <summary>Seat surface to the kid's root (skis), scale 1: the same as on the load line in lesson 3 (cable 3.2, seat 0.45).</summary>
        public const float SkiDrop = 0.45f;

        /// <summary>The kid's x on the arriving line (right seat, riding −Z).</summary>
        public static float KidX => DownX - LiftChairGeo.KidSeatX;
        public static Vector3 ClearSpot => new Vector3(KidX - 3f, YardY, -5f);
        public static Vector3 BottomSpot => new Vector3(KidX, YardY, GlideEndZ);

        public static LiftPath Path() => new LiftPath
        {
            upX = UpX, downX = DownX, wheelZ = WheelZ, flatEndZ = FlatEndZ, cableY = CableY, climbDeg = ClimbDeg, climbLength = ClimbLength,
        };

        /// <summary>Cable distance s on the arriving (down) line above world z: the climb up to the deck, then flat.</summary>
        public static float SAtArrivingZ(LiftPath p, float z)
        {
            float flat = p.flatEndZ - p.wheelZ, across = Mathf.Abs(p.upX - p.downX);
            float downStart = flat + p.climbLength + across;
            if (z >= p.flatEndZ) return downStart + p.climbLength - (z - p.flatEndZ) / Mathf.Cos(p.climbDeg * Mathf.Deg2Rad);
            return downStart + p.climbLength + (p.flatEndZ - z);
        }

        public static float RampPitchDeg => Mathf.Atan2(DeckY - YardY, RampTopZ - RampBottomZ) * Mathf.Rad2Deg;

        /// <summary>Surface height along the ramp line (deck, ramp, yard).</summary>
        public static float GroundY(float z)
        {
            if (z >= RampTopZ) return DeckY;
            if (z <= RampBottomZ) return YardY;
            return Mathf.Lerp(YardY, DeckY, (z - RampBottomZ) / (RampTopZ - RampBottomZ));
        }

        /// <summary>Downhill pitch of the surface at z (degrees, + = nose down riding −Z).</summary>
        public static float PitchAt(float z) => z < RampTopZ && z > RampBottomZ ? RampPitchDeg : 0f;

        /// <summary>Hill height beyond the deck (z &gt; FlatEndZ), steeper than the arriving cable so chairs clear it.</summary>
        public static float HillY(float z) => z <= FlatEndZ ? YardY : YardY - (z - FlatEndZ) * Mathf.Tan(HillDeg * Mathf.Deg2Rad);
    }
}
