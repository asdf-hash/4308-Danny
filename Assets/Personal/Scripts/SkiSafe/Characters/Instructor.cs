using System;
using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The instructor: the rigged skier_2 model scaled up to adult size. Talks (recorded clip or TTS in
    /// <see cref="Loc.Current"/>, plus subtitle), explains after a wrong choice then calls a retry, and cues a
    /// target (glow, turn toward it, point with arm IK). Stands for "your grown-up"; never the answer to a
    /// real-world safety rule. Uses unscaled time so it works during a freeze.
    /// </summary>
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

        public bool IsTalking { get; private set; }
        public string CurrentLine { get; private set; }
        public Transform CueTarget { get; private set; }
        public event Action<string> LineStarted;
        public event Action<string> LineEnded;

        InstructorArmIK arms;
        AudioSource voice;
        Transform head, mouth;
        Quaternion headRest, mouthRest;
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
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0;
            head = InstructorArmIK.FindDeep(transform, "head");
            mouth = InstructorArmIK.FindDeep(transform, "mouth");
            if (head != null) headRest = head.localRotation;
            if (mouth != null) mouthRest = mouth.localRotation;
            arms = InstructorArmIK.Build(transform);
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

        /// <summary>Speaks a string-table line: recorded clip for the Little tier if one exists, else TTS.</summary>
        public void Say(string lineId) => Say(lineId, null);

        public void Say(string lineId, Action done)
        {
            if (lineRoutine != null) { StopCoroutine(lineRoutine); EndLine(); }
            lineRoutine = StartCoroutine(Line(lineId, done));
        }

        /// <summary>Short explanation after a wrong choice, then <paramref name="retry"/> (e.g. unfreeze the options).</summary>
        public void Explain(string lineId, Action retry)
        {
            SetState("explain");
            Say(lineId, () => { SetState("idle"); retry?.Invoke(); });
        }

        IEnumerator Line(string lineId, Action done)
        {
            string text = Loc.Get(lineId);
            CurrentLine = lineId;
            IsTalking = true;
            if (state == "idle") SetState("talk");
            LineStarted?.Invoke(lineId);

            float seconds;
            var clip = FindClip(lineId);
            if (clip != null)
            {
                voice.clip = clip;
                voice.Play();
                Speech.ShowSubtitle(text, true);
                Log.Info(Area, "clip " + clip.name + " for " + lineId);
                seconds = clip.length;
                yield return Wait(seconds, () => voice.isPlaying);
            }
            else
            {
                bool voiced = Speech.Say(text);
                seconds = Mathf.Clamp(text.Length * SecondsPerChar, MinLineSeconds, MaxLineSeconds);
                if (voiced) yield return Wait(MaxLineSeconds, () => Speech.IsSpeaking, seconds * 0.5f);
                else yield return Wait(seconds, null);
            }
            EndLine();
            done?.Invoke();
        }

        void EndLine()
        {
            lineRoutine = null;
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
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        AudioClip FindClip(string lineId)
        {
            if (ActiveProfile.Tier != AgeTier.Little) return null;   // plan: Big tier = TTS + subtitles
            return Resources.Load<AudioClip>("SkiSafe/Voice/" + LangInfo.Code(Loc.Current) + "/" + lineId);
        }

        public void StopTalking()
        {
            if (lineRoutine != null) StopCoroutine(lineRoutine);
            voice.Stop();
            Speech.Stop();
            EndLine();
        }

        // ───────────── cueing ─────────────

        /// <summary>Glows the target, turns toward it and points at it until <see cref="ClearCue"/>.</summary>
        public void Cue(Transform target)
        {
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

        public bool IsPointing => arms != null && arms.IsPointing;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float wantYaw = homeYaw;
            if (CueTarget != null)
            {
                Vector3 to = CueTarget.position - transform.position;
                to.y = 0;
                if (to.sqrMagnitude > 0.0001f)
                    wantYaw = homeYaw + Mathf.DeltaAngle(homeYaw, Quaternion.LookRotation(to).eulerAngles.y) * turnShare;
                if (arms != null) arms.PointAt(TargetPoint(CueTarget));
            }
            var e = transform.eulerAngles;
            e.y = Mathf.LerpAngle(e.y, wantYaw, 1 - Mathf.Exp(-turnSpeed * dt));
            transform.eulerAngles = e;
        }

        static Vector3 TargetPoint(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        // talk bob after animation/IK: absolute rotations from the rest pose, so nothing accumulates
        void LateUpdate()
        {
            float t = Time.unscaledTime;
            if (head != null)
            {
                float nod = IsTalking ? Mathf.Sin(t * 7f) * 4f + Mathf.Sin(t * 2.3f) * 2f : Mathf.Sin(t * 1.2f) * 1f;
                head.localRotation = headRest * Quaternion.Euler(nod, 0, 0);
            }
            if (mouth != null)
            {
                float open = IsTalking ? Mathf.Abs(Mathf.Sin(t * 11f)) * 12f : 0;
                mouth.localRotation = mouthRest * Quaternion.Euler(open, 0, 0);
            }
        }
    }
}
