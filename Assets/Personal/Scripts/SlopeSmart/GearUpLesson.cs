using System.Collections.Generic;
using SkiSafe;
using UnityEngine;

namespace SlopeSmart
{
    /// <summary>
    /// Lesson 1, Gear Up, in the lodge hall (scene built by GearUpSceneBuilder). Drag gear cards from the racks onto
    /// the glowing body targets of the skier. Tier-aware: Big = all items at once with every red herring;
    /// Little = one pair at a time (one good, one bad), the instructor asks, explains and points.
    /// The instructor (skier_2, adult size) stands near the racks; Pip is only on the title and results.
    /// This file: setup, title/results, camera. Dressing logic: GearUpLesson.Dressing.cs.
    /// </summary>
    [DefaultExecutionOrder(SkiSafe.ExecOrder.Lesson)]
    public partial class GearUpLesson : LessonBase
    {
        public override string LessonId => GearUpRules.Lesson;

        [Header("Characters")]
        public GameObject skierPrefab;        // skier_1 (the kid being dressed)
        public GameObject instructorPrefab;   // skier_2 (scaled to adult by Instructor.AdultScale)
        public Material baseMaterial;         // lit material copied for flat colours
        public Material sparkleMaterial;
        public GameObject helmetModel, neckWarmerModel;
        public GameObject gogglesModel, skisModel;
        public Texture2D gogglesPaint, skisPaint;
        public Texture2D helmetShading, neckWarmerShading;

        [Header("Gear icons (Assets/Imported/Icons)")]
        public Sprite iconHelmet;
        public Sprite iconGoggles, iconGloves, iconSnowPants, iconBoots, iconJacket;
        public Sprite iconKnitMittens, iconScarf, iconSkiSocks, iconSunglasses, iconWoolHat;
        public Sprite iconHandWarmers, iconNeckWarmer, iconPoles, iconSkis, iconJeans;
        public Shader iconShadeShader;

        [Header("Sound")]
        public AudioClip popClip, wrongClip;

        [Header("Spots (from the scene builder)")]
        public Transform skierSpot;
        public Transform pipSpot;
        public Transform instructorSpot;
        public Transform dressCameraSpot;
        public Transform gearSlots;
        public float pipScale = 0.55f;
        public float skierScale = 1f;
        [Tooltip("Horizontal field of view of the dressing shot (vertical FOV adapts to the screen shape).")]
        public float dressHFov = 100f;

        const string GearBestKey = "SlopeSmart.GearBest";

        SlopeUI ui;
        WorldWardrobe world;
        SkierOutfit outfit;
        Transform dressSkier;
        AudioSource sfx;

