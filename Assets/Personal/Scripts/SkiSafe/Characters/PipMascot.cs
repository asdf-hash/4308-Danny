using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Pip's reactions and show moves (mascot only: no instructions). Attach to Pip's root. On Awake the root's children
    /// move under a "Reaction Pivot" child that the moves hop / spin / squash, so whatever moves the root (bobbing,
    /// placing) still works. Body language goes through <see cref="PipRig"/> (added if missing), which finds the model's
    /// bones or the primitive Pip's flippers by name, so any character can use it.
    /// Moves (PipMascot.Moves.cs): Cheer, Sad, Wave (hi!), PopUp (out from behind something), Celebrate (3 stars).
    /// All run on unscaled time; one at a time (a new one replaces the old); <see cref="Current"/> = Idle when done.
    /// </summary>
    public partial class PipMascot : MonoBehaviour
    {
        const string Area = "pip";

        // append only (logged by name)
        public enum Mood { Idle, Cheer, Sad, Wave, PopUp, Celebrate }

        public Mood Current { get; private set; } = Mood.Idle;
        public AudioClip cheerClip, sadClip;

        Transform pivot;
        PipRig rig;
        AudioSource audioSource;

        void Awake()
        {
            pivot = new GameObject("Reaction Pivot").transform;
            pivot.SetParent(transform, false);
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c != pivot) c.SetParent(pivot, false);
            }
            rig = GetComponent<PipRig>();
            if (rig == null) rig = gameObject.AddComponent<PipRig>();
            rig.Init();
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }

        public void Cheer() => Play(Mood.Cheer, CheerRoutine(), cheerClip);
        public void Sad() => Play(Mood.Sad, SadRoutine(), sadClip);
        /// <summary>Waves hello with the right flipper (≈2.4 s).</summary>
        public void Wave() => Play(Mood.Wave, WaveRoutine(), null);
        /// <summary>Springs up from <paramref name="depth"/> (Pip units below its spot, hidden behind something) with a ta-da (≈1.3 s).</summary>
        /// <summary><paramref name="arms"/> false = no flipper / head pose (a plain pop-up with the spring, e.g. out of a level icon).</summary>
        public void PopUp(float depth = 1.5f, bool arms = true) => Play(Mood.PopUp, PopUpRoutine(depth, arms), cheerClip);
        /// <summary>The big one for 3 stars: hops side to side, a spin jump, a star jump (≈4.6 s).</summary>
        public void Celebrate() => Play(Mood.Celebrate, CelebrateRoutine(), cheerClip);

        void Play(Mood m, IEnumerator routine, AudioClip clip)
        {
            StopAllCoroutines();
            ResetPose();
            Log.State(Area, Current, m);
            Current = m;
            if (clip != null) audioSource.PlayOneShot(clip);
            StartCoroutine(Run(routine));
        }

        IEnumerator Run(IEnumerator routine)
        {
            yield return routine;
            ResetPose();
            Log.State(Area, Current, Mood.Idle);
            Current = Mood.Idle;
        }

        void OnDisable()
        {
            // a hidden Pip stops mid-move: come back idle, not frozen in a pose
            if (Current == Mood.Idle) return;
            StopAllCoroutines();
            ResetPose();
            Log.State(Area, Current, Mood.Idle);
            Current = Mood.Idle;
        }

        void ResetPose()
        {
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            rig.Pose = PipPose.Relaxed;
        }
    }
}
