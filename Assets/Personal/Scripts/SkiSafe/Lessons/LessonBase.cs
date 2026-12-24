using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Shared base of every lesson scene: the <see cref="LessonFlow"/> state machine, tier, stars via
    /// <see cref="Stars"/>, instructor and Pip hooks, corner buttons (map, grown-ups settings) and camera helpers.
    /// A lesson calls <see cref="BeginLesson"/> once its scene objects exist, moves through
    /// Title → Play → (Finale) → Results with <see cref="Flow"/>, and ends with <see cref="ExitToMap"/>.
    /// </summary>
    public abstract class LessonBase : MonoBehaviour
    {
        public abstract string LessonId { get; }

        protected LessonFlow Flow { get; private set; }
        protected AgeTier Tier { get; private set; }
        protected Instructor Coach { get; private set; }
        protected Transform Pip { get; private set; }
        protected PipMascot PipFace { get; private set; }
        PipIdle pipIdle;
        LessonCorner corner;

        /// <summary>Lesson camera (Camera.main, created if missing).</summary>
        protected Camera Cam { get; private set; }
        Vector3 camPos, camVel, goalPos, goalVel;          // two cascaded springs: goal chases the target, camera chases the goal
        Quaternion camRot, goalRot;
        float camAngVel, goalAngVel, fovVel, fovGoal, fovGoalVel;
        bool fovInit;
        bool camInit, cutNext;
        int phaseFrame = -10;

        /// <summary>Frame of the last deliberate camera cut (tests don't count it as a jump).</summary>
        public static int CameraCutFrame = -1;
        /// <summary>Frame Pip was last placed (appearing somewhere new is not motion).</summary>
        public static int PipPlacedFrame = -1;
        /// <summary>A phase change that moves the camera further than this cuts instead of flying (through the scenery).</summary>
        public const float CutDistance = 6f;

        protected virtual void Awake()
        {
            Flow = new LessonFlow(LessonId);
            Tier = ActiveProfile.Tier;
            if (ActiveProfile.Get != null) Loc.Current = ActiveProfile.Get.Lang;   // also when a lesson scene is played directly
            DebugInfo.Set("tier", Tier.ToString());
            Cam = Camera.main;
            if (Cam == null)
            {
                var cgo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
                Cam = cgo.GetComponent<Camera>();
            }
            Flow.Changed += (from, to) => { phaseFrame = Time.frameCount; OnPhaseChanged(from, to); };
            Cam.gameObject.AddComponent<LessonCamera>().lesson = this;
            SettingsPanel.SkipLevelRequested += HandleSkip;
            SettingsPanel.Closed += HandleSettingsClosed;
            Loc.Changed += HandleLang;
        }

        protected virtual void OnDestroy()
        {
            SettingsPanel.SkipLevelRequested -= HandleSkip;
            SettingsPanel.Closed -= HandleSettingsClosed;
            Loc.Changed -= HandleLang;
        }

        /// <summary>Call once the scene is built: adds the corner buttons and enters the Title phase.</summary>
        protected void BeginLesson()
        {
            corner = LessonCorner.Create(ExitToMap);
            Log.Info("lesson." + LessonId, "begin, tier " + Tier + ", lang " + Loc.Current + ", text " + (ActiveProfile.TextOn ? "on" : "off"));
            Flow.Go(LessonPhase.Title);
        }

        protected virtual void OnPhaseChanged(LessonPhase from, LessonPhase to) { }

        /// <summary>A grown-up changed the tier in settings: lessons may rebuild their round. Default: nothing.</summary>
        protected virtual void OnTierChanged() { }

        /// <summary>Language changed (boot switch or settings): refresh state-dependent texts. Default: nothing.</summary>
        protected virtual void OnLanguageChanged() { }

        void HandleLang(Lang _) => OnLanguageChanged();

        void HandleSettingsClosed()
        {
            var t = ActiveProfile.Tier;
            if (t == Tier) return;
            Log.State("lesson." + LessonId + ".tier", Tier, t);
            Tier = t;
            DebugInfo.Set("tier", t.ToString());
            OnTierChanged();
        }

        void HandleSkip()
        {
            Log.Info("lesson." + LessonId, "skipped from settings");
            var p = ActiveProfile.Get;
            if (p != null && !p.IsUnlocked(LessonCatalog.SkippedKey(LessonId)))
            {
                p.Unlock(LessonCatalog.SkippedKey(LessonId));   // opens the next level on the map, no stars
                ProfileStore.Default.Save();
            }
            ExitToMap();
        }

        // ───────────── characters ─────────────

        /// <summary>Instructor (skier_2 scaled to adult) at a spot; facing the spot's forward.</summary>
        protected Instructor SpawnInstructor(GameObject skierPrefab, Transform spot, float kidScale)
        {
            if (skierPrefab == null || spot == null)
            {
                Log.Warn("lesson." + LessonId, "no instructor (prefab or spot missing)");
                return null;
            }
            Coach = Instructor.Spawn(skierPrefab, spot, kidScale);
            foreach (var c in Coach.GetComponentsInChildren<Collider>()) Destroy(c);
            Coach.SetHome();
            return Coach;
        }

        /// <summary>Speaks a line through the instructor if there is one, else plain speech + subtitle.</summary>
        protected void Say(string key, Action done = null)
        {
            if (Coach != null) Coach.Say(key, done);
            else { Speech.SayKey(LineVariants.Pick(key)); done?.Invoke(); }
        }

        /// <summary>Longest a finale waits for the instructor to finish (the last step's praise + the finale line, queued).</summary>
        protected const float FinaleTalkMax = 30f;

        /// <summary>Waits until the instructor has said everything (including waiting lines), at most <paramref name="max"/> seconds.</summary>
        protected System.Collections.IEnumerator WaitForCoach(float max)
        {
            for (float t = 0; t < max && Coach != null && Coach.IsTalking; t += GameClock.DeltaTime) yield return null;
        }

        Coroutine offer;

        /// <summary>
        /// Every action or choice is offered (highlight on, taps count) only once the instructor has said everything:
        /// runs <paramref name="show"/> then, if the lesson is still being played. One offer at a time, a new one replaces it.
        /// </summary>
        protected void AfterTalk(Action show)
        {
            CancelOffer();
            offer = StartCoroutine(Offer(show));
        }

        protected void CancelOffer()
        {
            if (offer != null) StopCoroutine(offer);
            offer = null;
        }

        System.Collections.IEnumerator Offer(Action show)
        {
            yield return WaitForCoach(FinaleTalkMax);
            offer = null;
            if (Flow.Is(LessonPhase.Play)) show();
        }

        /// <summary>Speaks the results "remember" text after whatever the instructor is saying (re-renders replace it).</summary>
        protected void SayRemember(string text)
        {
            if (Coach != null) Coach.SayText(text, "results.remember");
            else Speech.Say(text);
        }

        protected Transform BuildPip(Func<Color, Material> mat = null)
        {
            Pip = PipBuilder.Build(null, mat);
            PipFace = Pip.GetComponent<PipMascot>();
            pipIdle = Pip.gameObject.AddComponent<PipIdle>();
            return Pip;
        }

        protected void PlacePip(Vector3 pos, float yaw, float scale)
        {
            if (Pip == null) return;
            Pip.gameObject.SetActive(true);
            Pip.GetComponent<PipOnCard>()?.Release();
            Pip.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            PipPlacedFrame = Time.frameCount;
            Pip.localScale = Vector3.one * scale;
            pipIdle.Rebase();
        }

        /// <summary>Title screen: Pip stands on the title card (or <paramref name="beside"/> it, on the right), sized to the room above it (any screen shape); the camera frames his world spot.</summary>
        protected void PipOnTitle(bool beside = false)
        {
            if (Pip == null) return;
            PipOnCard.Attach(Pip, Cam, PipOnCard.TitleReach, beside);
        }

        protected void ShowPip(bool on) { if (Pip != null) Pip.gameObject.SetActive(on); }
        protected float PipBaseY => pipIdle != null ? pipIdle.baseY : 0f;

        // ───────────── results ─────────────

        /// <summary>Stores stars in the active profile (min 1, best kept, 3 unlocks) and lets Pip react.</summary>
        protected StarAward AwardStars(int stars)
        {
            var a = Stars.Award(LessonId, stars);
            if (stars >= 2) foreach (var k in FindObjectsByType<KidLife>()) k.Express(KidLife.Face.Happy, 5f);   // the kid and coach grin
            if (PipFace != null)
            {
                // Pip stands on the results card whatever the stars (his own overlay camera sizes him to fit the screen):
                // 3 stars celebrate, 2 cheer, 1 is sad
                PipOnCard.Attach(Pip, Cam);
                if (a.stars >= 3) PipFace.Celebrate();
                else if (a.stars >= 2) PipFace.Cheer();
                else PipFace.Sad();
            }
            return a;
        }

        /// <summary>Scene of the lesson after this one, or null when it is not built yet (no Next Lesson button).</summary>
        protected string NextScene => LessonCatalog.NextScene(LessonId);

        public void ExitToMap() => Leave(SceneFlow.Map);

        /// <summary>Results card: straight on to the next lesson (any finished run opens it).</summary>
        public void GoToNextLesson() => Leave(NextScene ?? SceneFlow.Map);

        void Leave(string scene)
        {
            if (Flow.Phase == LessonPhase.Exit) return;
            Coach?.StopTalking();
            if (Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale)) Log.Info("lesson." + LessonId, "left during " + Flow.Phase);
            Flow.Go(LessonPhase.Exit);
            SceneFlow.Go(scene);
        }

        protected void ShowCorner(bool on) { if (corner != null) corner.gameObject.SetActive(on); }

        // ───────────── camera ─────────────

        /// <summary>Vertical FOV that keeps a fixed horizontal FOV on any screen shape.</summary>
        public static float VerticalFov(float horizontalFov, float aspect) =>
            2f * Mathf.Atan(Mathf.Tan(horizontalFov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.3f, aspect)) * Mathf.Rad2Deg;

        /// <summary>Sets the camera for this frame; called by <see cref="LessonCamera"/> in LateUpdate, after every character has moved and solved.</summary>
        protected virtual void UpdateCamera(float dt) { }

        internal void TickCamera() { if (Cam != null) UpdateCamera(Mathf.Min(GameClock.DeltaTime, 0.05f)); }

        /// <summary>The next <see cref="MoveCamera"/> jumps straight to its pose (a cut, e.g. behind a title card).</summary>
        protected void CutCamera() => cutNext = true;

        /// <summary>
        /// Moves the camera toward a pose on a critically damped spring (position, rotation and FOV keep their speed,
        /// so a new target never starts or stops the camera at full speed); <paramref name="sharpness"/> ≈ 1/seconds.
        /// Snaps on the first call, on <see cref="CutCamera"/>, and right after a phase change that would fly further
        /// than <see cref="CutDistance"/>.
        /// </summary>
        protected void MoveCamera(Vector3 pos, Quaternion rot, float sharpness, float dt)
        {
            bool cut = !camInit || cutNext || (Time.frameCount - phaseFrame <= 2 && Vector3.Distance(camPos, pos) > CutDistance);
            if (cut)
            {
                if (camInit) CameraCutFrame = Time.frameCount;
                camPos = goalPos = pos; camRot = goalRot = rot; camInit = true; cutNext = false;
                camVel = goalVel = Vector3.zero; camAngVel = goalAngVel = 0f;
            }
            else
            {
                // a single spring still kicks at full acceleration when the target jumps (phase change, new shot);
                // two in a row start from zero acceleration and settle in about the same time
                float tau = 0.65f / Mathf.Max(0.1f, sharpness);
                goalPos = Vector3.SmoothDamp(goalPos, pos, ref goalVel, tau, Mathf.Infinity, dt);
                camPos = Vector3.SmoothDamp(camPos, goalPos, ref camVel, tau, Mathf.Infinity, dt);
                goalRot = SpringRot(goalRot, rot, ref goalAngVel, tau, dt);
                camRot = SpringRot(camRot, goalRot, ref camAngVel, tau, dt);
            }
            Cam.transform.SetPositionAndRotation(camPos, camRot);
        }

        static Quaternion SpringRot(Quaternion from, Quaternion to, ref float angVel, float tau, float dt)
        {
            float ang = Quaternion.Angle(from, to);
            if (ang <= 1e-3f) { angVel = 0f; return to; }
            float a = Mathf.SmoothDamp(ang, 0f, ref angVel, tau, Mathf.Infinity, dt);
            return Quaternion.Slerp(to, from, Mathf.Clamp01(a / ang));
        }

        protected void EaseFov(float fov, float dt)
        {
            if (!fovInit || Time.frameCount == CameraCutFrame) { Cam.fieldOfView = fovGoal = fov; fovVel = fovGoalVel = 0f; fovInit = true; return; }
            fovGoal = Mathf.SmoothDamp(fovGoal, fov, ref fovGoalVel, 0.18f, Mathf.Infinity, dt);
            Cam.fieldOfView = Mathf.SmoothDamp(Cam.fieldOfView, fovGoal, ref fovVel, 0.18f, Mathf.Infinity, dt);
        }

        /// <summary>Stage shot: looks at a character (facing yaw) from in front, framed above the UI card.</summary>
        protected void StageShot(Vector3 basePos, float yaw, float size, out Vector3 pos, out Quaternion rot)
        {
            // Pip celebrating on the results card is drawn by his own overlay camera far away: frame where he stood
            if (Pip != null && Pip.GetComponent<PipOnCard>() is PipOnCard card && card.TryGetWorldStand(out var wp, out var wy, out var ws))
            { basePos = wp; yaw = wy; size = ws; }
            float k = size / 1.15f;
            Vector3 toCam = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pos = basePos + toCam * (6.2f * k) + Vector3.up * (1.6f * k);
            Vector3 look = basePos + toCam * (0.2f * k) + Vector3.down * (0.7f * k);
            rot = Quaternion.LookRotation(look - pos);
        }

        /// <summary>
        /// Stage shot that also keeps the kid in frame (results): Pip's spot shot when the kid is already in it, else the
        /// camera on the kid from the same side, pulled back up to <paramref name="maxPull"/> × the stage distance.
        /// </summary>
        protected void StageShot(Vector3 basePos, float yaw, float size, Transform kid, float vfov, float maxPull, out Vector3 pos, out Quaternion rot)
        {
            StageShot(basePos, yaw, size, out pos, out rot);
            if (kid == null || !kid.gameObject.activeInHierarchy) return;
            if (LessonFraming.KidVisible(pos, rot, vfov, Cam.aspect, kid, LessonFraming.SafeRect)) return;
            float d0 = Mathf.Max(3f, 6.2f * size / 1.15f);
            LessonFraming.FrameKid(kid, pos - kid.position, d0 * 0.6f, d0 * maxPull, vfov, Cam.aspect, out pos, out rot);
        }
    }
}
