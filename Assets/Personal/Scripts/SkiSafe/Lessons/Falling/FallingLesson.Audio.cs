using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 2 sounds, all 2D (no 3D falloff on WebGL): quiet wind for the whole scene, a swoosh and a ski-glide
    /// loop while gliding in and wobbling (faded out at the tip-over), a snow thump on sitting down, a click when
    /// the skis lie across, a crunch for the push-up, 2–3 snow steps when moving aside, pop / wrong for answers
    /// (taps and the freeze-and-choose). Clips are assigned by FallingSceneBuilder (FallSounds paths). Loops fade by volume in Update, so StopAllCoroutines can't cut a fade.
    /// </summary>
    public partial class FallingLesson
    {
        [Header("Sound (FallSounds paths)")]
        public AudioClip glideSwooshClip;
        public AudioClip glideLoopClip, snowThumpClip, skisClickClip, snowCrunchClip, snowStepClip, windLoopClip;
        public AudioClip popClip, wrongClip;

        const float GlideVolume = 0.22f;   // user: ski/snow sounds were far too loud
        const float FadeSpeed = 1.6f;   // volume per second

        AudioSource sfx, glide, wind;
        float glideTarget;

        AudioSource Source(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            return a;
        }

        void BuildAudio()
        {
            // cartoon sounds in place of the foley (see CartoonSfx); no glide loop
            glideSwooshClip = CartoonSfx.Get(CartoonSfx.Whee); glideLoopClip = null;
            snowThumpClip = CartoonSfx.Get(CartoonSfx.Boop); skisClickClip = CartoonSfx.Get(CartoonSfx.Bonk);
            snowCrunchClip = CartoonSfx.Get(CartoonSfx.Boing); snowStepClip = CartoonSfx.Get(CartoonSfx.Pip);
            sfx = Source("Sfx", false);
            glide = Source("Glide Loop", true);
            glide.clip = glideLoopClip;
            wind = Source("Wind", true);
            wind.clip = windLoopClip;
            wind.volume = FallSounds.WindVolume;
            if (windLoopClip != null) wind.Play();
            FreezeAndChoose.Picked += OnFreezePicked;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            FreezeAndChoose.Picked -= OnFreezePicked;
        }

        void OnFreezePicked(ChoiceOption o, ChoiceResult r)
        {
            PlayAnswer(r);
            OnStepPicked(r);
        }

        void PlayAnswer(ChoiceResult r)
        {
            if (r == ChoiceResult.Right) Sfx(popClip);
            else if (r == ChoiceResult.Wrong) Sfx(wrongClip);
        }

        void Sfx(AudioClip c, float volume = 1f, float pitch = 1f)
        {
            if (c == null || sfx == null) return;
            sfx.pitch = pitch;
            sfx.PlayOneShot(c, volume);
        }

        /// <summary>Gliding in: swoosh + the ski-glide loop fading in.</summary>
        void StartGlideSound()
        {
            Sfx(glideSwooshClip, 0.3f);
            if (glideLoopClip == null) return;
            if (!glide.isPlaying) { glide.volume = 0; glide.Play(); }
            glideTarget = GlideVolume;
        }

        /// <summary>Fades the glide loop out (tip-over, or leaving the run).</summary>
        void StopGlideSound() => glideTarget = 0f;

        void TickAudio(float dt)
        {
            if (glide == null) return;
            glide.volume = Mathf.MoveTowards(glide.volume, glideTarget, FadeSpeed * dt);
            if (glideTarget <= 0f && glide.volume <= 0f && glide.isPlaying) glide.Stop();
        }

        /// <summary>One snow step with a little pitch variation (moving aside).</summary>
        void StepSound() => Sfx(snowStepClip, 0.35f, Random.Range(0.9f, 1.1f));
    }
}
