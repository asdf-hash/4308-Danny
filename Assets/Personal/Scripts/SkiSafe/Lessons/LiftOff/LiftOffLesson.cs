using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 4, Getting off the lift, at a top station (scene built by LiftOffSceneBuilder; every lift part is a
    /// named placeholder; layout in <see cref="LiftTopGeo"/>). The kid (skier_1) rides up seated on a chair with the
    /// bar down; chairs run on <see cref="LiftChairs"/>. The instructor rides on the other seat of the same chair
    /// (feet locked, upper body twists to point), stands and glides down with the kid, then moves to his own side
    /// (the builder's "Instructor Spot", between the lines past the ramp).
    /// Little: raise the bar when the instructor says (at the "raise the bar" sign), STAND when the skis touch (the
    /// chair waits at the unload point), glide down the ramp, tap where to go (2 places in the world). Big: raise the
    /// bar once past the sign (earlier = wrong), STAND when the skis touch, glide, 4 places (move
    /// clear). Both tiers: the bar glows past the sign and STAND pulses when the skis touch. No timer: the chair waits. Poses: <see cref="SkierPoseRig"/> with <see cref="LiftOffPoses"/>.
    /// This file: setup, phases, camera, sound. Steps: .Steps.cs; motions: .Moves.cs; dev pose stepper: .Dev.cs.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Lesson)]
    public partial class LiftOffLesson : LessonBase
    {
        public override string LessonId => LiftOffRules.Lesson;

        [Header("Characters")]
        public GameObject skierPrefab;        // skier_1 (the kid)
        public GameObject instructorPrefab;   // skier_2 (adult size)
        public Material baseMaterial;         // lit material copied for flat colours (snow.mat)

        [Header("Scene (from the builder)")]
        public LiftChairs lift;
        public Transform instructorSpot;
        public Transform pipSpot;
        public Transform cameraSpot;
        public Transform raiseBarSign;
        public Transform unloadSign;
        public float pipScale = 0.55f;
        public float skierScale = 1f;
        public float lessonHFov = 70f;

        [Header("Sound (LiftOffSounds paths)")]
        public AudioClip windLoopClip;
        public AudioClip popClip, wrongClip, barClunkClip, skisTouchClip, liftLoopClip, towerClatterClip, swooshClip, glideLoopClip, stepClip;

        enum CamMode { Main, Follow }

        LiftOffUi ui;
        Transform kid;
        SkierPoseRig pose;
        CamMode camMode;
        float followYaw = 180f, camWide;   // follow camera heading (the lift's, fixed per run) and the move-clear widening
        int chair;          // the kid's chair (index into lift.chairs)
        int resultStars;
        AudioSource sfx, wind, glide, hum;

        protected override void Awake()
        {
            base.Awake();
            GameClock.CapFrameRate(60);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Cam.nearClipPlane = 0.1f;
            skierPrefab = KidModels.Player(skierPrefab);          // the own characters, over what the scene was built with
            instructorPrefab = KidModels.Instructor(instructorPrefab);
            BuildPip(c => FlatMat(c, 0.3f));
            BuildKid();
            SpawnInstructor(instructorPrefab, instructorSpot, skierScale);
            if (Coach != null)
            {
                Coach.ShowSkiGear(true);
                Coach.lockFeet = true;   // seated: the root never yaws, the upper body twists to point
            }
            if (lift == null) Log.Error("lesson." + LessonId, "no LiftChairs in the scene");
            ui = new LiftOffUi
            {
                OnStart = () => Flow.Go(LessonPhase.Play),
                OnRetry = () => Flow.Go(LessonPhase.Play),
                OnMap = ExitToMap,
                OnNext = NextScene != null ? GoToNextLesson : (System.Action)null,
            };
            BuildAudio();
            BuildDevPanel();
            BeginLesson();
        }

        Material FlatMat(Color c, float smooth)
        {
            var m = baseMaterial != null ? new Material(baseMaterial) : PipBuilder.Flat(c, smooth);
            m.mainTexture = null;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        void BuildKid()
        {
            GameObject go = skierPrefab != null ? Instantiate(skierPrefab) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Kid Skier";
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            go.transform.localScale = Vector3.one * skierScale;
            kid = go.transform;
            var anim = go.GetComponentInChildren<Animator>();
            if (anim != null) anim.enabled = false;   // no clip: the pose rig owns the bones
            SkiPoles.Remove(kid);   // no poles in this lesson (the model's poles are skinned to the arms)
            pose = SkierPoseRig.Build(kid);
        }

        // ───────────── phases ─────────────

        protected override void OnPhaseChanged(LessonPhase from, LessonPhase to)
        {
            StopAllCoroutines();
            devIndex = -1;
            if (to != LessonPhase.Results) endArc = 1f;
            if (devLabel != null) devLabel.text = "dev poses";
            switch (to)
            {
                case LessonPhase.Title: ShowTitle(); break;
                case LessonPhase.Play: StartPlay(); break;
                case LessonPhase.Finale: StartCoroutine(Finale()); break;
                case LessonPhase.Results: ShowResults(); break;
            }
        }

        protected override void OnTierChanged()
        {
            if (Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale)) Flow.Go(LessonPhase.Title);
            else if (Flow.Is(LessonPhase.Title)) ShowTitle();
        }

        protected override void OnLanguageChanged()
        {
            ui.RefreshLanguage();
            switch (Flow.Phase)
            {
                case LessonPhase.Results: RenderResults(false); break;
                case LessonPhase.Play:
                case LessonPhase.Finale:
                    if (Coach != null && Coach.IsTalking) Coach.Restart();
                    break;
            }
        }

        void ShowTitle()
        {
            ClearStep();
            ResetKid();
            ShowCorner(true);
            PlacePipAtSpot();
            ui.ShowTitle();
            PipOnTitle(true);   // beside the card, out of the way of the lift
        }

        void PlacePipAtSpot()
        {
            if (pipSpot != null) PlacePip(pipSpot.position, pipSpot.eulerAngles.y, pipScale);
            else PlacePip(new Vector3(-6f, LiftTopGeo.YardY, -7f), 200f, pipScale);
        }

        System.Collections.IEnumerator Finale()
        {
            ClearStep();
            Say("lift_off.coach.finale");
            Cruise(RideSpeed);   // the next chair comes in over the empty ramp
            // all at once: he talks, walks off across the open yard, and the camera swings round the kid to the end shot
            StartEndArc();
            CoachExit();
            while (endArc < 1f) yield return null;
            yield return WaitTalk(FinaleTalkMax);   // never show results over a line still being spoken
            Flow.Go(LessonPhase.Results);
        }

        void ShowResults()
        {
            ClearStep();
            if (!coachSettled && !coachExiting) { StopCoachOff(); FinishCoachExit(); }   // (skipped Finale): he is out of the shot anyway
            Hold();   // eases to a stop (~1 s): it is in view while the camera glides round
            PlacePipAtSpot();
            resultStars = run != null ? run.Stars : StarRules.Max;
            AwardStars(resultStars);
            if (resultStars >= 2 && pose != null) pose.Play(KidPoses.Cheer(pose.Current));
            RenderResults(true);
            Log.Info("lesson." + LessonId, "results: " + resultStars + " stars, first-try steps " + (run != null ? run.FirstTryRight : 0) + "/" +
                                           (run != null ? run.Count : 0) + (run != null && run.WrongIds.Count > 0 ? ", wrong " + string.Join(",", run.WrongIds) : ""));
        }

        void RenderResults(bool animate)
        {
            string remember = run != null && run.WrongIds.Count > 0 ? Loc.Get(LiftOffRules.WrongKey(run.WrongIds[0])) : Loc.Get("lift_off.remember.all_good");
            ui.ShowResults(resultStars, remember, animate);
            if (Tier == AgeTier.Little || !ActiveProfile.TextOn) SayRemember(remember);
        }

        // ───────────── update / camera ─────────────

        void Update()
        {
            float dt = Mathf.Min(GameClock.DeltaTime, 0.05f);
            if (ui == null) return;
            TickLift(dt);
            if (seated) CoachBarHands.Tick(Coach, KidBar, LiftTopGeo.CoachSeatX, CoachBarHands.Down(KidBar) > 0.6f);
            if (hum != null && lift != null) hum.volume = Mathf.Lerp(hum.volume, Mathf.Clamp01(Mathf.Abs(lift.Speed) / RideSpeed) * HumVolume, dt * 4f);
            if (Flow.Is(LessonPhase.Play)) TickPlay(dt);
        }

        protected override void UpdateCamera(float dt)
        {
            if (ui == null) return;
            bool lesson = Flow.Is(LessonPhase.Play) || devIndex >= 0;   // Finale: already the end shot (EndArc swings there)
            if (lesson && cameraSpot != null)
            {
                Vector3 pos = cameraSpot.position;
                Quaternion rot = cameraSpot.rotation;
                if (camMode == CamMode.Follow && kid != null)
                {
                    // behind the kid's LEFT shoulder (the instructor rides on the kid's right) along the lift's heading, riding, standing and gliding down the ramp alike: the kid sees the
                    // station, the ramp and the signs ahead. High enough to pass over the "raise the bar" board; for the
                    // move-clear step it swings back, up and over to the right shoulder (the clear side, the instructor's spot).
                    float wantWide = run != null && run.Step == LiftOffStep.Clear ? 1f : 0f;
                    camWide = Mathf.MoveTowards(camWide, wantWide, dt * 0.6f);
                    float w = Mathf.SmoothStep(0, 1, camWide);
                    Vector3 f = Quaternion.Euler(0, followYaw, 0) * Vector3.forward, r = Vector3.Cross(Vector3.up, f);
                    Vector3 chest = kid.position + Vector3.up * 0.95f;
                    // 1.25 m left: between the chair's bar arm (0.92 m left of the kid's seat; the chair behind passes here) and the
                    // tower poles between the lines; 1.6 m right for the clear step
                    // wide: back and up so every "where now?" place shows (the ramp behind to the bull wheel ahead)
                    pos = chest - f * Mathf.Lerp(2.6f, 5.5f, w) + r * Mathf.Lerp(-1.25f, 1.6f, w) + Vector3.up * Mathf.Lerp(0.9f, 2.6f, w);
                    Vector3 look = chest + f * Mathf.Lerp(7f, 3f, w) + r * Mathf.Lerp(0f, 0.6f, w) - Vector3.up * 0.9f;
                    // the wide shot swings out over the line: never into a parked chair (the push eases in and out, no snap)
                    Vector3 push = w > 0.001f ? ClearOfChairs(pos) - pos : Vector3.zero;
                    chairPush = Vector3.SmoothDamp(chairPush, push, ref chairPushVel, 0.3f, Mathf.Infinity, dt);
                    pos += chairPush;
                    rot = Quaternion.LookRotation(look - pos);
                }
                MoveCamera(pos, rot, camMode == CamMode.Follow ? 5f : 2.5f, dt);
                EaseFov(Mathf.Clamp(VerticalFov(lessonHFov, Cam.aspect), 35f, 100f), dt);
                return;
            }
            float fov = Screen.height >= Screen.width ? 62f : 48f;
            Vector3 p; Quaternion rr;
            if (kid != null && (Flow.Is(LessonPhase.Finale) || Flow.Is(LessonPhase.Results))) EndShot(fov, out p, out rr);
            else
            {
                if (Pip == null || !Pip.gameObject.activeSelf) return;
                StageShot(new Vector3(Pip.position.x, PipBaseY, Pip.position.z), Pip.eulerAngles.y, Pip.localScale.y, kid, fov, 1.25f, out p, out rr);
            }
            EndArc(ref p, ref rr, ref fov, dt);
            MoveCamera(p, rr, 4f, dt);
            EaseFov(fov, dt);
        }

        /// <summary>
        /// Pushes a camera position out of every chair's box (chair space: seat width, grip down past the footrest, bar arm
        /// in front) plus <see cref="ChairCamMargin"/>, along the shortest sideways way out. Only the wide shots use it.
        /// </summary>
        Vector3 ClearOfChairs(Vector3 pos)
        {
            if (lift == null) return pos;
            const float halfX = LiftChairGeo.Width * 0.5f + 0.2f + ChairCamMargin, top = 0.3f + ChairCamMargin, bottom = -3.4f - ChairCamMargin;
            const float back = -0.9f - ChairCamMargin, front = 1.3f + ChairCamMargin;
            foreach (var c in lift.chairs)
            {
                if (c == null) continue;
                Vector3 l = c.InverseTransformPoint(pos);
                if (l.x < -halfX || l.x > halfX || l.y < bottom || l.y > top || l.z < back || l.z > front) continue;
                float dx = l.x < 0 ? -halfX - l.x : halfX - l.x, dz = l.z < (back + front) * 0.5f ? back - l.z : front - l.z;
                if (Mathf.Abs(dx) < Mathf.Abs(dz)) l.x += dx; else l.z += dz;
                pos = c.TransformPoint(l);
            }
            return pos;
        }

        const float ChairCamMargin = 0.5f;   // wide: the eased push may lag a little
        Vector3 chairPush, chairPushVel;

        // ───────────── sound (2D, no falloff on WebGL) ─────────────

        void BuildAudio()
        {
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
            // cartoon sounds in place of the foley (see CartoonSfx); no glide loop, lift hum or tower clatter
            barClunkClip = CartoonSfx.Get(CartoonSfx.Bonk); skisTouchClip = CartoonSfx.Get(CartoonSfx.Blop);
            swooshClip = CartoonSfx.Get(CartoonSfx.Whee); stepClip = CartoonSfx.Get(CartoonSfx.Pip);
            glideLoopClip = null; liftLoopClip = null; towerClatterClip = null;
            sfx = Source("Sfx", false);
            wind = Source("Wind", true);
            wind.clip = windLoopClip;
            wind.volume = FallSounds.WindVolume;
            if (windLoopClip != null) wind.Play();
            glide = Source("Glide", true);
            glide.clip = glideLoopClip;
            hum = Source("Lift Hum", true);
            hum.clip = liftLoopClip;
            hum.volume = 0f;
            if (liftLoopClip != null) hum.Play();
        }

        void PlayAnswer(ChoiceResult r)
        {
            if (r == ChoiceResult.Right) Sfx(popClip);
            else if (r == ChoiceResult.Wrong) Sfx(wrongClip);
        }

        void Sfx(AudioClip c, float volume = 1f)
        {
            if (c == null || sfx == null) return;
            sfx.PlayOneShot(c, volume);
        }

        void GlideSound(bool on, float volume = 0.2f)
        {
            if (glide == null || glide.clip == null) return;
            glide.volume = volume;
            if (on && !glide.isPlaying) glide.Play();
            else if (!on && glide.isPlaying) glide.Stop();
        }
    }
}
