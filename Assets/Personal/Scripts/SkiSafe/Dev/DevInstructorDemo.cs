using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Dev-only driver for the "Dev Instructor" scene (built by InstructorDevSceneBuilder): spawns the instructor
    /// and a placeholder Pip at named spots, makes coloured targets at "Target 1..4", and shows buttons to try
    /// cue/point, talk, Pip reactions, a freeze-and-choose round, stars and the parent gate + settings.
    /// Not used by any lesson.
    /// </summary>
    public class DevInstructorDemo : MonoBehaviour
    {
        const string Area = "dev";

        public GameObject instructorPrefab;
        public Sprite iconHelmet, iconWoolHat, iconSunglasses, iconScarf;
        public bool autoCue = true;
        public float autoCueSeconds = 3.5f;

        Instructor instructor;
        PipMascot pip;
        readonly List<Transform> targets = new List<Transform>();
        int cueIndex = -1;
        float nextCue;
        StarTally tally = new StarTally();
        StarsDisplay starsView;
        GameObject starsPanel;

        void Start()
        {
            if (ProfileStore.Default.Active == null)
                Log.Info(Area, "no profile: settings show 'no player'; stars are not stored");
            else Loc.Current = ProfileStore.Default.Active.Lang;

            var spot = GameObject.Find("Instructor Spot");
            if (instructorPrefab != null && spot != null)
            {
                instructor = Instructor.Spawn(instructorPrefab, spot.transform);
                instructor.ShowSkiGear(false);
                var armIK = instructor.GetComponentInChildren<InstructorArmIK>();
                if (armIK != null) armIK.Diagnostics = true;   // dev scene: log arm poses for tuning
                instructor.Say("instructor.hello");
            }
            else Log.Error(Area, "missing instructor prefab or 'Instructor Spot'");

            var pipSpot = GameObject.Find("Pip Spot");
            if (pipSpot != null) pip = BuildPlaceholderPip(pipSpot.transform).gameObject.AddComponent<PipMascot>();

            Color[] cols = { UiKit.Red, UiKit.Green, UiKit.Sky, UiKit.Gold };
            for (int i = 1; i <= 4; i++)
            {
                var s = GameObject.Find("Target " + i);
                if (s == null) continue;
                var t = Prim(PrimitiveType.Cube, "Target Box " + i, s.transform, Vector3.zero, Vector3.one * 0.45f, cols[i - 1]);
                targets.Add(t);
            }
            FreezeAndChoose.Picked += OnPicked;
            BuildButtons();
            nextCue = Time.unscaledTime + 4f;
        }

        void OnDestroy() => FreezeAndChoose.Picked -= OnPicked;

        void Update()
        {
            if (!autoCue || instructor == null || targets.Count == 0 || FreezeAndChoose.Active != null) return;
            if (Time.unscaledTime < nextCue) return;
            nextCue = Time.unscaledTime + autoCueSeconds;
            CueNext();
        }

        void CueNext()
        {
            if (instructor == null || targets.Count == 0) return;
            cueIndex = (cueIndex + 1) % targets.Count;
            instructor.Cue(targets[cueIndex], "instructor.look");
        }

        void OnPicked(ChoiceOption o, ChoiceResult r)
        {
            if (pip == null) return;
            if (r == ChoiceResult.Right) pip.Cheer(); else pip.Sad();
        }

        void Freeze()
        {
            autoCue = false;
            if (instructor != null) instructor.ClearCue();
            var right = new ChoiceOption("helmet", iconHelmet, "gear.helmet.name");
            var wrong = new List<ChoiceOption>
            {
                new ChoiceOption("wool_hat", iconWoolHat, "gear.wool_hat.name", "gear.wool_hat.why"),
                new ChoiceOption("sunglasses", iconSunglasses, "gear.sunglasses.name", "gear.sunglasses.why"),
                new ChoiceOption("scarf", iconScarf, "gear.scarf.name", "gear.scarf.why"),
            };
            var round = new ChoiceRound(right, wrong, ActiveProfile.Tier);
            var hl = targets.Count > 0 ? new[] { targets[0] } : null;
            FreezeAndChoose.Show(round, "freeze.demo.question", hl, r =>
            {
                tally.Record(r);
                Log.Info(Area, "tally " + tally);
                if (instructor != null) instructor.Say("instructor.good");
            });
        }

        void ShowStars()
        {
            int stars = tally.Stars;
            var a = Stars.Award("dev_test", stars);
            if (starsPanel == null)
            {
                var c = UiKit.Canvas("[Dev Stars]", 35);
                starsPanel = c.gameObject;
                var box = UiKit.Box(c.transform, "Stars Box", new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(700, 240));
                UiKit.Image(box, UiKit.Card);
                var inner = UiKit.Rect(box, "Inner", Vector2.zero, Vector2.one, new Vector2(30, 20), new Vector2(-30, -20));
                starsView = StarsDisplay.Create(inner);
                UiKit.Button(UiKit.Fill(box, "Tap To Close"), new Color(1, 1, 1, 0), null, 0, () => starsPanel.SetActive(false));
            }
            starsPanel.SetActive(true);
            starsView.Show(a.stars);
            if (a.unlocked != null && instructor != null) instructor.Say("stars.unlocked");
            tally.Reset();
        }

        void ToggleTier()
        {
            var p = ProfileStore.Default.Active;
            if (p == null) { Log.Warn(Area, "no profile to change tier"); return; }
            AgeTierRules.Apply(p, p.tier == AgeTier.Little ? AgeTier.Big : AgeTier.Little);
            ProfileStore.Default.Save();
            Log.Info(Area, "tier " + p.tier);
        }

        void BuildButtons()
        {
            var c = UiKit.Canvas("[Dev Buttons]", 20);
            var col = UiKit.Rect(c.transform, "Column", new Vector2(0, 0.35f), new Vector2(0.34f, 1));
            UiKit.Column(col, 8, 16);
            void B(string label, System.Action a) => UiKit.Button(UiKit.Row(col, label, 68), new Color(0.1f, 0.2f, 0.4f, 0.85f), label, 30, a);
            B("Cue next", () => { autoCue = false; CueNext(); });
            B("Auto cue on/off", () => { autoCue = !autoCue; if (!autoCue && instructor) instructor.ClearCue(); });
            B("Stop cue", () => { autoCue = false; if (instructor) instructor.ClearCue(); });
            B("Say hello", () => { if (instructor) instructor.Say("instructor.hello"); });
            B("Wave", () => { if (instructor && instructor.Gestures) { autoCue = false; instructor.ClearCue(); instructor.Gestures.Wave(); } });
            B("Reach out on/off", () =>
            {
                var g = instructor ? instructor.Gestures : null;
                if (g == null) return;
                autoCue = false; instructor.ClearCue();
                g.ReachOut(g.Current != InstructorGestures.Kind.ReachOut);
            });
            B("Look: camera/Pip", () =>
            {
                if (!instructor) return;
                instructor.LookTarget = instructor.LookTarget == null && pip ? pip.transform : null;
            });
            B("Explain", () => { if (instructor) instructor.Explain("gear.scarf.why", () => instructor.Say("instructor.try_again")); });
            B("Pip cheer", () => { if (pip) pip.Cheer(); });
            B("Pip sad", () => { if (pip) pip.Sad(); });
            B("Freeze & choose", Freeze);
            B("Stars", ShowStars);
            B("Tier Little/Big", ToggleTier);
            B("Settings (gate)", SettingsPanel.OpenWithGate);
        }

        // stand-in for Pip (the real one is built in SlopeSmartGame): body, head, beak and named flippers
        static Transform BuildPlaceholderPip(Transform spot)
        {
            var root = new GameObject("Pip").transform;
            root.SetPositionAndRotation(spot.position, spot.rotation);
            root.localScale = Vector3.one * 0.55f;
            Color ink = new Color(0.1f, 0.13f, 0.28f);
            Prim(PrimitiveType.Sphere, "Body", root, new Vector3(0, 0.78f, 0), new Vector3(1f, 1.3f, 0.85f), ink);
            Prim(PrimitiveType.Sphere, "Belly", root, new Vector3(0, 0.74f, 0.2f), new Vector3(0.78f, 1.05f, 0.5f), Color.white);
            Prim(PrimitiveType.Sphere, "Head", root, new Vector3(0, 1.62f, 0.02f), new Vector3(0.82f, 0.74f, 0.76f), ink);
            Prim(PrimitiveType.Sphere, "Beak", root, new Vector3(0, 1.55f, 0.43f), new Vector3(0.2f, 0.11f, 0.2f), new Color(1f, 0.6f, 0.15f));
            foreach (var side in new[] { -1, 1 })
            {
                var f = new GameObject(side < 0 ? "FlipperL" : "FlipperR").transform;
                f.SetParent(root, false);
                f.localPosition = new Vector3(0.5f * side, 1.1f, 0);
                f.localRotation = Quaternion.Euler(0, 0, 18f * side);
                Prim(PrimitiveType.Sphere, "Wing", f, new Vector3(0.07f * side, -0.3f, 0), new Vector3(0.16f, 0.7f, 0.34f), ink);
            }
            return root;
        }

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh != null ? sh : Shader.Find("Standard")) { color = color };
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }
    }
}
