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
        public const float UpX = 0f, DownX = -4.2f, WheelZ = -10f, CableY = 3.06f;
        /// <summary>Hill edge: the deck runs from here to the ramp top, the lip drops off in front of it.</summary>
        public const float DeckEndZ = 6f;
        /// <summary>Seated riders' ski tips reach this far ahead of the grip (instructor ×1.45: seat offset 0.47 + the ski
        /// mesh's 1.44 m in front of the boot × 1.45; skis are not centred on the boots: 1.44 ahead, 0.68 behind).</summary>
        public const float TipReach = 2.6f;
        /// <summary>Where the arriving cable levels out: TipReach past the deck edge, so the seated skis come level exactly
        /// as their tips reach the deck (with the cable levelling at the deck edge, the tips were 0.4–0.6 m into the deck).</summary>
        public const float FlatEndZ = DeckEndZ + TipReach;
        public const float ClimbDeg = -14f, ClimbLength = 140f;

        public const float DeckY = 0f, YardY = -0.9f;
        /// <summary>Deck from the hill edge (z = DeckEndZ) to the ramp top; the ramp runs down to RampBottomZ.</summary>
        public const float RampTopZ = 1.5f, RampBottomZ = -3.5f, RampWidth = 3f;
        /// <summary>Lip in front of the deck, following the arriving cable down, so the ski tips slide onto the deck.</summary>
        public const float LipLength = 1.5f;
        public const float HillDeg = 20f;

        /// <summary>"Raise the bar" sign (grip z where it is passed), the chair waits a bit past it.</summary>
        public const float SignZ = 13f, SignStopZ = 11.5f;
        /// <summary>Where the chair starts the ride, where the skis touch the deck, the "unload here" point (the chair waits).</summary>
        public const float StartZ = 24f, TouchZ = DeckEndZ, UnloadZ = 3f;
        /// <summary>The glide stops just past the ramp bottom (in the chairs' way: the danger spot).</summary>
        public const float GlideEndZ = -4.3f;

        /// <summary>Seated kid's feet (character root) in chair space: under the seat front, skis on the deck under a level cable.</summary>
        public static Vector3 KidRootLocal => new Vector3(KidSeatX, LiftChairGeo.SeatTopY - SkiDrop, LiftChairGeo.SeatFrontZ - LiftChairGeo.KidLegBackZ);
        /// <summary>Seat surface to the kid's root (skis), scale 1: the same as on the load line in lesson 3 (cable 3.2, seat 0.45).</summary>
        public const float SkiDrop = 0.31f;

        /// <summary>The kid's x on the arriving line (inner left seat, riding −Z).</summary>
        public static float KidX => DownX - KidSeatX;
        public static Vector3 ClearSpot => new Vector3(KidX - 3f, YardY, -5f);
        public static Vector3 BottomSpot => new Vector3(KidX, YardY, GlideEndZ);

        /// <summary>
        /// Lesson 3's seating, mirrored: the kid rides the inner LEFT seat and the instructor the outer RIGHT one (a seat
        /// between them, as in lesson 3), so he unloads on the kid's right, the clear side, and never crosses the kid's way.
        /// </summary>
        public static Vector3 MirrorSeat(Vector3 chairLocal) => new Vector3(-chairLocal.x, chairLocal.y, chairLocal.z);
        public static float KidSeatX => -LiftChairGeo.KidSeatX;
        public static Vector3 KidSeatLocal => MirrorSeat(LiftChairGeo.KidSeatLocal);
        public static Vector2 KidSeatSpan => new Vector2(-LiftChairGeo.KidSeatSpan.y, -LiftChairGeo.KidSeatSpan.x);
        public static float CoachSeatX => -LiftChairGeo.CoachSeatX;
        /// <summary>Armrest span of the instructor's (outer right) seat, chair x (clip checks).</summary>
        public static Vector2 CoachSeatSpan => new Vector2(-LiftChairGeo.CoachSeatSpan.y, -LiftChairGeo.CoachSeatSpan.x);
        /// <summary>His glide stops beside the kid's (BottomSpot), skis fully on the yard (tails 1 m behind the boots).</summary>
        public const float CoachGlideEndZ = GlideEndZ - 0.3f;
        /// <summary>
        /// Where the instructor waits (a good example): on the clear side, 2 m further out than <see cref="ClearSpot"/>
        /// and 2.8 m further on (the kid arrives facing sideways, skis 1.4 m ahead of him) (away from the follow camera, which sits behind the kid): never between the camera and
        /// the kid, skis well apart from the kid's. He faces the camera with a slight turn to the kid (the builder's spot).
        /// </summary>
        public static Vector3 CoachSpot => new Vector3(ClearSpot.x - 2f, YardY, ClearSpot.z - 2.8f);
        /// <summary>
        /// Where the instructor goes at the end (Finale), out of the shot: well behind the Results camera (which looks
        /// at Pip from the far side of the yard), in the open strip between the pines (branches from x −8.9 out) and
        /// the bull wheel's chairs (x −5.4 in).
        /// </summary>
        public static Vector3 CoachOutSpot => new Vector3(ClearSpot.x - 0.1f, YardY, -16.5f);
        /// <summary>Bend of his way there: in from the tree line first, then straight on.</summary>
        public static Vector3 CoachOutBend => new Vector3(ClearSpot.x - 0.3f, YardY, -10.5f);
        /// <summary>Where the follow camera ends up in the Clear step (ground plane), for facing him and for tests.</summary>
        public static Vector3 ClearCamXZ => new Vector3(ClearSpot.x - 1.6f, YardY, ClearSpot.z + 5.5f);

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

        /// <summary>
        /// Where a straight ski of half length <paramref name="half"/> centred over z rests on the ground (deck, ramp,
        /// yard): the upper hull of the ground under it, so over the ramp top it rocks on the edge and in the dip at the
        /// bottom it bridges tip to tail, never sinking in. <paramref name="y"/> = height under the ski centre,
        /// <paramref name="pitchDeg"/> = nose-down pitch riding −Z (+ = down the ramp). Pure.
        /// </summary>
        public static void SkiRest(float z, float half, out float y, out float pitchDeg)
        {
            const int N = 12;
            // samples from the tail (z + half, behind when riding −Z) to the tip (z − half)
            var zs = new float[N + 1]; var ys = new float[N + 1];
            for (int i = 0; i <= N; i++) { zs[i] = z + half - 2f * half * i / N; ys[i] = GroundY(zs[i]); }
            // the hull edge under the centre: the line through two samples, one each side, with every sample under it
            float bestY = float.NegativeInfinity, bestSlope = 0f;
            for (int a = 0; a <= N / 2; a++)
                for (int b = N / 2; b <= N; b++)
                {
                    if (a == b) continue;
                    float slope = (ys[b] - ys[a]) / (zs[b] - zs[a]);   // dy/dz
                    bool ok = true;
                    for (int i = 0; i <= N && ok; i++) ok = ys[i] <= ys[a] + slope * (zs[i] - zs[a]) + 1e-5f;
                    if (!ok) continue;
                    float yc = ys[a] + slope * (z - zs[a]);
                    if (yc > bestY) { bestY = yc; bestSlope = slope; }
                }
            if (float.IsNegativeInfinity(bestY)) { y = GroundY(z); pitchDeg = PitchAt(z); return; }
            y = bestY;
            pitchDeg = Mathf.Atan(bestSlope) * Mathf.Rad2Deg;   // ground rising toward +z = nose (−z) down
        }

        /// <summary>Hill height beyond the deck (z &gt; DeckEndZ), steeper than the arriving cable so chairs clear it.</summary>
        public static float HillY(float z) => z <= DeckEndZ ? YardY : YardY - (z - DeckEndZ) * Mathf.Tan(HillDeg * Mathf.Deg2Rad);
    }
}
