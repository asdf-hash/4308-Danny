using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// First scene, the main menu: the mountain picture, the game's logo, Play / Settings / About, the player chip,
    /// Grown-ups, the grown-ups' account (cloud save), and Pip waving in the corner. Play is the browser gesture that unlocks speech (iOS) and asks for the
    /// tilt permission (<see cref="MotionPermission"/>); with no player yet it opens the picker first.
    /// Adding a player goes through the parent gate, so a grown-up creates the parent PIN on first use.
    /// </summary>
    public class BootScreen : MonoBehaviour
    {
        const string Area = "boot";
        const string Logo = "SkiSafe/Menu/logo";
        static bool openPlayers;

        /// <summary>Back here with the player picker open (the map's "Switch player").</summary>
        public static void SwitchPlayer() { openPlayers = true; SceneFlow.ToBoot(); }

        Canvas canvas;
        RectTransform logo, play, settings, about, chip, account;
        BootPanels panels;
        Transform pip;
        Camera cam;
        bool starting;
        float pollAt;
        Vector2Int laidOut;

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
            pip.gameObject.AddComponent<PipGreeter>();   // waves hello
            BootBackdrop.Build(cam);
            panels = new BootPanels(PlayPressed);
            Build();
            if (openPlayers) { openPlayers = false; panels.Show(BootPanels.Card.Players); }
            Loc.Changed += OnLangChanged;
            ProfileStore.Default.Changed += OnProfilesChanged;
        }

        void OnDestroy()
        {
            Loc.Changed -= OnLangChanged;
            if (ProfileStore.HasDefault) ProfileStore.Default.Changed -= OnProfilesChanged;
        }

        void OnLangChanged(Lang l)
        {
            // texts are set at build time: rebuild the screen in the new language
            Destroy(canvas.gameObject);
            Build();
            panels.Refresh();
        }

        void OnProfilesChanged()
        {
            BuildChip();
            if (panels.Open == BootPanels.Card.Players) panels.Refresh();
        }

        void Build()
        {
            canvas = UiKit.Canvas("Boot UI", 10);
            var safe = UiKit.SafeRoot(canvas.transform);

            logo = UiKit.Box(safe, "Logo", Vector2.up, Vector2.zero, Vector2.one);
            var picture = Resources.Load<Sprite>(Logo);   // the English logo, in every language
            if (picture != null) UiKit.Image(logo, Color.white, picture);
            else TextLogo(logo);   // only if the art file is missing

            play = UiKit.Box(safe, "Play", Vector2.up, Vector2.zero, Vector2.one);
            UiKit.Button(play, UiKit.Green, Loc.Get("menu.play"), 68, PlayPressed, UiIcon.Play);
            settings = UiKit.Box(safe, "Settings", Vector2.up, Vector2.zero, Vector2.one);
            UiKit.Button(settings, UiKit.Neutral, Loc.Get("menu.settings"), 46, () => panels.Show(BootPanels.Card.Settings), UiIcon.Gear);
            about = UiKit.Box(safe, "About", Vector2.up, Vector2.zero, Vector2.one);
            UiKit.Button(about, UiKit.Neutral, Loc.Get("menu.about"), 46, () => panels.Show(BootPanels.Card.About), UiIcon.Info);

            chip = UiKit.Box(safe, "Player", Vector2.one, new Vector2(-110, -100), new Vector2(130, 130));
            BuildChip();

            var grown = UiKit.Box(safe, "GrownUps", new Vector2(1, 0), new Vector2(-170, 80), new Vector2(300, 104));
            UiKit.Button(grown, UiKit.Neutral, Loc.Get("ui.grownups"), 34, SettingsPanel.OpenWithGate, UiIcon.Lock);
            // grown-ups' account (cloud save), above it; only where accounts exist
            account = UiKit.Box(safe, "Account", new Vector2(1, 0), new Vector2(-170, 200), new Vector2(300, 104));
            UiKit.Button(account, UiTheme.Purple, Loc.Get("menu.account"), 34, OpenAccount, UiIcon.Save);
            account.gameObject.SetActive(ParentLock.CloudAvailable);
            laidOut = default;
            Layout();
        }

        /// <summary>Behind the parent gate (which on first use offers "PIN" or "account"), then the account card.</summary>
        static void OpenAccount() => ParentGate.Ask(() => CloudPanel.Open());

        static void TextLogo(RectTransform rt)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            UiGloss.Apply(img, UiGlossKind.Button, UiKit.Blue);
            var t = UiKit.Text(rt, Loc.Get("boot.title"), 96, Color.white);
            t.rectTransform.offsetMin = new Vector2(36, 28);
            t.rectTransform.offsetMax = new Vector2(-36, -20);
            UiText.Style(t, UiTextStyle.Title);
        }

        void BuildChip()
        {
            if (chip == null) return;
            var box = chip;
            for (int i = box.childCount - 1; i >= 0; i--) Destroy(box.GetChild(i).gameObject);
            var holder = UiKit.Fill(box, "Chip");
            var active = ProfileStore.Default.Active;
            if (active != null) AvatarBadge.Create(holder, active.avatar, 130, () => panels.Show(BootPanels.Card.Players), out _);
            else UiKit.IconButton(holder, UiKit.Neutral, UiIcon.Player, () => panels.Show(BootPanels.Card.Players));
        }

        /// <summary>Wide screens: a column on the left, the mountain to its right. Tall screens: centred, logo on top.</summary>
        void Layout()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == laidOut) return;
            laidOut = size;
            if (UiScreenScaler.Portrait)
            {
                Place(logo, new Vector2(0.5f, 1), 0, -400, 760, 464);
                var centre = new Vector2(0.5f, 0.5f);
                Place(play, centre, 0, -50, 540, 156);
                Place(settings, centre, 0, -218, 460, 116);
                Place(about, centre, 0, -352, 460, 116);
            }
            else
            {
                Place(logo, Vector2.up, 340, -200, 560, 342);
                Place(play, Vector2.up, 340, -460, 420, 138);
                Place(settings, Vector2.up, 340, -604, 370, 104);
                Place(about, Vector2.up, 340, -724, 370, 104);
            }
            var backdrop = GameObject.Find("Boot Backdrop/Picture");
            if (backdrop != null) BootBackdrop.Focus((RectTransform)backdrop.transform);
            PlacePip();
        }

        static void Place(RectTransform rt, Vector2 anchor, float x, float y, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
        }

        void PlayPressed()
        {
            if (starting) return;
            if (ActiveProfile.Get == null) { panels.Show(BootPanels.Card.Players); return; }
            starting = true;
            Log.Info(Area, "start: " + ActiveProfile.Get.avatar + " tier " + ActiveProfile.Tier + " lang " + LangInfo.Code(Loc.Current));
            panels.Show(BootPanels.Card.None);
            pip.GetComponent<PipMascot>()?.Cheer();
            StartCoroutine(Leave());
        }

        IEnumerator Leave()
        {
            yield return new WaitForSecondsRealtime(0.6f);   // let Pip cheer
            SceneFlow.Go(SceneFlow.Map);
        }

        void Update()
        {
            if (Time.unscaledTime >= pollAt)
            {
                pollAt = Time.unscaledTime + 0.5f;
                MotionPermission.Poll();
                if (account != null) account.gameObject.SetActive(ParentLock.CloudAvailable);   // the backend may turn out to be missing
            }
            Layout();
        }

        /// <summary>Pip stands on the snow in the bottom-left corner, sized to the screen's height.</summary>
        void PlacePip()
        {
            if (cam == null || pip == null) return;
            bool tall = UiScreenScaler.Portrait;
            const float depth = 16f;
            // a long lens: at 60 degrees a mascot in the corner is stretched and seen from the side
            cam.fieldOfView = 20f;
            var feet = cam.ViewportToWorldPoint(new Vector3(tall ? 0.17f : 0.12f, tall ? 0.025f : 0.035f, depth));
            float viewHeight = 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            pip.SetPositionAndRotation(feet, PipFaceCamera.Facing(feet, cam, pip.rotation));
            pip.localScale = Vector3.one * (viewHeight * (tall ? 0.17f : 0.24f) / PipBuilder.ModelHeight);
            pip.GetComponent<PipIdle>().Rebase();
        }
    }
}
