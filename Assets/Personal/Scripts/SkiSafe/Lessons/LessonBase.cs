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
        Vector3 camPos;
        Quaternion camRot;
        bool camInit;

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
            Flow.Changed += (from, to) => OnPhaseChanged(from, to);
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
            else { Speech.SayKey(key); done?.Invoke(); }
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
            Pip.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            Pip.localScale = Vector3.one * scale;
            pipIdle.Rebase();
        }

        protected void ShowPip(bool on) { if (Pip != null) Pip.gameObject.SetActive(on); }
        protected float PipBaseY => pipIdle != null ? pipIdle.baseY : 0f;

        // ───────────── results ─────────────

        /// <summary>Stores stars in the active profile (min 1, best kept, 3 unlocks) and lets Pip react.</summary>
        protected StarAward AwardStars(int stars)
        {
            var a = Stars.Award(LessonId, stars);
            if (PipFace != null) { if (a.stars >= 2) PipFace.Cheer(); else PipFace.Sad(); }
            return a;
        }

        public void ExitToMap()
        {
            if (Flow.Phase == LessonPhase.Exit) return;
            Coach?.StopTalking();
            if (Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale)) Log.Info("lesson." + LessonId, "left during " + Flow.Phase);
            Flow.Go(LessonPhase.Exit);
            SceneFlow.ToMap();
        }

        protected void ShowCorner(bool on) { if (corner != null) corner.gameObject.SetActive(on); }

        // ───────────── camera ─────────────

        /// <summary>Vertical FOV that keeps a fixed horizontal FOV on any screen shape.</summary>
        public static float VerticalFov(float horizontalFov, float aspect) =>
            2f * Mathf.Atan(Mathf.Tan(horizontalFov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.3f, aspect)) * Mathf.Rad2Deg;

        /// <summary>Eases the camera toward a pose (snaps on the first call).</summary>
        protected void MoveCamera(Vector3 pos, Quaternion rot, float sharpness, float dt)
        {
            if (!camInit) { camPos = pos; camRot = rot; camInit = true; }
            else
            {
                float k = 1f - Mathf.Exp(-sharpness * dt);
                camPos = Vector3.Lerp(camPos, pos, k);
                camRot = Quaternion.Slerp(camRot, rot, k);
            }
            Cam.transform.SetPositionAndRotation(camPos, camRot);
        }

        protected void EaseFov(float fov, float dt) => Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, fov, dt * 3f);

        /// <summary>Stage shot: looks at a character (facing yaw) from in front, framed above the UI card.</summary>
        protected void StageShot(Vector3 basePos, float yaw, float size, out Vector3 pos, out Quaternion rot)
        {
            float k = size / 1.15f;
            Vector3 toCam = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pos = basePos + toCam * (6.2f * k) + Vector3.up * (1.6f * k);
            Vector3 look = basePos + toCam * (0.2f * k) + Vector3.down * (0.7f * k);
            rot = Quaternion.LookRotation(look - pos);
        }
    }
}
