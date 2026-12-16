using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Pip's moves: each frame sets the Reaction Pivot (hop, spin, squash, sway) and a <see cref="PipPose"/>.
    /// Pose numbers are degrees from the relaxed stance. Flippers stay under about +90 (the model's big head
    /// overhangs the shoulders; higher goes through the cheeks); waving bends the forearm instead.
    /// </summary>
    public partial class PipMascot
    {
        const float FlipUp = 85f;     // flippers up and out (cheer)

        static float Ease(float k) => k * k * (3 - 2 * k);
        static float Hop(float k) => 4f * k * (1 - k);                       // 0 → 1 → 0 parabola over one hop
        /// <summary>Squash on landing / take-off, stretch in the air (volume kept).</summary>
        void Squash(float s) => pivot.localScale = new Vector3(1 / Mathf.Sqrt(s), s, 1 / Mathf.Sqrt(s));

        // two happy hops with a spin and flapping flippers (≈1.6 s)
        IEnumerator CheerRoutine()
        {
            const float dur = 1.6f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                float hop = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f));
                Squash(1f - 0.12f * Mathf.Max(0, 1 - hop * 4f));
                pivot.localPosition = Vector3.up * hop * 0.45f;
                pivot.localRotation = Quaternion.Euler(0, Mathf.SmoothStep(0, 360, Mathf.Clamp01((k - 0.25f) * 2f)), 0);
                float flap = Mathf.Sin(t * 22f) * 25f;
                var p = PipPose.Relaxed;
                p.flipL = p.flipR = FlipUp + flap;
                p.foreL = p.foreR = 20f + flap * 0.6f;
                p.headPitch = -8f * hop;
                p.headRoll = Mathf.Sin(t * 9f) * 10f;
                p.footL = p.footR = 25f * hop;
                p.tail = Mathf.Sin(t * 18f) * 25f;
                rig.Pose = p;
                yield return null;
            }
        }

        // droop, sink a little, slow head shake, then perk back up (≈2 s); gentle, never a fall
        IEnumerator SadRoutine()
        {
            const float dur = 2f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);       // in and out
                pivot.localRotation = Quaternion.Euler(6f * env, Mathf.Sin(t * 4f) * 10f * env, 0);
                pivot.localScale = new Vector3(1 + 0.03f * env, 1 - 0.06f * env, 1 + 0.03f * env);
                var p = PipPose.Relaxed;
                p.flipL = p.flipR = -12f * env;
                p.headPitch = 13f * env;
                p.headRoll = 7f * env;
                p.headYaw = Mathf.Sin(t * 4f) * 8f * env;
                p.bodyPitch = 6f * env;
                rig.Pose = p;
                yield return null;
            }
        }

        // hi! the right flipper up, forearm waving, head tilted, a little bounce on the knees (≈2.4 s)
        IEnumerator WaveRoutine()
        {
            const float dur = 2.4f, rise = 0.3f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float up = Ease(Mathf.Clamp01(t / rise)) * Ease(Mathf.Clamp01((dur - t) / rise));
                float wag = Mathf.Sin((t - rise) * 11f);
                var p = PipPose.Relaxed;
                p.flipR = 75f * up;
                p.foreR = (40f + 28f * wag) * up;
                p.swingR = 12f * up;
                p.flipL = 8f * up;
                p.headRoll = -9f * up;
                p.headYaw = 6f * up;
                p.bodyRoll = -4f * up + 2f * wag * up;
                p.tail = Mathf.Sin(t * 7f) * 18f * up;
                rig.Pose = p;
                float bounce = Mathf.Abs(Mathf.Sin(t * 5.5f)) * up;
                pivot.localPosition = Vector3.up * bounce * 0.05f;
                Squash(1f - 0.03f * (1 - bounce) * up);
                yield return null;
            }
        }

        // from hidden (depth below the spot, small) spring up past the spot and settle: surprise, both flippers flung out and held (≈1.3 s)
        IEnumerator PopUpRoutine(float depth, bool arms)
        {
            const float rise = 0.45f, dur = 1.3f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float y, s;
                if (t < rise)
                {
                    float k = t / rise;
                    y = Mathf.Lerp(-depth, 0.35f, 1 - (1 - k) * (1 - k));       // fast out, slowing at the top
                    s = Mathf.Lerp(0.6f, 1.08f, k);
                }
                else
                {
                    float k = (t - rise) / (dur - rise);                        // damped settle back onto the spot
                    float spring = Mathf.Exp(-5f * k) * Mathf.Cos(k * 14f);
                    y = 0.35f * spring;
                    s = 1f + 0.08f * spring;
                }
                pivot.localPosition = Vector3.up * y;
                Squash(s);
                float k2 = Mathf.Clamp01(t / rise);
                // surprise: flippers flung up and out as he comes out, held (with a fading flutter), head back
                float tada = arms ? Ease(Mathf.Clamp01(t / 0.25f)) : 0f;
                float flutter = Mathf.Sin(t * 24f) * 9f * Mathf.Exp(-2.5f * t);
                var p = PipPose.Relaxed;
                p.flipL = p.flipR = (85f + flutter) * tada;
                p.foreL = p.foreR = 20f * tada;
                p.headPitch = -14f * tada;
                p.headRoll = Mathf.Sin(t * 6f) * 4f * tada;
                p.footL = p.footR = arms ? 20f * (1 - k2) : 0f;
                rig.Pose = p;
                yield return null;
            }
        }

        // 3 stars: four hops left-right-left-right with flapping flippers, a spin jump, then a big star jump (≈4.6 s)
        IEnumerator CelebrateRoutine()
        {
            const float hopTime = 0.42f, spinTime = 0.8f, starTime = 0.9f, side = 0.55f;
            float x = 0;
            // hops across: each lands at the next side
            for (int i = 0; i < 4; i++)
            {
                float from = x, to = i % 2 == 0 ? side : -side;
                if (i == 3) to = 0;
                for (float t = 0; t < hopTime; t += Time.unscaledDeltaTime)
                {
                    float k = t / hopTime, h = Hop(k);
                    x = Mathf.Lerp(from, to, Ease(k));
                    pivot.localPosition = new Vector3(x, h * 0.55f, 0);
                    pivot.localRotation = Quaternion.Euler(0, (to - from) * 18f * h, (from - to) * 10f * h);
                    Squash(k < 0.12f || k > 0.88f ? 0.88f : 1f + 0.08f * h);
                    var p = PipPose.Relaxed;
                    float flap = Mathf.Sin(t * 26f) * 22f;
                    p.flipL = p.flipR = 60f + 25f * h + flap;
                    p.foreL = p.foreR = 20f + flap * 0.5f;
                    p.headPitch = -10f * h;
                    p.headRoll = (to - from) * 12f;
                    p.footL = p.footR = 30f * h;
                    p.tail = Mathf.Sin(t * 20f) * 25f;
                    rig.Pose = p;
                    yield return null;
                }
                x = to;
            }
            // spin jump
            for (float t = 0; t < spinTime; t += Time.unscaledDeltaTime)
            {
                float k = t / spinTime, h = Hop(k);
                pivot.localPosition = new Vector3(0, h * 0.9f, 0);
                pivot.localRotation = Quaternion.Euler(0, Ease(k) * 360f, 0);
                Squash(k < 0.1f || k > 0.9f ? 0.86f : 1f + 0.1f * h);
                var p = PipPose.Relaxed;
                p.flipL = p.flipR = 40f + 45f * h;
                p.foreL = p.foreR = 25f * h;
                p.footL = p.footR = 35f * h;
                rig.Pose = p;
                yield return null;
            }
            // star jump: crouch, launch with flippers up and head back, land, settle
            for (float t = 0; t < starTime; t += Time.unscaledDeltaTime)
            {
                float k = t / starTime;
                float crouch = Mathf.Clamp01(1 - Mathf.Abs(k - 0.1f) / 0.1f);
                float air = k > 0.18f && k < 0.82f ? Hop((k - 0.18f) / 0.64f) : 0;
                float land = Mathf.Clamp01(1 - Mathf.Abs(k - 0.88f) / 0.08f);
                pivot.localPosition = new Vector3(0, air * 1.1f, 0);
                pivot.localRotation = Quaternion.identity;
                Squash(1f - 0.15f * crouch - 0.1f * land + 0.1f * air);
                var p = PipPose.Relaxed;
                p.flipL = p.flipR = 88f * air - 10f * crouch + Mathf.Sin(t * 30f) * 8f * air;
                p.foreL = p.foreR = 30f * air;
                p.headPitch = -14f * air + 8f * crouch;
                p.footL = p.footR = 40f * air;
                p.tail = Mathf.Sin(t * 24f) * 30f * air;
                rig.Pose = p;
                yield return null;
            }
        }
    }
}