        protected override void Awake()
        {
            base.Awake();
            GameClock.CapFrameRate(60);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if !UNITY_EDITOR && !UNITY_WEBGL
            // wide shot (skier + racks): landscape on phones and tablets
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
#endif
            Cam.nearClipPlane = 0.1f;
            CheckItemIds();
            AssignGearIcons();
            GearItems.PrepareShading(iconShadeShader);
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;

            skierPrefab = KidModels.Player(skierPrefab);          // the own characters, over what the scene was built with
            instructorPrefab = KidModels.Instructor(instructorPrefab);
            BuildPip(c => FlatMat(c, 0.3f));
            BuildDressSkier();
            SpawnInstructor(instructorPrefab, instructorSpot, skierScale);
            if (Coach != null) Coach.ShowSkiGear(false);   // indoors: no skis or poles
            BuildUi();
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

        /// <summary>Gear that sits on the skier (helmet, goggles, neck warmer, poles...) writes the character stencil too.</summary>
        static Material Inked(Material m)
        {
            var sh = ToonMaterials.Toon(true);
            if (sh != null && ToonMaterials.IsToon(m)) m.shader = sh;
            return m;
        }

        static void CheckItemIds()
        {
            foreach (var it in GearItems.All)
                if (GearUpRules.IndexOf(it.id) < 0 || GearUpRules.IsGood(it.id) != it.good)
                    Log.Error("lesson.gearup", "GearItems and GearUpRules disagree on " + it.id);
        }

        void AssignGearIcons()
        {
            var map = new Dictionary<string, Sprite>
            {
                { "helmet", iconHelmet }, { "goggles", iconGoggles }, { "ski_gloves", iconGloves }, { "snow_pants", iconSnowPants },
                { "ski_boots", iconBoots }, { "jacket", iconJacket }, { "knit_mittens", iconKnitMittens }, { "scarf", iconScarf },
                { "ski_socks", iconSkiSocks }, { "sunglasses", iconSunglasses }, { "wool_hat", iconWoolHat },
                { "hand_warmers", iconHandWarmers }, { "neck_warmer", iconNeckWarmer }, { "poles", iconPoles },
                { "skis", iconSkis }, { "jeans", iconJeans },
            };
            foreach (var it in GearItems.All) if (map.TryGetValue(it.id, out var s)) it.icon = s;
        }

        void BuildDressSkier()
        {
            GameObject go = skierPrefab != null ? Instantiate(skierPrefab) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Dress Skier";
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            go.transform.localScale = Vector3.one * skierScale;
            dressSkier = go.transform;
            if (skierSpot != null) dressSkier.SetPositionAndRotation(skierSpot.position, skierSpot.rotation);
            outfit = go.AddComponent<SkierOutfit>();
            outfit.SetNeckWarmerModel(neckWarmerModel, neckWarmerShading);
            outfit.SetGoggles(gogglesModel, gogglesPaint);
            outfit.SetSkis(skisModel, skisPaint);
            outfit.Setup(c => Inked(FlatMat(c, 0.35f)), sparkleMaterial, helmetModel, helmetShading);
            go.SetActive(false);
        }

        void BuildUi()
        {
            ui = new SlopeUI(new SteeringInput())
            {
                OnStart = () => Flow.Go(LessonPhase.Play),
                OnGearDrop = HandleGearDrop,
                OnGearDone = HandleGearDone,
            };
            ui.Build();
            if (gearSlots == null) return;
            if (Cam.GetComponent<UnityEngine.EventSystems.PhysicsRaycaster>() == null)
                Cam.gameObject.AddComponent<UnityEngine.EventSystems.PhysicsRaycaster>();
            world = new WorldWardrobe(gearSlots, ui);
            if (!world.Valid) { world = null; return; }
            ui.OnDragState = (i, dragging) =>
            {
                world.SetDragging(i, dragging);
                if (!dragging) world.FlyBack(i, ui.LastDropScreen, Cam);   // changed their mind: flies home
                outfit.Highlight(dragging ? GearItems.All[i] : null);      // glow where it goes
                if (dragging) Coach?.ClearCue();
            };
            ui.DropTest = p => outfit.IsOverTarget(p, Cam);   // only a drop on the glowing target counts
            world.Hide();
        }

        // ───────────── phases ─────────────

        protected override void OnPhaseChanged(LessonPhase from, LessonPhase to)
        {
            switch (to)
            {
                case LessonPhase.Title: ShowTitle(); break;
                case LessonPhase.Play: StartDressing(); break;
                case LessonPhase.Results: ShowResults(); break;
            }
        }

        protected override void OnTierChanged()
        {
            // a grown-up changed the age group: start from the title so the rack matches the tier
            if (Flow.Is(LessonPhase.Play)) Flow.Go(LessonPhase.Title);
            else if (Flow.Is(LessonPhase.Title)) ShowTitle();
        }

        protected override void OnLanguageChanged()
        {
            ui.RefreshGearTexts();
            world?.RefreshLabels();
            switch (Flow.Phase)
            {
                case LessonPhase.Title: ShowTitle(); break;
                case LessonPhase.Results: RenderResults(); break;
                case LessonPhase.Play:
                    if (!Little) ui.SetDoneLabel(Loc.Get(doneArmed ? "gearup.finish_anyway" : "ui.done"));
                    // the line being spoken restarts in the new language
                    if (Coach != null && Coach.IsTalking) Coach.Restart();   // its callback is kept
                    break;
            }
        }

        void ShowTitle()
        {
            world?.Hide();
            dressSkier.gameObject.SetActive(false);
            Coach?.ClearCue();
            ShowCorner(true);
            PlacePipAtSpot();
            bool little = Tier == AgeTier.Little;
            ui.ShowTips(Loc.Get("gearup.title"),
                new[] { Loc.Get("gearup.tip.1"), Loc.Get("gearup.tip.2"), Loc.Get("gearup.tip.3") },
                Loc.Get(little ? "gearup.hint.little" : "gearup.hint"), false, false);
        }

        void PlacePipAtSpot()
        {
            if (pipSpot != null) PlacePip(pipSpot.position, pipSpot.eulerAngles.y, pipScale);
            else PlacePip(Vector3.zero, 180f, pipScale);
        }

        void ShowResults()
        {
            world?.Hide();
            Coach?.ClearCue();
            dressSkier.gameObject.SetActive(false);
            PlacePipAtSpot();
            bool little = Tier == AgeTier.Little;
            int stars, points = 0;
            bool newBest = false;
            if (little) stars = GearUpRules.LittleStars(pairsRightFirstTry);
            else
            {
                points = GearUpRules.BigPoints(WornGoodCount(), wrongTries, GearItems.GoodCount);
                stars = GearUpRules.BigStars(points, GearItems.GoodCount);
                int best = PlayerPrefs.GetInt(GearBestKey, 0);
                newBest = points > best;
                if (newBest) { PlayerPrefs.SetInt(GearBestKey, points); PlayerPrefs.Save(); }
            }
            AwardStars(stars);
            resultStars = stars; resultPoints = points; resultNewBest = newBest; resultLittle = little;
            RenderResults();
            Log.Info("lesson.gearup", "results: " + stars + " stars" + (little ? ", pairs right " + pairsRightFirstTry + "/" + GearUpRules.Pairs.Length : ", points " + points + ", wrong " + wrongTries));
        }

        int resultStars, resultPoints;
        bool resultNewBest, resultLittle;

        /// <summary>Results texts in the current language (also on a language change; stars are not awarded again).</summary>
        void RenderResults()
        {
            int stars = resultStars, points = resultPoints;
            bool little = resultLittle, newBest = resultNewBest;
            Color tc = stars == 3 ? new Color32(0x2f, 0xb8, 0x4f, 255) : stars == 2 ? new Color32(0x2f, 0x8f, 0xf0, 255) : new Color32(0xf0, 0x7a, 0x2a, 255);
            string remember = RememberText();
            ui.SetResultButtons(Loc.Get("ui.try_again"), () => Flow.Go(LessonPhase.Play), Loc.Get("ui.map"), ExitToMap,
                Loc.Get("ui.next_lesson"), NextScene != null ? GoToNextLesson : (System.Action)null);
            ui.ShowResults(stars, points, newBest, Loc.Get("gearup.result." + stars), tc, remember, !little);
            if (little || !ActiveProfile.TextOn) SayRemember(remember);
        }

        string RememberText()
        {
            var forgotSafety = new List<string>();
            var forgotWarm = new List<string>();
            var wrong = new List<string>();
            for (int i = 0; i < GearItems.All.Length; i++)
            {
                var it = GearItems.All[i];
                string n = Loc.Current == Lang.ZhHans ? it.Name : it.Name.ToLowerInvariant();
                // Little kids are never offered skis and poles, so they cannot have forgotten them
                bool offered = !resultLittle || System.Array.IndexOf(GearUpRules.LittleLeftOut, it.id) < 0;
                if (offered && it.good && !worn[i]) (it.safety ? forgotSafety : forgotWarm).Add(n);
                if (!it.good && tried[i]) wrong.Add(n);
            }
            string sep = Loc.Get("ui.list_sep");
            string r;
            if (forgotSafety.Count > 0) r = Loc.Format("gearup.remember.forgot_safety", string.Join(sep, forgotSafety));
            else if (forgotWarm.Count > 0) r = Loc.Format("gearup.remember.forgot_warm", string.Join(sep, forgotWarm));
            else if (wrong.Count > 0) r = Loc.Format("gearup.remember.leave_out", string.Join(sep, wrong));
            else r = Loc.Get("gearup.remember.all_good");
            if (forgotSafety.Count > 0 && forgotWarm.Count > 0) r += Loc.Format("gearup.remember.also_warm", string.Join(sep, forgotWarm));
            return r;
        }

        // ───────────── update / camera ─────────────

        void Update()
        {
            float dt = Mathf.Min(GameClock.DeltaTime, 0.05f);
            if (ui == null) return;
            if (Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale)) TickPairs();
            ui.Tick(dt);
            world?.Tick(dt, Cam);
        }

