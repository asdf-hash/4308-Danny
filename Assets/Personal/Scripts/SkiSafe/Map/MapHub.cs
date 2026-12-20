using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// The level selector: the painted mountain (<see cref="MapArt"/>) with one round picture icon per lesson standing
    /// on the painted trail, bottom to top, the active player's stars above each and its name on a ribbon below.
    /// Lessons with a scene open (Pip pops out of the icon first); the rest are greyed with a lock, "soon".
    /// The game is played in landscape (<see cref="RotateCard"/> asks phones held upright to turn).
    /// </summary>
    public class MapHub : MonoBehaviour
    {
        const string Area = "map";

        Canvas canvas;
        Transform pip;
        Camera cam;
        Vector2Int builtFor;
        float pollAt;

        void Awake()
        {
            Application.targetFrameRate = 60;
            cam = Camera.main;
            var p = ActiveProfile.Get;
            if (p != null) Loc.Current = p.Lang;
            Log.Info(Area, "player " + (p != null ? p.avatar + " stars " + p.TotalStars() : "none") + ", tier " + ActiveProfile.Tier);
            pip = PipBuilder.Build(null);
            pip.gameObject.AddComponent<PipIdle>();
            pip.gameObject.AddComponent<PipGreeter>().firstDelay = 1.2f;
            Loc.Changed += Rebuild;
            SettingsPanel.Closed += Rebuild;
        }

        void OnDestroy()
        {
            Loc.Changed -= Rebuild;
            SettingsPanel.Closed -= Rebuild;
        }

        void Rebuild(Lang _) => Rebuild();

        void Rebuild()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            Build();
        }

        void Update()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size != builtFor) { builtFor = size; Rebuild(); }
            if (Time.unscaledTime >= pollAt) { pollAt = Time.unscaledTime + 0.5f; MotionPermission.Poll(); }
        }

        const float SpotSize = 150f;

        void Build()
        {
            canvas = UiKit.Canvas("Map UI", 10);
            var root = canvas.transform;
            if (backdrop == null)
            {
                backdrop = BootBackdrop.Build(cam, MapArt.Picture, "Map Backdrop");
                if (backdrop != null) backdrop.pivot = MapArt.Focus;
            }
            if (backdrop == null) UiKit.Image(UiKit.Rect(root, "Snow", Vector2.zero, new Vector2(1, 0.45f)), new Color(0.95f, 0.97f, 1f));

            var safe = UiKit.SafeRoot(root);
            var badge = Resources.Load<Sprite>(MapArt.TitleBadge);   // English art, in every language (like the menu logo)
            if (badge != null)
            {
                float h = 270f, w = h * badge.rect.width / badge.rect.height;
                var b = UiKit.Box(safe, "Title Badge", new Vector2(0, 1), new Vector2(20 + w / 2, -(16 + h / 2)), new Vector2(w, h));
                UiKit.Image(b, Color.white, badge).raycastTarget = false;
            }
            else
            {
                var titleHolder = UiKit.Box(safe, "Title", new Vector2(0, 1), new Vector2(330, -90), new Vector2(560, 0));
                UiKit.TitleTab(titleHolder, Loc.Get("map.title"), UiKit.Blue, 560, 120);
            }

            var spots = LessonCatalog.Spots;
            var profile = ActiveProfile.Get;
            Vector2 first = Vector2.zero;
            for (int i = 0; i < spots.Length; i++)
            {
                Vector2 a = SpotAnchor(i);
                if (i == 0) first = a;
                Spot(root, spots[i], i + 1, a, profile != null ? profile.GetStars(spots[i].id) : 0, LessonCatalog.IsOpen(i, profile));
            }

            // the player's avatar beside the first spot (Pip stands on its other side, in 3D)
            if (profile != null)
            {
                var holder = UiKit.Rect(root, "Player", first, first);
                holder.anchoredPosition = new Vector2(190, 40);
                holder.sizeDelta = new Vector2(120, 120);
                AvatarBadge.Create(holder, profile.avatar, 120, null, out _);
            }

            var back = UiKit.Box(safe, "Back", new Vector2(0, 0), new Vector2(110, 70), new Vector2(180, 90));
            UiKit.Button(back, UiKit.Blue, Loc.Get("ui.back"), 32, SceneFlow.ToBoot, UiIcon.Back);
            var sw = UiKit.Box(safe, "Switch", new Vector2(0, 0), new Vector2(380, 70), new Vector2(300, 90));
            UiKit.Button(sw, UiKit.Blue, Loc.Get("map.switch_player"), 32, BootScreen.SwitchPlayer, UiIcon.Players);
            var grown = UiKit.Box(safe, "GrownUps", new Vector2(1, 0), new Vector2(-160, 76), new Vector2(280, 100));
            UiKit.Button(grown, UiKit.Neutral, Loc.Get("ui.grownups"), 32, SettingsPanel.OpenWithGate, UiIcon.Gear);
            PlacePip(first);
            Log.Info(Area, "built " + Screen.width + "x" + Screen.height);
        }

        RectTransform backdrop;

        /// <summary>
        /// Spot i on the painted trail, as a screen fraction: the trail point where the cropped picture shows it, kept
        /// inside the screen with room for the stars above and the name below (very wide or tall screens crop the
        /// picture's ends, so the first and last spots may sit a little off the trail there).
        /// </summary>
        static Vector2 SpotAnchor(int i)
        {
            float aspect = Screen.height > 0 ? Screen.width / (float)Screen.height : 16f / 9f;
            Vector2 a = MapArt.ToScreen(MapArt.TrailPoint(i), aspect, MapArt.Focus);
            float unitsHigh = UiScreenScaler.Portrait ? 1080f / aspect : 1080f;   // canvas height in UI units
            float unitsWide = unitsHigh * aspect;
            float padY = 120f / unitsHigh, padX = 140f / unitsWide;
            return new Vector2(Mathf.Clamp(a.x, padX, 1f - padX), Mathf.Clamp(a.y, padY, 1f - padY));
        }

        /// <summary>
        /// A level spot: the lesson's round picture, number badge, stars above, name ribbon below. Not open = greyed + lock:
        /// "· Soon" when the lesson isn't built, no stars when it waits for the level before it.
        /// </summary>
        void Spot(Transform root, LessonCatalog.Spot s, int number, Vector2 anchor, int stars, bool open)
        {
            var rt = UiKit.Rect(root, "Spot " + s.id, anchor, anchor);
            rt.sizeDelta = new Vector2(SpotSize, SpotSize);
            var shadow = UiKit.Box(rt, "Shadow", new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(SpotSize + 10, SpotSize + 10));
            UiKit.Image(shadow, new Color(0, 0, 0, 0.25f), UiSprites.Circle);
            var icon = Resources.Load<Sprite>(MapArt.IconPrefix + s.id);
            var disc = UiKit.Image(rt, open ? Color.white : new Color(0.62f, 0.66f, 0.72f), icon != null ? icon : UiSprites.Disc(open ? UiKit.Green : UiKit.Neutral), true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = disc;
            b.interactable = open;
            var cb = b.colors;
            cb.disabledColor = Color.white;   // locked spots keep their own (greyed) look
            b.colors = cb;
            if (open) UiPress.Add(rt.gameObject);
            var badge = UiKit.Box(rt, "Number", new Vector2(0, 1), new Vector2(14, -14), new Vector2(56, 56));
            UiKit.Image(badge, Color.white, UiSprites.Disc(open ? UiTheme.Yellow : UiKit.Grey));
            var num = UiKit.Text(badge, number.ToString(), 32, open ? UiTheme.Ink : Color.white);
            num.rectTransform.offsetMin = new Vector2(4, 7);
            if (!open)
            {
                var lk = UiKit.Box(rt, "Lock", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));
                UiKit.Image(lk, Color.white, UiIcons.Get(UiIcon.Lock));
                lk.gameObject.AddComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(2, -3);
            }
            string scene = s.scene, id = s.id;
            if (open) b.onClick.AddListener(() => { if (opening) return; opening = true; Log.Info(Area, "open " + id); StartCoroutine(PopThenGo(rt, scene)); });

            // name on a ribbon across the bottom of the picture
            var ribbon = UiKit.Box(rt, "Name", new Vector2(0.5f, 0), new Vector2(0, -6), new Vector2(230, 54));
            var face = UiKit.Image(ribbon, Color.white, UiSprites.Button(open ? UiKit.Neutral : UiKit.Grey));
            face.type = UnityEngine.UI.Image.Type.Sliced;
            face.preserveAspect = false;
            var name = UiKit.Text(ribbon, s.Playable ? Loc.Get(s.NameKey) : Loc.Get(s.NameKey) + " · " + Loc.Get("map.soon"), 26, open ? UiTheme.Ink : Color.white);
            name.rectTransform.offsetMin = new Vector2(14, 8);
            name.rectTransform.offsetMax = new Vector2(-14, -4);

            // stars above the picture (a level still waiting for the one before it shows none)
            if (open)
            {
                var starRow = UiKit.Box(rt, "StarRow", new Vector2(0.5f, 1), new Vector2(0, 26), new Vector2(150, 46));
                StarsDisplay.Create(starRow).Show(stars, false);
            }
        }

        bool opening;

        /// <summary>
        /// Pip pops his head out from behind the tapped level icon along a 45° line: his whole body is tilted 45° clockwise
        /// on screen (counter-clockwise near the right edge) and he springs out along his own axis, the original pop-up
        /// spring. He is drawn under the UI, so the disc, badge and label stay in front. Then the lesson loads (1.2 s).
        /// </summary>
        System.Collections.IEnumerator PopThenGo(RectTransform spot, string scene)
        {
            const float depth = 7f, total = 1.2f;
            if (cam != null && pip != null)
            {
                var corners = new Vector3[4];
                spot.GetWorldCorners(corners);                           // overlay canvas: screen pixels
                float discH = corners[1].y - corners[0].y, cx = (corners[0].x + corners[2].x) * 0.5f, cy = (corners[0].y + corners[1].y) * 0.5f;
                float wpp = cam.orthographic ? 2f * cam.orthographicSize / Screen.height
                                             : 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                float pipH = discH * PipPop.HeightShare;
                var plan = PipPop.For(new Vector2(cx, cy), discH, pipH, Screen.safeArea);
                Vector3 at = cam.ScreenToWorldPoint(new Vector3(plan.feet.x, plan.feet.y, depth));
                var face = pip.GetComponent<PipFaceCamera>();
                if (face != null) face.roll = plan.roll;                  // the tilt (PipFaceCamera keeps facing the camera)
                pip.SetPositionAndRotation(at, PipFaceCamera.Facing(at, cam, pip.rotation) * Quaternion.Euler(0, 0, plan.roll));
                pip.localScale = Vector3.one * (pipH * wpp / PipBuilder.ModelHeight);
                pip.GetComponent<PipIdle>().Rebase();
                // the spring rises along his own (tilted) up axis, starting hidden behind the disc
                pip.GetComponent<PipMascot>().PopUp(0.4f, true);                         // arms out: surprise
                for (float t = 0; t < total; t += Time.unscaledDeltaTime) yield return null;
            }
            SceneFlow.Go(scene);
        }

        /// <summary>Pip stands on the trail just left of the first spot (opposite the avatar).</summary>
        void PlacePip(Vector2 spotAnchor)
        {
            if (cam == null || pip == null) return;
            float px = Mathf.Min(Screen.width, Screen.height) / 1080f;   // screen pixels per UI unit
            var sp = new Vector2(spotAnchor.x * Screen.width, spotAnchor.y * Screen.height) + new Vector2(-200f, -60f) * px;
            var w = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, 7f));
            pip.SetPositionAndRotation(w, PipFaceCamera.Facing(w, cam, pip.rotation));
            pip.localScale = Vector3.one * 0.4f;
            pip.GetComponent<PipIdle>().Rebase();
        }
    }
}
