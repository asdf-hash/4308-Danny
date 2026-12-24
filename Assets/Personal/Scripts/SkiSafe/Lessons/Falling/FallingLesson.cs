using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 2, Falling &amp; getting up, on a gentle practice slope (scene built by FallingSceneBuilder). The kid
    /// skier (skier_1) glides down, wobbles, and the kid guides four steps: sit down to the side, skis across the
    /// hill below you, push up beside the uphill hip, move to the side of the trail. Real choices that world decoys
    /// would make confusing (skis; Big's sit) are picture tiles of the kid in each pose (<see cref="FallSnapshots"/>);
    /// single actions are one glowing target on the snow, and Big's move-aside has side vs middle discs. Poses: <see cref="SkierPoseRig"/>
    /// with <see cref="FallPoses"/> (scripted, no ragdoll). The instructor (skier_2, adult size) stands beside the
    /// trail; Pip only on the title and results. This file: setup, phases, camera. Steps: FallingLesson.Steps.cs.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Lesson)]
    public partial class FallingLesson : LessonBase
    {
        public override string LessonId => FallRules.Lesson;

        [Header("Characters")]
        public GameObject skierPrefab;        // skier_1 (the kid)
        public GameObject instructorPrefab;   // skier_2 (scaled to adult by Instructor.AdultScale)
        public Material baseMaterial;         // lit material copied for flat colours (snow.mat)

        [Header("Spots (from the scene builder)")]
        public Transform kidStartSpot;
        public Transform kidStopSpot;
        public Transform trailSideSpot;
        public Transform instructorSpot;
        public Transform pipSpot;
        public Transform cameraSpot;
        public float pipScale = 0.55f;
        public float skierScale = 1f;
        [Tooltip("Horizontal field of view of the lesson shot (vertical FOV adapts to the screen shape).")]
        public float lessonHFov = 75f;

        FallingUi ui;
        Transform kid;
        SkierPoseRig pose;
        PoseSnapshots snapshots;
        Vector3 kidPos;      // on the slope (y follows SlopeGeo)
        float kidYaw;
        int resultStars;
        string resultRemember;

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
            snapshots = FallSnapshots.Create(skierPrefab, skierScale, c => FlatMat(c, 0.3f));   // tile pictures, once
            SpawnInstructor(instructorPrefab, instructorSpot, skierScale);
            if (Coach != null) Coach.ShowSkiGear(true);   // outdoors: skis on (the instructor has no poles)
            ui = new FallingUi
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
            SkiPoles.Remove(kid);   // no poles while learning to fall: planted hands would push them through the body
            skiSet = SkiSet.Attach(kid);   // a ski comes off in the fall
            pose = SkierPoseRig.Build(kid);
            ResetKid();
        }

        void ResetKid()
        {
            pose?.Set(FallPoses.Ski);
            ResetSkis();
            Vector3 start = kidStartSpot != null ? kidStartSpot.position : new Vector3(-1f, 0, 9f);
            PlaceKid(start, SlopeGeo.DownhillYaw);
        }

        void PlaceKid(Vector3 p, float yaw)
        {
            kidPos = SlopeGeo.On(p);
            kidYaw = yaw;
            kid.SetPositionAndRotation(kidPos, SlopeGeo.Stand(yaw));
        }

        // ───────────── phases ─────────────

        protected override void OnPhaseChanged(LessonPhase from, LessonPhase to)
        {
            StopAllCoroutines();
            if (to != LessonPhase.Play) StopGlideSound();
            devIndex = -1;
            if (devLabel != null) devLabel.text = "dev poses";
            if (to != LessonPhase.Play && FreezeAndChoose.Active != null) FreezeAndChoose.Active.Close(false);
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
            switch (Flow.Phase)
            {
                case LessonPhase.Title: ui.ShowTitle(); break;
                case LessonPhase.Results: RenderResults(false); break;
                default:
                    // the line being spoken restarts in the new language (step routines poll IsTalking, no callback lost)
                    if (Coach != null && Coach.IsTalking) Coach.Restart();
                    break;
            }
        }

        void ShowTitle()
        {
            ClearStep();
            ResetKid();
            Coach?.ClearCue();
            ShowCorner(true);
            PlacePipAtSpot();
            ui.ShowTitle();
            PipOnTitle(true);   // beside the card: the slope behind it stays in view
        }

        void PlacePipAtSpot()
        {
            if (pipSpot != null) PlacePip(pipSpot.position, pipSpot.eulerAngles.y, pipScale);
            else PlacePip(SlopeGeo.On(0.6f, -1.5f), 180f, pipScale);
        }

        System.Collections.IEnumerator Finale()
        {
            ClearStep();
            Say("falling.coach.finale");
            if (Coach != null && Coach.Gestures != null) Coach.Gestures.Wave();
            yield return WaitTalk(FinaleTalkMax);   // never show results over a line still being spoken
            yield return GameClock.Wait(0.4f);
            Flow.Go(LessonPhase.Results);
        }

        void ShowResults()
        {
            ClearStep();
            Coach?.ClearCue();
            PlacePipAtSpot();
            resultStars = run != null ? run.Stars : StarRules.Max;
            AwardStars(resultStars);
            if (resultStars >= 2 && pose != null) pose.Play(KidPoses.Cheer(pose.Current));
            RenderResults(true);
            Log.Info("lesson." + LessonId, "results: " + resultStars + " stars, first-try steps " + (run != null ? run.FirstTryRight : 0) +
                                           "/" + FallRules.Steps.Length + (run != null && run.WrongIds.Count > 0 ? ", wrong " + string.Join(",", run.WrongIds) : ""));
        }

        /// <summary>Results texts in the current language (also on a language change; stars are not awarded again).</summary>
        void RenderResults(bool animate)
        {
            resultRemember = run != null && run.WrongIds.Count > 0 ? Loc.Get(FallRules.WrongKey(run.WrongIds[0])) : Loc.Get("falling.remember.all_good");
            ui.ShowResults(resultStars, resultRemember, animate);
            if (Tier == AgeTier.Little || !ActiveProfile.TextOn) SayRemember(resultRemember);
        }

        // ───────────── update / camera ─────────────

        const float TitleTilt = 10f;   // degrees above the lesson view
        bool kidHidden;

        /// <summary>Stops drawing the kid without deactivating him (renderer on/off states stay as they are).</summary>
        void HideKid(bool hide)
        {
            if (hide == kidHidden || kid == null) return;
            kidHidden = hide;
            foreach (var r in kid.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = hide;
        }

        void Update()
        {
            float dt = Mathf.Min(GameClock.DeltaTime, 0.05f);
            if (ui == null) return;
            TickAudio(dt);
            if (Flow.Is(LessonPhase.Play)) TickPlay(dt);
        }

        protected override void UpdateCamera(float dt)
        {
            if (ui == null) return;
            // title screen: no kid, the slope view tilted up to show what the level looks like
            bool title = Flow.Is(LessonPhase.Title) && devIndex < 0;
            HideKid(title);
            if (title && cameraSpot != null)
            {
                MoveCamera(cameraSpot.position, cameraSpot.rotation * Quaternion.Euler(-TitleTilt, 0f, 0f), 3f, dt);
                EaseFov(Mathf.Clamp(VerticalFov(lessonHFov, Cam.aspect), 35f, 100f), dt);
                return;
            }
            bool lesson = Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale) || devIndex >= 0;
            if (lesson && cameraSpot != null)
            {
                // fixed slope view that drifts a little with the kid sideways (move-aside stays in frame)
                float stopX = kidStopSpot != null ? kidStopSpot.position.x : -1f;
                Vector3 pos = cameraSpot.position + Vector3.right * (kid.position.x - stopX) * 0.3f;
                MoveCamera(pos, cameraSpot.rotation, 3f, dt);
                EaseFov(Mathf.Clamp(VerticalFov(lessonHFov, Cam.aspect), 35f, 100f), dt);
                return;
            }
            if (Pip == null || !Pip.gameObject.activeSelf) return;
            var basePos = new Vector3(Pip.position.x, PipBaseY, Pip.position.z);
            float fov = Screen.height >= Screen.width ? 62f : 48f;
            StageShot(basePos, Pip.eulerAngles.y, Pip.localScale.y, kid, fov, 3f, out var p, out var r);
            MoveCamera(p, r, 4f, dt);
            EaseFov(fov, dt);
        }
    }
}
