using System.Collections.Generic;
using System;
using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The instructor: the rigged skier_2 model scaled up to adult size. Talks (TTS only, no recorded lines, in
    /// <see cref="Loc.Current"/>, plus subtitle), explains after a wrong choice then calls a retry, and cues a
    /// target (glow, turn toward it, point with arm IK). Stands for "your grown-up"; never the answer to a
    /// real-world safety rule. Uses unscaled time so it works during a freeze.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Instructor)]
    public class Instructor : MonoBehaviour
    {
        const string Area = "instructor";
        /// <summary>Scale relative to the kid skier (same model, so this makes an adult).</summary>
        public const float AdultScale = 1.45f;
        const float SecondsPerChar = 0.065f;
        const float MinLineSeconds = 1.6f;
        const float MaxLineSeconds = 14f;

        public static Instructor Current { get; private set; }

        /// <summary>Share of the full turn toward a cued target (1 = face it, lower keeps the face toward the camera).</summary>
        public float turnShare = 0.6f;
        public float turnSpeed = 4f;
        /// <summary>The body turns at least enough that the arm never has to point more than this far off its facing.</summary>
        public float maxPointOffset = 65f;
        /// <summary>Keep the feet (root) on the home facing; turn toward cues by twisting the upper body only (skis beside a kid's skis would clip).</summary>
        public bool lockFeet;
        /// <summary>The left hand holds something (a kid's poles): point with the right arm only (waves use the right arm anyway).</summary>
        public bool leftHandBusy;
        /// <summary>Most the upper body twists with <see cref="lockFeet"/> (a torso turns ~45-50° each way; the joint-limit probe allows 50 for the spine; the arm and head turn the rest).</summary>
        public float maxTwist = 48f;
        int pointSide;

        public bool IsTalking { get; private set; }
        public string CurrentLine { get; private set; }
        public Transform CueTarget { get; private set; }
        public event Action<string> LineStarted;
        public event Action<string> LineEnded;

        InstructorArmIK arms;
        Quaternion look = Quaternion.identity;
        InstructorPosture posture;

        /// <summary>Stands the model up / sits it on a chair (null when the model lacks hips or spine bones).</summary>
        public InstructorPosture Posture => posture;
        /// <summary>Centre line to the outer edge of the (straightened) skis, world metres.</summary>
        public float SkiHalfSpan { get; private set; }
        /// <summary>Arm IK (null when the model has no arm bones): <see cref="InstructorArmIK.Drive"/> for one-off holds.</summary>
        public InstructorArmIK Arms => arms;

        /// <summary>Wave / reach-out arm gestures (null when the model has no arm bones).</summary>
        public InstructorGestures Gestures { get; private set; }

        /// <summary>The drawn talking mouth (null when the model has none).</summary>
        public InstructorMouth Mouth { get; private set; }

        /// <summary>What the head turns toward; null = the cue target, else the main camera.</summary>
        public Transform LookTarget;
        /// <summary>Head turn limits (degrees) relative to the body's facing.</summary>
        public float LookYawLimit = 50f, LookPitchLimit = 25f, LookSpeed = 6f;
        Transform head, mouth;
        Quaternion headRest, mouthRest;
        /// <summary>Seconds the talking head bob takes to fade in or out.</summary>
        const float TalkFade = 0.5f;
        float talkBlend;
        /// <summary>The head's bob right now, degrees (idle sway or talking nod).</summary>
        public float Nod { get; private set; }
        float homeYaw;
        Coroutine lineRoutine;
        string state = "idle";

        /// <summary>Spawns the instructor from the skier_2 prefab at a spot (position + facing).</summary>
        public static Instructor Spawn(GameObject skierPrefab, Transform spot, float kidScale = 1f)
        {
            var go = Instantiate(skierPrefab, spot.position, spot.rotation);
            go.name = "Instructor";
            go.transform.localScale = Vector3.one * kidScale * AdultScale;
            return go.AddComponent<Instructor>();
        }

        void Awake()
        {
            Current = this;
            homeYaw = transform.eulerAngles.y;
            head = InstructorArmIK.FindDeep(transform, "head");
            mouth = InstructorArmIK.FindDeep(transform, "mouth");
            if (head != null) headRest = head.localRotation;
            if (mouth != null) mouthRest = mouth.localRotation;
            SkiPoles.Remove(transform);   // never carries poles: pointing and gestures look clean, skis stay
            arms = InstructorArmIK.Build(transform);
            Gestures = InstructorGestures.Attach(gameObject, arms);
            Mouth = InstructorMouth.Attach(this);
            posture = InstructorPosture.Build(transform);
            if (posture != null && GetComponent<KidLife>() != null) posture.Straighten = 0f;   // our model already stands upright
            if (arms != null) arms.Posture = posture;
            SkiHalfSpan = SkiStance.Straighten(transform);   // parallel skis (the mesh splays them tips-out)
            RigWatchdog.Attach(transform);   // re-parenting (onto / off a chair) stalls the IK graph: rebuild it
            SubtitleBar.Ensure();
            SetState("idle");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (CueTarget != null) Glow.Off(CueTarget);
        }

        void SetState(string s)
        {
            Log.State(Area, state, s);
            state = s;
        }

        /// <summary>Use the current facing as the rest direction (call after the lesson places the instructor).</summary>
        public void SetHome() => homeYaw = transform.eulerAngles.y;

        // ───────────── talking ─────────────

        /// <summary>
        /// Speaks a string-table line (voice clip / TTS; subtitle only when Read aloud is Off or no voice exists).
        /// A line never cuts off the one being spoken: it waits in a short queue (user: "the next instructions come in"
        /// and cut the TTS). The same line already playing or waiting is not repeated (its callback is chained);
        /// past <see cref="MaxQueued"/> waiting lines the oldest waiting one is dropped (its callback still runs).
        /// </summary>
        public void Say(string lineId) => Say(lineId, null);

        public void Say(string lineId, Action done) => Enqueue(new Pending { key = lineId, done = done });

        /// <summary>
        /// Speaks text that is not a table key (results "remember" line). Text with the same <paramref name="tag"/>
        /// playing or waiting is replaced (a re-render after a language change), not queued twice.
        /// </summary>
        public void SayText(string text, string tag, Action done = null) => Enqueue(new Pending { text = text, tag = tag, done = done });

        /// <summary>Restarts the line being spoken (e.g. in the new language after a switch); waiting lines and callbacks are kept.</summary>
        public void Restart()
        {
            if (lineRoutine == null) return;
            StopCoroutine(lineRoutine);
            Speech.Stop();
            lineRoutine = StartCoroutine(Line(current, false));
        }

        /// <summary>Short explanation after a wrong choice, then <paramref name="retry"/> (e.g. unfreeze the options).</summary>
        public void Explain(string lineId, Action retry)
        {
            SetState("explain");
            Say(lineId, () => { SetState("idle"); retry?.Invoke(); });
        }

        /// <summary>Most lines waiting behind the one being spoken.</summary>
        public const int MaxQueued = 3;
        /// <summary>Pause between two queued lines.</summary>
        public const float LineGap = 0.25f;

        class Pending { public string key, text, tag; public Action done; }
        readonly List<Pending> queue = new List<Pending>();
        Pending current;

        /// <summary>Lines waiting behind the one being spoken.</summary>
        public int QueuedLines => queue.Count;

        void Enqueue(Pending p)
        {
            if (lineRoutine == null) { current = p; lineRoutine = StartCoroutine(Line(p, false)); return; }
            if (p.tag != null)
            {
                if (current.tag == p.tag) { p.done = Chain(current.done, p.done); current = p; Restart(); return; }
                int at = queue.FindIndex(q => q.tag == p.tag);
                if (at >= 0) { p.done = Chain(queue[at].done, p.done); queue[at] = p; return; }
            }
            else if (p.key != null)
            {
                if (current.key == p.key) { current.done = Chain(current.done, p.done); return; }
                var same = queue.Find(q => q.key == p.key);
                if (same != null) { same.done = Chain(same.done, p.done); return; }
            }
            queue.Add(p);
            while (queue.Count > MaxQueued)
            {
                // feedback (praise / why / explanation) goes first; a question or instruction is dropped only when nothing else can be
                int at = queue.FindIndex(q => IsFeedback(q.key));
                if (at < 0) at = 0;
                var old = queue[at];
                queue.RemoveAt(at);
                Log.Info(Area, "dropped waiting line " + (old.key ?? old.tag));
                old.done?.Invoke();
            }
        }

        static bool IsFeedback(string key) =>
            key != null && (key.Contains(".why") || key.Contains(".good.") || key.Contains(".wrong.") || key.Contains(".explain"));

        static Action Chain(Action a, Action b) => a == null ? b : b == null ? a : a + b;

        IEnumerator Line(Pending p, bool afterAnother)
        {
            string text = p.text ?? Loc.Get(LineVariants.Pick(p.key));   // random alternate (<key>.altN) when the table has some
            CurrentLine = p.key;
            IsTalking = true;
            if (state == "idle") SetState("talk");
            if (afterAnother) yield return Wait(LineGap, null);
            else if (Speech.IsSpeaking) yield return Wait(3f, () => Speech.IsSpeaking, 0f);   // a tapped gear name finishes first
            LineStarted?.Invoke(p.key);

            bool voiced = Speech.Say(text);
            float seconds = Mathf.Clamp(text.Length * SecondsPerChar, MinLineSeconds, MaxLineSeconds);
            if (voiced) yield return Wait(MaxLineSeconds, () => Speech.IsSpeaking, seconds * 0.5f);
            else yield return Wait(seconds, null);

            var done = p.done;
            if (queue.Count > 0)
            {
                LineEnded?.Invoke(CurrentLine);
                current = queue[0];
                queue.RemoveAt(0);
                lineRoutine = StartCoroutine(Line(current, true));   // still talking: IsTalking stays true
            }
            else EndLine();
            done?.Invoke();
        }

        void EndLine()
        {
            lineRoutine = null;
            current = null;
            bool was = IsTalking;
            IsTalking = false;
            if (state == "talk") SetState("idle");
            if (was) LineEnded?.Invoke(CurrentLine);
        }

        /// <summary>Waits until busy() is false (after minSeconds) or maxSeconds pass; busy null = wait maxSeconds.</summary>
        static IEnumerator Wait(float maxSeconds, Func<bool> busy, float minSeconds = 0.3f)
        {
            float t = 0;
            while (t < maxSeconds)
            {
                if (busy != null && t > minSeconds && !busy()) yield break;
                t += GameClock.DeltaTime;
                yield return null;
            }
        }

        /// <summary>Stops the line being spoken and forgets the waiting ones (their callbacks do not run).</summary>
        public void StopTalking()
        {
            queue.Clear();
            if (lineRoutine != null) StopCoroutine(lineRoutine);
            Speech.Stop();
            EndLine();
        }

        // ───────────── cueing ─────────────

        /// <summary>Glows the target, turns toward it and points at it until <see cref="ClearCue"/>.</summary>
        public void Cue(Transform target)
        {
            if (Gestures != null) Gestures.Stop();
            if (CueTarget != null && CueTarget != target) Glow.Off(CueTarget);
            CueTarget = target;
            if (target == null) { ClearCue(); return; }
            Glow.On(target);
            Log.Info(Area, "cue " + target.name);
            DebugInfo.Set(Area + ".cue", target.name);
        }

        public void Cue(Transform target, string lineId)
        {
            Cue(target);
            if (!string.IsNullOrEmpty(lineId)) Say(lineId);
        }

        public void ClearCue()
        {
            if (CueTarget != null) Glow.Off(CueTarget);
            CueTarget = null;
            if (arms != null) arms.Release();
            DebugInfo.Set(Area + ".cue", "none");
        }

        /// <summary>Show or hide the model's skis (skis_2 mesh; its poles are removed in Awake): hidden indoors.</summary>
        public void ShowSkiGear(bool on)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("skis")) r.enabled = on;
        }

        public bool IsPointing => arms != null && arms.IsPointing;

        void Update()
        {
            float dt = GameClock.DeltaTime;
            bool seated = posture != null && posture.IsSeated;
            // seated, the root rides in the chair's frame: its current facing is home (the chair may turn)
            float home = seated ? transform.eulerAngles.y : homeYaw;
            float wantYaw = home;
            int side = 0;
            if (CueTarget != null)
            {
                Vector3 to = CueTarget.position - transform.position;
                to.y = 0;
                if (to.sqrMagnitude > 0.0001f)
                {
                    // turn part of the way; for targets far to the side or behind, turn enough that the arm stays
                    // within maxPointOffset of the facing (never pointing back through the body)
                    float delta = Mathf.DeltaAngle(home, Quaternion.LookRotation(to).eulerAngles.y);
                    // pick the side from where the target is relative to the instructor's home facing (stable while
                    // the body turns); right behind him, keep the side he already chose so he doesn't swing back
                    if (Mathf.Abs(delta) > 165f && pointSide != 0) delta = pointSide * Mathf.Abs(delta);
                    side = pointSide = delta >= 0 ? 1 : -1;
                    float rest = Mathf.Clamp(delta * (1 - turnShare), -maxPointOffset, maxPointOffset);
                    wantYaw = home + delta - rest;
                }
                // point right away; the arm eases toward the target while the body turns
                if (arms != null)
                {
                    // seated (chairlift): a target behind or above the shoulders (the raised safety bar) would twist the
                    // arm back over the shoulder; glow + head look only
                    Vector3 tp = TargetPoint(CueTarget);
                    if (SeatedNoPoint(tp)) arms.Release();
                    else arms.PointAt(tp, leftHandBusy ? 1 : side);
                }
            }
            else pointSide = 0;
            float ease = 1 - Mathf.Exp(-turnSpeed * dt);
            if ((lockFeet || seated) && posture != null)
            {
                float want = Mathf.Clamp(Mathf.DeltaAngle(home, wantYaw), -maxTwist, maxTwist);
                posture.Twist = Mathf.Lerp(posture.Twist, want, ease);
                wantYaw = home;
            }
            else if (posture != null) posture.Twist = Mathf.Lerp(posture.Twist, 0f, ease);
            if (seated) return;   // seated: never turn the root (feet locked in the chair)
            // turn about the body's own up: on a slope, turning about the world's up tipped the skis into the snow
            float turn = Mathf.DeltaAngle(transform.eulerAngles.y, wantYaw) * ease;
            transform.rotation = Quaternion.AngleAxis(turn, transform.up) * transform.rotation;
        }

        bool noPoint;

        /// <summary>Seated and the target is behind or above the shoulders; with a band either way so a target near the
        /// edge (the bar swinging up) doesn't toggle pointing on and off frame by frame.</summary>
        bool SeatedNoPoint(Vector3 target)
        {
            if (posture == null || posture.SeatedBlend < 0.5f) return noPoint = false;
            Vector3 local = transform.InverseTransformPoint(target);
            Vector3 neck = head != null ? transform.InverseTransformPoint(head.position) : Vector3.up * 1.2f;
            float band = noPoint ? -0.08f : 0.08f;   // already off: needs to come clearly back in front / below
            return noPoint = local.z < 0.25f + band || local.y > neck.y - band;
        }

        static Vector3 TargetPoint(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        /// <summary>World rotation that turns the body's forward toward the look target, clamped to the limits.</summary>
        Quaternion LookDelta()
        {
            Transform target = LookTarget != null ? LookTarget : CueTarget;
            Vector3 p;
            if (target != null) p = TargetPoint(target);
            else if (Camera.main != null) p = Camera.main.transform.position;
            else return Quaternion.identity;

            // from the chest: the head already turns with the spine's twist (seated / feet locked)
            Vector3 fwd = transform.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-6f) return Quaternion.identity;
            fwd = Quaternion.AngleAxis(posture != null ? posture.Twist : 0f, Vector3.up) * fwd.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 d = p - head.position;
            float horiz = new Vector2(Vector3.Dot(d, fwd), Vector3.Dot(d, right)).magnitude;
            float yaw = Mathf.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, fwd)) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, Mathf.Max(0.001f, horiz)) * Mathf.Rad2Deg;
            // a target behind: look ahead instead of pinning at the limit (and swinging across when it passes ±180°)
            if (Mathf.Abs(yaw) > 120f) { yaw = 0f; pitch = 0f; }
            yaw = Mathf.Clamp(yaw, -LookYawLimit, LookYawLimit);
            pitch = Mathf.Clamp(pitch, -LookPitchLimit, LookPitchLimit);
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * (Quaternion.AngleAxis(-pitch, right) * fwd);
            return Quaternion.FromToRotation(fwd, dir);
        }

        // talk bob after animation/IK: absolute rotations from the rest pose, so nothing accumulates
        void LateUpdate()
        {
            float t = GameClock.Time;
            if (head != null)
            {
                // the talking bob fades in and out (switched, the head snapped at the end of a line)
                talkBlend = Mathf.MoveTowards(talkBlend, IsTalking ? 1f : 0f, GameClock.DeltaTime / TalkFade);
                Nod = Mathf.Lerp(Mathf.Sin(t * 1.2f), Mathf.Sin(t * 7f) * 4f + Mathf.Sin(t * 2.3f) * 2f, Mathf.SmoothStep(0f, 1f, talkBlend));
                head.localRotation = headRest * Quaternion.Euler(Nod, 0, 0);
                if (posture != null) head.rotation = posture.HeadCorrection * head.rotation;   // spine was straightened
                look = Quaternion.Slerp(look, LookDelta(), 1 - Mathf.Exp(-LookSpeed * GameClock.DeltaTime));
                head.rotation = look * head.rotation;
            }
            if (mouth != null)
            {
                float open = IsTalking ? Mathf.Abs(Mathf.Sin(t * 11f)) * 12f : 0;
                mouth.localRotation = mouthRest * Quaternion.Euler(open, 0, 0);
            }
        }
    }
}