        void LateUpdate()
        {
            if (ui != null && (Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale))) AnimateDressSkier();
        }

        protected override void UpdateCamera(float dt)
        {
            if (ui == null) return;
            bool dressing = Flow.Is(LessonPhase.Play) || Flow.Is(LessonPhase.Finale);
            if (dressing && dressCameraSpot != null)
            {
                // fixed room view; widen the vertical FOV on narrow screens so skier and racks both fit
                Vector3 pos = dressCameraSpot.position;
                if (outfit.PushAmount > 0f)   // little push toward the part that just got gear
                    pos += (outfit.PushTarget - pos).normalized * 0.25f * outfit.PushAmount;
                MoveCamera(pos, dressCameraSpot.rotation, 4f, dt);
                EaseFov(Mathf.Clamp(VerticalFov(dressHFov, Cam.aspect), 35f, 100f), dt);
                return;
            }
            if (Pip == null || !Pip.gameObject.activeSelf) return;
            // stage shot: Pip faces the camera, framed above the tips/results card
            var basePos = new Vector3(Pip.position.x, PipBaseY, Pip.position.z);
            float fov = Screen.height >= Screen.width ? 62f : 48f;
            StageShot(basePos, Pip.eulerAngles.y, Pip.localScale.y, dressSkier, fov, 2.5f, out var p, out var r);
            MoveCamera(p, r, 4f, dt);
            EaseFov(fov, dt);
        }

#if UNITY_EDITOR
        // Editor safety net for a stale scene: fill empty references by path.
        void OnValidate()
        {
            Sprite S(string f) => UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Imported/Icons/" + f + ".png");
            if (iconHelmet == null) iconHelmet = S("helmet");
            if (iconWoolHat == null) iconWoolHat = S("toque");
            if (iconShadeShader == null) iconShadeShader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Personal/Shaders/UIShadeTint.shader");
        }
#endif
    }
}
