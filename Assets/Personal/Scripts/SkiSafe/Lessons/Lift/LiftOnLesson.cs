using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3, Getting on the lift, at a chairlift loading area (scene built by LiftSceneBuilder; every lift part
    /// is a named placeholder). The kid (skier_1) starts on the blue wait line beside the lane, waits for the chair in
    /// front to pass, then slides onto the red load line (LiftOnLesson.Line.cs); chairs run on <see cref="LiftChairs"/>.
    /// Little: hand the poles to the instructor, LOOK BACK, SIT as the moving chair reaches the legs (the instructor
    /// says "here it comes"; missed = the operator stops it), tap the glowing bar (the instructor warns everyone and lowers it). Big: poles in one
    /// hand (freeze-and-choose), LOOK BACK, SIT at the right moment, "BAR COMING DOWN!" bubble, then the bar.
    /// Poses: <see cref="SkierPoseRig"/> with <see cref="LiftPoses"/>. This file: setup, phases, camera, sound.
    /// Steps: LiftOnLesson.Steps.cs; the chair coming, sitting on it moving, riding: LiftOnLesson.Boarding.cs; instructor beside / riding with the kid: LiftOnLesson.Coach.cs; dev pose stepper: LiftOnLesson.Dev.cs.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Lesson)]
    public partial class LiftOnLesson : LessonBase
    {
        public override string LessonId => LiftRules.Lesson;

        [Header("Characters")]
        public GameObject skierPrefab;        // skier_1 (the kid)
        PoseSnapshots poleShots, warnShots;
        public GameObject instructorPrefab;   // skier_2 (adult size)
        public Material baseMaterial;         // lit material copied for flat colours (snow.mat)

        [Header("Scene (from the builder)")]
        public LiftChairs lift;
        public Transform kidSpot;             // on the red load line (where the chair picks the kid up)
        public Transform kidStartSpot;        // on the blue wait line beside the lane, facing it (start of the run; kidSpot if missing)
        public Transform loadLine;            // the red "Load Line" strip (tap target of the line step)
        public Transform instructorSpot;
        public Transform pipSpot;
        public Transform cameraSpot;
        public Transform waitCameraSpot;      // frames the blue wait line, the red line and the passing chair (cameraSpot if missing)
        public Transform lookBackCameraSpot;
        public float pipScale = 0.55f;
        public float skierScale = 1f;
        public float lessonHFov = 70f;

        [Header("Sound (LiftSounds paths)")]
        public AudioClip windLoopClip;
        public AudioClip popClip, wrongClip, chairBumpClip, barClunkClip, swooshClip, motorLoopClip, sheaveClip;

        enum CamMode { Main, LookBack, Ride, Wait, Chair }
        /// <summary>Riding: the camera moves with the chair, out to its right front (outside the tower crossarms), looking back at the riders.</summary>
        static readonly Vector3 ChairCamLocal = new Vector3(2.8f, -1.3f, 2.6f), ChairLookLocal = new Vector3(-0.25f, -2.25f, 0f);
        Vector3 rideCamPos;

        LiftUi ui;
        Transform kid, kidHandL, kidHandR, coachHand;
        SkierPoseRig pose;
        LiftPoles poles;
        CamMode camMode;
        int chair;          // the kid's chair (index into lift.chairs)
        float sContact;     // cable distance where that chair's seat touches the kid's legs
        int resultStars;
        AudioSource sfx, wind, motor;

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
                Coach.lockFeet = true;   // skis stay parallel beside the kid's; the upper body twists toward cues
                Coach.ShowSkiGear(true);
                coachHand = InstructorArmIK.FindDeep(Coach.transform, "fingers.L");   // poles in the left hand: the right one waves and points
            }
            var poleShaft = FlatMat(new Color(0.75f, 0.78f, 0.82f), 0.5f);
            var poleDark = FlatMat(new Color(0.12f, 0.14f, 0.2f), 0.3f);
            poles = LiftPoles.Create(poleShaft, poleDark);
            // Big's pole tiles: the kid holding the poles each way, rendered once (text tiles without a GPU)
            // (darker shafts than the world poles so they read against the snow in a small tile)
            poleShots = LiftPoleShots.Create(skierPrefab, skierScale, FlatMat(new Color(0.2f, 0.26f, 0.42f), 0.4f), poleDark,
                                             FlatMat(new Color(0.95f, 0.45f, 0.1f), 0.3f));
            if (lift == null) Log.Error("lesson." + LessonId, "no LiftChairs in the scene");
            // Big's "bar coming down" tiles: the kid on a copy of a real chair, posed per option
            else warnShots = LiftWarnShots.Create(skierPrefab, skierScale, lift.chairs.Length > 0 ? lift.chairs[0] : null,
                                                  FlatMat(Color.white, 0.2f), FlatMat(new Color(0.9f, 0.2f, 0.15f), 0.2f));
            float kidZ = kidSpot != null ? kidSpot.position.z : 0f;
            sContact = lift != null ? lift.Path.SAtUpZ(LiftChairGeo.ContactGripZ(kidZ, skierScale)) : 0f;
            ui = new LiftUi
            {
                OnStart = () => Flow.Go(LessonPhase.Play),
                OnRetry = () => Flow.Go(LessonPhase.Play),
                OnMap = ExitToMap,
                OnNext = NextScene != null ? GoToNextLesson : (System.Action)null,
                OnAction = HandleAction,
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
            SkiPoles.Remove(kid);   // the model's poles are skinned to the arms: placeholder poles (LiftPoles) instead
            kidHalfSpan = SkiStance.Straighten(kid);   // parallel skis (the mesh splays them tips-out)
            pose = SkierPoseRig.Build(kid);
            kidHandL = InstructorArmIK.FindDeep(kid, "fingers.L");
            kidHandR = InstructorArmIK.FindDeep(kid, "fingers.R");
        }

        /// <summary>
        /// Kid back on the wait line (dev stepper: on the load line) holding a pole in each hand, instructor standing
        /// beside them (out of the chair). Lift stopped: on the wait line with the chair in front still to pass the
        /// load point; on the load line with the kid's chair <see cref="ApproachDistance"/> before the legs.
        /// </summary>
        void ResetKid(bool atLoadLine = false)
        {
            kid.SetParent(null, true);
            kid.localScale = Vector3.one * skierScale;
            var start = atLoadLine || kidStartSpot == null ? kidSpot : kidStartSpot;
            if (start != null) kid.SetPositionAndRotation(start.position, start.rotation);
            ResetCoach(atLoadLine);
            pose?.Set(LiftPoses.Stand);
            seated = false;
            sitGo = sitWindow = operatorStop = chairAtLegs = false;
            barDown = slowTold = false;
            poles.TipDir = LiftPoles.DefaultTip;
            poles.SnapTips();
            if (kidHandL != null && kidHandR != null) poles.MoveTo(kidHandL, kidHandR, kid, 0f);
            Glow.Off(poles.transform);
            if (lift != null)
            {
                lift.Speed = 0f;
                chair = 0;
                if (atLoadLine) lift.PlaceChair(chair, sContact, ApproachDistance);
                lift.SetAllBars(0f);
            }
            if (!atLoadLine) PlaceChairsForWait();
            else { prevPassed = true; passing = false; }
            camMode = atLoadLine ? CamMode.Main : CamMode.Wait;
        }

        // ───────────── phases ─────────────

        protected override void OnPhaseChanged(LessonPhase from, LessonPhase to)
        {
            StopAllCoroutines();
            approaching = false;
            passing = false;
            devIndex = -1;
            if (devLabel != null) devLabel.text = "dev poses";
            if (to != LessonPhase.Play && FreezeAndChoose.Active != null) FreezeAndChoose.Active.Close(false);
            if (Coach != null && Coach.Gestures != null) Coach.Gestures.ReachOut(false);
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
            else PlacePip(new Vector3(2f, 0, 1.5f), 200f, pipScale);
        }

        System.Collections.IEnumerator Finale()
        {
            ClearStep();
            Say("lift_on.coach.finale");   // no wave: seated, his hand stays on the bar while riding away
            rideCamPos = camMode == CamMode.Chair ? Cam.transform.position : cameraSpot != null ? cameraSpot.position : Cam.transform.position;
            camMode = CamMode.Ride;   // the camera stays where it is and watches the chair ride on
            for (float t = 0; t < 6f; t += GameClock.DeltaTime)
            {
                if (lift != null) lift.Speed = Mathf.MoveTowards(lift.Speed, RideSpeed, RideAccel * GameClock.DeltaTime);   // already riding: same speed
                if (t > 4f && !(Coach != null && Coach.IsTalking)) break;
                yield return null;
            }
            yield return WaitTalk(FinaleTalkMax);   // never show results over a line still being spoken
            Flow.Go(LessonPhase.Results);
        }

        void ShowResults()
        {
            ClearStep();
            if (lift != null) lift.Speed = 0f;
            PlacePipAtSpot();
            resultStars = run != null ? run.Stars : StarRules.Max;
            AwardStars(resultStars);
            RenderResults(true);
            Log.Info("lesson." + LessonId, "results: " + resultStars + " stars, first-try steps " + (run != null ? run.FirstTryRight : 0) + "/" +
                                           (run != null ? run.Count : 0) + (run != null && run.WrongIds.Count > 0 ? ", wrong " + string.Join(",", run.WrongIds) : ""));
        }

        void RenderResults(bool animate)
        {
            string remember = run != null && run.WrongIds.Count > 0 ? Loc.Get(LiftRules.WrongKey(run.WrongIds[0])) : Loc.Get("lift_on.remember.all_good");
            ui.ShowResults(resultStars, remember, animate);
            if (Tier == AgeTier.Little || !ActiveProfile.TextOn) SayRemember(remember);
        }

        // ───────────── update / camera ─────────────

        void Update()
        {
            float dt = Mathf.Min(GameClock.DeltaTime, 0.05f);
            if (ui == null) return;
            ui.Tick();
            if (Flow.Is(LessonPhase.Play)) TickPlay(dt);
            TickCoachBar();
            UpdateMotor(dt);
        }

        protected override void UpdateCamera(float dt)
        {
            if (ui == null) return;
            bool lesson = Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale) || devIndex >= 0;
            // title: the camera stays where the scene put it (the lesson's main shot), no move to Pip's spot
            if (Flow.Is(LessonPhase.Title) && devIndex < 0) return;
            if (lesson && cameraSpot != null)
            {
                Vector3 pos = cameraSpot.position;
                Quaternion rot = cameraSpot.rotation;
                if (camMode == CamMode.LookBack && lookBackCameraSpot != null) { pos = lookBackCameraSpot.position; rot = lookBackCameraSpot.rotation; }
                else if (camMode == CamMode.Wait && waitCameraSpot != null) { pos = waitCameraSpot.position; rot = waitCameraSpot.rotation; }
                else if (camMode == CamMode.Chair && KidChair != null)
                {
                    pos = KidChair.TransformPoint(ChairCamLocal);
                    rot = Quaternion.LookRotation(KidChair.TransformPoint(ChairLookLocal) - pos);
                }
                else if (camMode == CamMode.Ride)
                {
                    // stay put and watch the chair ride up the line
                    pos = rideCamPos;
                    rot = Quaternion.LookRotation(kid.position + Vector3.up * 0.6f - pos);   // always on the kid, riding away
                }
                MoveCamera(pos, rot, camMode == CamMode.Ride ? 2f : 3f, dt);
                EaseFov(Mathf.Clamp(VerticalFov(lessonHFov, Cam.aspect), 35f, 100f), dt);
                return;
            }
            if (Pip == null || !Pip.gameObject.activeSelf) return;
            // results: the kid is up the line on the stopped chair, far from Pip's spot: the camera stays on the kid
            // (from where the finale camera stood), in the upper part of the screen above the card. Pip is drawn by his own camera.
            float fov = Screen.height >= Screen.width ? 62f : 48f;
            if (kid != null)
            {
                Vector3 away = rideCamPos == Vector3.zero ? -kid.forward : rideCamPos - kid.position;
                LessonFraming.FrameKid(kid, away, 6f, 20f, fov, Cam.aspect, out var kp, out var kr);
                MoveCamera(kp, kr, 3f, dt);
                EaseFov(fov, dt);
                return;
            }
            var basePos = new Vector3(Pip.position.x, PipBaseY, Pip.position.z);
            StageShot(basePos, Pip.eulerAngles.y, Pip.localScale.y, out var p, out var r);
            MoveCamera(p, r, 4f, dt);
            EaseFov(fov, dt);
        }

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
            // cartoon sounds in place of the foley (see CartoonSfx); no motor hum or rattles
            chairBumpClip = CartoonSfx.Get(CartoonSfx.Boop); barClunkClip = CartoonSfx.Get(CartoonSfx.Bonk);
            swooshClip = CartoonSfx.Get(CartoonSfx.Whee); motorLoopClip = null; sheaveClip = null;
            sfx = Source("Sfx", false);
            wind = Source("Wind", true);
            wind.clip = windLoopClip;
            wind.volume = FallSounds.WindVolume;
            if (windLoopClip != null) wind.Play();
            motor = Source("Lift Motor", true);
            motor.clip = motorLoopClip;
            motor.volume = LiftSounds.MotorIdleVolume;
            if (motorLoopClip != null) motor.Play();
            FreezeAndChoose.Picked += OnFreezePicked;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            FreezeAndChoose.Picked -= OnFreezePicked;
        }

        void OnFreezePicked(ChoiceOption o, ChoiceResult r) => PlayAnswer(r);

        void PlayAnswer(ChoiceResult r)
        {
            if (r == ChoiceResult.Right) Sfx(popClip);
            else if (r == ChoiceResult.Wrong) Sfx(wrongClip);
        }

        /// <summary>The motor hum rises and pitches up with the lift's speed (idles quietly while it stands).</summary>
        void UpdateMotor(float dt)
        {
            if (motor == null || motor.clip == null) return;
            float k = lift != null ? Mathf.Clamp01(lift.Speed / RideSpeed) : 0f;
            float ease = 1 - Mathf.Exp(-3f * dt);
            motor.volume = Mathf.Lerp(motor.volume, Mathf.Lerp(LiftSounds.MotorIdleVolume, LiftSounds.MotorVolume, k), ease);
            motor.pitch = Mathf.Lerp(motor.pitch, Mathf.Lerp(0.85f, 1.05f, k), ease);
        }

        void Sfx(AudioClip c, float volume = 1f)
        {
            if (c == null || sfx == null) return;
            sfx.PlayOneShot(c, volume);
        }
    }
}
