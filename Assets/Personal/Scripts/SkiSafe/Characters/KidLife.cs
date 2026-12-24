using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace SkiSafe
{
    /// <summary>
    /// What keeps a character alive besides the posing code: blinking and expressions (the model's swappable
    /// "Face ..." meshes) and its authored clips (idle, wave, cheer), played straight on the model for characters no
    /// pose rig is driving (the kid being dressed, indoors). Runs on the <see cref="GameClock"/>.
    /// </summary>
    public class KidLife : MonoBehaviour
    {
        public enum Face { Neutral, Happy, Surprised, Blink, Wink }

        public AnimationClip[] clips;
        /// <summary>The kids' helmet and goggles, built on, and the hair that is tucked in under them.</summary>
        public GameObject[] worn;
        public SkinnedMeshRenderer[] hair;
        public Mesh[] looseHair;

        /// <summary>Takes the built-on gear off (Gear Up starts without and dresses the kid itself).</summary>
        public void TakeOffGear()
        {
            if (worn != null) foreach (var g in worn) if (g != null) g.SetActive(false);
            if (hair != null) for (int i = 0; i < hair.Length; i++) hair[i].sharedMesh = looseHair[i];
        }

        const float BlinkSeconds = 0.13f, FadeSeconds = 0.25f;

        readonly GameObject[] faces = new GameObject[5];
        Face shown = Face.Neutral, mood = Face.Neutral;
        float moodLeft, blinkIn = 2f, blinkLeft;
        System.Random rng;

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClip current, next;
        float fade = 1f;

        /// <summary>The expression showing right now (tests).</summary>
        public Face Shown => shown;
        /// <summary>The clip playing (or fading in), null when none.</summary>
        public string Playing => current != null ? current.name : null;

        void Awake()
        {
            rng = new System.Random(GetEntityId().GetHashCode());
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Face ") && Enum.TryParse(t.name.Substring(5), out Face f)) faces[(int)f] = t.gameObject;
        }

        /// <summary>Shows an expression for a while, then back to neutral (with blinks).</summary>
        public void Express(Face face, float seconds)
        {
            mood = face;
            moodLeft = seconds;
        }

        void Update()
        {
            float dt = GameClock.DeltaTime;
            if (moodLeft > 0f && (moodLeft -= dt) <= 0f) mood = Face.Neutral;
            if (blinkLeft > 0f) blinkLeft -= dt;
            else if ((blinkIn -= dt) <= 0f) { blinkLeft = BlinkSeconds; blinkIn = 2f + 3f * (float)rng.NextDouble(); }
            var want = blinkLeft > 0f && mood == Face.Neutral ? Face.Blink : mood;
            if (want != shown && faces[(int)want] != null)
            {
                if (faces[(int)shown] != null) faces[(int)shown].SetActive(false);
                faces[(int)want].SetActive(true);
                shown = want;
            }
            TickClips(dt);
        }

        // ───────────── clips ─────────────

        AnimationClip Find(string name)
        {
            if (clips != null)
                foreach (var c in clips) if (c != null && c.name == name) return c;
            return null;
        }

        /// <summary>Cross-fades to a clip ("Idle", "Wave", "Cheer"). A clip that does not loop falls back to Idle when done.</summary>
        public bool Play(string name)
        {
            var clip = Find(name);
            if (clip == null) return false;
            if (!graph.IsValid())
            {
                var anim = GetComponentInChildren<Animator>();
                if (anim == null) return false;
                anim.enabled = true;
                graph = PlayableGraph.Create(name + " (" + gameObject.name + ")");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                mixer = AnimationMixerPlayable.Create(graph, 2);
                AnimationPlayableOutput.Create(graph, "clips", anim).SetSourcePlayable(mixer);
                Connect(0, clip);
                current = clip;
                mixer.SetInputWeight(0, 1f);
                fade = 1f;
                graph.Evaluate(0f);
                return true;
            }
            if (clip == current) { mixer.GetInput(fade < 1f ? 1 : 0).SetTime(0); return true; }
            if (fade < 1f) Settle();
            Connect(1, clip);
            next = current = clip;
            fade = 0f;
            return true;
        }

        void Connect(int port, AnimationClip clip)
        {
            if (mixer.GetInput(port).IsValid()) { var old = mixer.GetInput(port); mixer.DisconnectInput(port); old.Destroy(); }
            var p = AnimationClipPlayable.Create(graph, clip);
            graph.Connect(p, 0, mixer, port);
        }

        void Settle()
        {
            var p = mixer.GetInput(1);
            mixer.DisconnectInput(1);
            var old = mixer.GetInput(0);
            mixer.DisconnectInput(0);
            old.Destroy();
            graph.Connect(p, 0, mixer, 0);
            mixer.SetInputWeight(0, 1f);
            mixer.SetInputWeight(1, 0f);
            next = null;
            fade = 1f;
        }

        void TickClips(float dt)
        {
            if (!graph.IsValid()) return;
            if (next != null)
            {
                fade = Mathf.Min(1f, fade + dt / FadeSeconds);
                float w = Mathf.SmoothStep(0, 1, fade);
                mixer.SetInputWeight(0, 1f - w);
                mixer.SetInputWeight(1, w);
                if (fade >= 1f) Settle();
            }
            var p = mixer.GetInput(next != null ? 1 : 0);
            if (current != null && !current.isLooping && p.GetTime() >= current.length - FadeSeconds) Play("Idle");
            graph.Evaluate(dt);
            SpreadArms();
        }

        /// <summary>Degrees the clips' hanging arms are held further out: as authored the forearms brush through the jacket.</summary>
        const float ArmSpread = 9f;
        Transform armL, armR;

        void SpreadArms()
        {
            if (armL == null) armL = InstructorArmIK.FindDeep(transform, "hand.L");
            if (armR == null) armR = InstructorArmIK.FindDeep(transform, "hand.R");
            Spread(armL, -1f);
            Spread(armR, 1f);
        }

        void Spread(Transform arm, float side)
        {
            if (arm == null || arm.childCount == 0) return;
            float hang = Mathf.Clamp01(Vector3.Dot((arm.GetChild(0).position - arm.position).normalized, -transform.up));   // raised arms stay as they are
            arm.rotation = Quaternion.AngleAxis(side * ArmSpread * Mathf.SmoothStep(0f, 1f, hang), transform.forward) * arm.rotation;
        }

        /// <summary>Stops the clips and leaves the model as it stands.</summary>
        public void StopClips()
        {
            if (graph.IsValid()) graph.Destroy();
            current = next = null;
        }

        void OnDestroy() => StopClips();
    }
}
