using System.Collections;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Pip's reactions (mascot only: no instructions). Attach to Pip's root. On Awake the root's children move under
    /// a "Reaction Pivot" child that the reactions animate, so whatever moves the root (bobbing, placing) still works.
    /// Flippers are found by name (FlipperL / FlipperR) and are optional, so any character can use it.
    /// </summary>
    public class PipMascot : MonoBehaviour
    {
        const string Area = "pip";

        public enum Mood { Idle, Cheer, Sad }

        public Mood Current { get; private set; } = Mood.Idle;
        public AudioClip cheerClip, sadClip;

        Transform pivot, flipL, flipR;
        Quaternion flipLRest, flipRRest;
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
            flipL = InstructorArmIK.FindDeep(pivot, "FlipperL");
            flipR = InstructorArmIK.FindDeep(pivot, "FlipperR");
            if (flipL != null) flipLRest = flipL.localRotation;
            if (flipR != null) flipRRest = flipR.localRotation;
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }

        public void Cheer() => Play(Mood.Cheer, CheerRoutine(), cheerClip);
        public void Sad() => Play(Mood.Sad, SadRoutine(), sadClip);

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

        void ResetPose()
        {
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            if (flipL != null) flipL.localRotation = flipLRest;
            if (flipR != null) flipR.localRotation = flipRRest;
        }

        // two happy hops with a spin and flapping flippers (≈1.6 s)
        IEnumerator CheerRoutine()
        {
            const float dur = 1.6f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                float hop = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f));
                float squash = 1f - 0.12f * Mathf.Max(0, 1 - hop * 4f);       // squash at landing
                pivot.localPosition = Vector3.up * hop * 0.45f;
                pivot.localScale = new Vector3(1 / squash, squash, 1 / squash);
                pivot.localRotation = Quaternion.Euler(0, Mathf.SmoothStep(0, 360, Mathf.Clamp01((k - 0.25f) * 2f)), 0);
                float flap = Mathf.Sin(t * 22f) * 25f;
                if (flipL != null) flipL.localRotation = flipLRest * Quaternion.Euler(0, 0, -100f - flap);
                if (flipR != null) flipR.localRotation = flipRRest * Quaternion.Euler(0, 0, 100f + flap);
                yield return null;
            }
        }

        // droop forward, sink a little, slow head-shake sway, then perk back up (≈2 s); gentle, never a fall
        IEnumerator SadRoutine()
        {
            const float dur = 2f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                float env = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI);              // in and out
                pivot.localRotation = Quaternion.Euler(14f * env, Mathf.Sin(t * 4f) * 12f * env, 0);
                pivot.localScale = new Vector3(1 + 0.04f * env, 1 - 0.08f * env, 1 + 0.04f * env);
                if (flipL != null) flipL.localRotation = flipLRest * Quaternion.Euler(0, 0, 12f * env);
                if (flipR != null) flipR.localRotation = flipRRest * Quaternion.Euler(0, 0, -12f * env);
                yield return null;
            }
        }
    }
}
