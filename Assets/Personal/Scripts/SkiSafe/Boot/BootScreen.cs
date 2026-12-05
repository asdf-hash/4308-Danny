using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// First scene: who is skiing (avatar picker, no typing), language switch (English / Français / 中文),
    /// and the start button. The start tap is the browser gesture that unlocks speech (iOS) and asks for the
    /// tilt permission (<see cref="MotionPermission"/>); it speaks the welcome line, then opens the map.
    /// Adding a player goes through the parent gate, so a grown-up creates the parent PIN on first use.
    /// </summary>
    public class BootScreen : MonoBehaviour
    {
        const string Area = "boot";

        Canvas canvas;
        RectTransform grid;
        Button start;
        readonly List<(Lang lang, Image ring)> langRings = new List<(Lang, Image)>();
        readonly List<(string id, Image ring)> profileRings = new List<(string, Image)>();
        Transform pip;
        Camera cam;
        bool starting;
        float pollAt;

        void Awake()
        {
            Application.targetFrameRate = 60;
            cam = Camera.main;
            var store = ProfileStore.Default;
            if (store.Active != null) Loc.Current = store.Active.Lang;
            Speech.Warmup();
            MotionPermission.Arm();
            Log.Info(Area, "profiles " + store.Profiles.Count + ", active " + (store.Active != null ? store.Active.avatar.ToString() : "none") + ", speech " + Speech.BackendName);
            pip = PipBuilder.Build(null);
            pip.gameObject.AddComponent<PipIdle>();
            Build();
            Loc.Changed += OnLangChanged;
            ProfileStore.Default.Changed += RefreshProfiles;
        }

        void OnDestroy()
        {
            Loc.Changed -= OnLangChanged;
            if (ProfileStore.HasDefault) ProfileStore.Default.Changed -= RefreshProfiles;
        }

        void OnLangChanged(Lang l)
        {
            // texts are set at build time: rebuild the screen in the new language
            Destroy(canvas.gameObject);
            Build();
        }

        void Build()
        {
            canvas = UiKit.Canvas("Boot UI", 10);
            var card = UiKit.Box(canvas.transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 1040));
            UiKit.Fit(card);
            UiKit.Image(card, UiKit.Card);

            UiKit.Text(UiKit.Box(card, "Title", new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(940, 120)), Loc.Get("boot.title"), 80, UiKit.Blue);

            // language switch: each language in its own script, no flags
            langRings.Clear();
            for (int i = 0; i < LangInfo.All.Length; i++)
            {
                var l = LangInfo.All[i];
                var cell = UiKit.Box(card, "Lang " + LangInfo.Code(l), new Vector2(0.5f, 1), new Vector2(-310 + i * 310, -210), new Vector2(290, 96));
                UiKit.Button(cell, UiKit.Sky, LangInfo.NativeName(l), 44, () => ActiveProfile.SetLanguage(l));
                var ring = UiKit.Image(UiKit.Rect(cell, "Ring", Vector2.zero, new Vector2(1, 0), new Vector2(12, -12), new Vector2(-12, -2)), UiKit.Gold);
                ring.enabled = l == Loc.Current;
                langRings.Add((l, ring));
            }

            UiKit.Text(UiKit.Box(card, "Who", new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(900, 80)), Loc.Get("boot.who"), 52, UiKit.Blue);
            grid = UiKit.Box(card, "Players", new Vector2(0.5f, 1), new Vector2(0, -560), new Vector2(940, 400));

            var startRt = UiKit.Box(card, "Start", new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(620, 150));
            start = UiKit.Button(startRt, UiKit.Green, Loc.Get("boot.start"), 72, StartPressed);

            var grown = UiKit.Box(UiKit.SafeRoot(canvas.transform), "GrownUps", new Vector2(1, 0), new Vector2(-150, 70), new Vector2(260, 90));
            UiKit.Button(grown, UiKit.Grey, Loc.Get("ui.grownups"), 32, SettingsPanel.OpenWithGate);
            RefreshProfiles();
        }

        void RefreshProfiles()
        {
            if (grid == null) return;
            for (int i = grid.childCount - 1; i >= 0; i--) Destroy(grid.GetChild(i).gameObject);
            profileRings.Clear();
            var store = ProfileStore.Default;
            int n = store.Profiles.Count + (store.IsFull ? 0 : 1);
            const int perRow = 4;
            int k = 0;
            Vector2 Cell(int i)
            {
                int row = i / perRow, rowCount = Mathf.Min(perRow, n - row * perRow);
                return new Vector2((i % perRow - (rowCount - 1) * 0.5f) * 230f, row == 0 ? 95f : -115f);
            }
            foreach (var p in store.Profiles)
            {
                string id = p.id;
                var slot = UiKit.Box(grid, "Slot " + k, new Vector2(0.5f, 0.5f), Cell(k++), new Vector2(190, 190));
                AvatarBadge.Create(slot, p.avatar, 180, () => Pick(id), out var ring);
                profileRings.Add((id, ring));
            }
            if (!store.IsFull)
            {
                var slot = UiKit.Box(grid, "Add", new Vector2(0.5f, 0.5f), Cell(k), new Vector2(180, 180));
                UiKit.Button(slot, UiKit.Grey, "+", 110, AddPlayer);
                if (store.Profiles.Count == 0)
                    UiKit.Text(UiKit.Box(grid, "FirstTime", new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(900, 90)), Loc.Get("boot.first_time"), 36, UiKit.Blue);
            }
            UpdateRings();
        }

        void UpdateRings()
        {
            var active = ProfileStore.Default.Active;
            foreach (var (id, ring) in profileRings) ring.enabled = active != null && active.id == id;
            foreach (var (l, ring) in langRings) ring.enabled = l == Loc.Current;
            start.interactable = active != null && !starting;
        }

        void Pick(string id)
        {
            var store = ProfileStore.Default;
            store.SetActive(id);
            var p = store.Active;
            if (p != null && p.Lang != Loc.Current) Loc.Current = p.Lang;   // rebuilds the screen
            UpdateRings();
        }

        void AddPlayer()
        {
            ParentGate.Ask(() => AvatarCreator.Open(p =>
            {
                if (p != null && p.Lang != Loc.Current) Loc.Current = p.Lang;
                RefreshProfiles();
            }));
        }

        void StartPressed()
        {
            if (starting || ActiveProfile.Get == null) return;
            starting = true;
            UpdateRings();
            Log.Info(Area, "start: " + ActiveProfile.Get.avatar + " tier " + ActiveProfile.Tier + " lang " + LangInfo.Code(Loc.Current));
            pip.GetComponent<PipMascot>()?.Cheer();
            StartCoroutine(Welcome());
        }

        IEnumerator Welcome()
        {
            bool voiced = Speech.SayKey("boot.welcome");
            float t = 0;
            // let the welcome line play (speech starts a moment late), but never hold the kid for long
            while (t < 4f && (t < 0.6f || (voiced && Speech.IsSpeaking))) { t += Time.unscaledDeltaTime; yield return null; }
            SceneFlow.Go(SceneFlow.Map);
        }

        void Update()
        {
            if (Time.unscaledTime >= pollAt) { pollAt = Time.unscaledTime + 0.5f; MotionPermission.Poll(); }
            PlacePip();
        }

        /// <summary>Pip stands in the bottom-left corner of the view, whatever the screen shape.</summary>
        void PlacePip()
        {
            if (cam == null || pip == null) return;
            var w = cam.ScreenToWorldPoint(new Vector3(Screen.width * 0.13f, Screen.height * 0.06f, 7f));
            if ((w - pipAt).sqrMagnitude < 0.0001f) return;   // only when the screen shape changed
            pipAt = w;
            Vector3 face = -cam.transform.forward;
            face.y = 0;
            pip.SetPositionAndRotation(w, Quaternion.LookRotation(face.sqrMagnitude > 0.001f ? face : Vector3.back));
            pip.localScale = Vector3.one * 0.7f;
            pip.GetComponent<PipIdle>().Rebase();
        }

        Vector3 pipAt = new Vector3(9999, 0, 0);
    }
}
