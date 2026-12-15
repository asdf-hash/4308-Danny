using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Map hub stub (milestone 1c): lesson spots on a path with the active player's stars per spot; only
    /// lessons with a scene (Gear Up) can be opened, the rest show as "soon". The player's avatar and Pip stand
    /// by the first spot. Placeholder look (no map art yet): sky background, snow band, coloured discs.
    /// Portrait = path goes down the screen, landscape = across.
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

        void Build()
        {
            bool portrait = Screen.height >= Screen.width;
            canvas = UiKit.Canvas("Map UI", 10);
            var root = canvas.transform;
            UiKit.Image(UiKit.Rect(root, "Snow", Vector2.zero, new Vector2(1, 0.45f)), new Color(0.95f, 0.97f, 1f));

            var titleHolder = UiKit.Box(UiKit.SafeRoot(root), "Title", new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(700, 0));
            UiKit.TitleTab(titleHolder, Loc.Get("map.title"), UiKit.Blue, 700, 130);

            var spots = LessonCatalog.Spots;
            var profile = ActiveProfile.Get;
            Vector2 first = Vector2.zero;
            for (int i = 0; i < spots.Length; i++)
            {
                float f = spots.Length == 1 ? 0.5f : i / (float)(spots.Length - 1);
                Vector2 a = portrait
                    ? new Vector2(i % 2 == 0 ? 0.32f : 0.68f, Mathf.Lerp(0.78f, 0.2f, f))
                    : new Vector2(Mathf.Lerp(0.12f, 0.88f, f), i % 2 == 0 ? 0.6f : 0.4f);
                if (i == 0) first = a;
                if (i > 0) PathDots(root, Prev(spots.Length, i, portrait), a);
            }
            // spots after all path dots, so no dot is drawn over a spot
            for (int i = 0; i < spots.Length; i++)
            {
                float f = spots.Length == 1 ? 0.5f : i / (float)(spots.Length - 1);
                Vector2 a = portrait
                    ? new Vector2(i % 2 == 0 ? 0.32f : 0.68f, Mathf.Lerp(0.78f, 0.2f, f))
                    : new Vector2(Mathf.Lerp(0.12f, 0.88f, f), i % 2 == 0 ? 0.6f : 0.4f);
                Spot(root, spots[i], i + 1, a, profile != null ? profile.GetStars(spots[i].id) : 0);
            }

            // the player's avatar next to the first spot (Pip stands beside it in 3D)
            if (profile != null)
            {
                var holder = UiKit.Rect(root, "Player", first, first);
                holder.anchoredPosition = portrait ? new Vector2(-250, 0) : new Vector2(0, 230);
                holder.sizeDelta = new Vector2(130, 130);
                AvatarBadge.Create(holder, profile.avatar, 130, null, out _);
            }

            var safe = UiKit.SafeRoot(root);
            var sw = UiKit.Box(safe, "Switch", new Vector2(0, 0), new Vector2(170, 70), new Vector2(300, 90));
            UiKit.Button(sw, UiKit.Blue, Loc.Get("map.switch_player"), 32, BootScreen.SwitchPlayer, UiIcon.Players);
            var grown = UiKit.Box(safe, "GrownUps", new Vector2(1, 0), new Vector2(-160, 76), new Vector2(280, 100));
            UiKit.Button(grown, UiKit.Neutral, Loc.Get("ui.grownups"), 32, SettingsPanel.OpenWithGate, UiIcon.Gear);
            PlacePip(first, portrait);
            Log.Info(Area, "built " + (portrait ? "portrait" : "landscape") + " " + Screen.width + "x" + Screen.height);
        }

        static Vector2 Prev(int n, int i, bool portrait)
        {
            float f = (i - 1) / (float)(n - 1);
            return portrait ? new Vector2((i - 1) % 2 == 0 ? 0.32f : 0.68f, Mathf.Lerp(0.78f, 0.2f, f))
                            : new Vector2(Mathf.Lerp(0.12f, 0.88f, f), (i - 1) % 2 == 0 ? 0.6f : 0.4f);
        }

        static void PathDots(Transform root, Vector2 from, Vector2 to)
        {
            for (int k = 1; k < 6; k++)
            {
                var a = Vector2.Lerp(from, to, k / 6f);
                var d = UiKit.Rect(root, "Dot", a, a);
                d.sizeDelta = new Vector2(30, 30);
                UiKit.Image(d, Color.white, UiSprites.Disc(UiTheme.Sky));
            }
        }

        /// <summary>A level spot: glossy disc (green = playable, cream + lock = coming soon), number badge, stars below.</summary>
        void Spot(Transform root, LessonCatalog.Spot s, int number, Vector2 anchor, int stars)
        {
            var rt = UiKit.Rect(root, "Spot " + s.id, anchor, anchor);
            rt.sizeDelta = new Vector2(180, 180);
            var disc = UiKit.Image(rt, Color.white, UiSprites.Disc(s.Playable ? UiKit.Green : UiKit.Neutral), true);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = disc;
            b.interactable = s.Playable;
            var cb = b.colors;
            cb.disabledColor = Color.white;   // locked spots keep their cream look
            b.colors = cb;
            if (s.Playable) UiPress.Add(rt.gameObject);
            var badge = UiKit.Box(rt, "Number", new Vector2(0, 1), new Vector2(18, -18), new Vector2(64, 64));
            UiKit.Image(badge, Color.white, UiSprites.Disc(s.Playable ? UiTheme.Yellow : UiKit.Grey));
            var num = UiKit.Text(badge, number.ToString(), 36, s.Playable ? UiTheme.Ink : Color.white);
            num.rectTransform.offsetMin = new Vector2(4, 8);
            if (!s.Playable)
            {
                var lk = UiKit.Box(rt, "Lock", new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(52, 52));
                UiKit.Image(lk, UiTheme.InkSoft, UiIcons.Get(UiIcon.Lock));
            }
            string scene = s.scene, id = s.id;
            if (s.Playable) b.onClick.AddListener(() => { if (opening) return; opening = true; Log.Info(Area, "open " + id); StartCoroutine(PopThenGo(rt, scene)); });
            var name = UiKit.Text(rt, Loc.Get(s.NameKey), 30, s.Playable ? Color.white : UiTheme.InkSoft);
            name.rectTransform.offsetMin = new Vector2(18, s.Playable ? 22 : 18);
            name.rectTransform.offsetMax = new Vector2(-18, s.Playable ? -14 : -66);
            if (s.Playable) UiText.Style(name, UiTextStyle.Title);
            var starRow = UiKit.Rect(rt, "StarRow", new Vector2(0.5f, 0), new Vector2(0.5f, 0));
            starRow.anchoredPosition = new Vector2(0, -38);
            starRow.sizeDelta = new Vector2(190, 60);
            if (s.Playable) StarsDisplay.Create(starRow).Show(stars, false);
            else UiText.Style(UiKit.Text(starRow, Loc.Get("map.soon"), 30, UiTheme.InkSoft), UiTextStyle.Body);
        }

        bool opening;

        /// <summary>
        /// Pip pops his head out from behind the tapped level icon, springing up the way he always did but along a diagonal
        /// (up and to the right; up-left near the right edge). He is drawn under the UI, so the disc, badge and label stay
        /// in front; only his head and the top of his body show. Then the lesson loads (1.2 s).
        /// </summary>
        System.Collections.IEnumerator PopThenGo(RectTransform spot, string scene)
        {
            const float depth = 7f, slide = 0.45f, total = 1.2f;
            if (cam != null && pip != null)
            {
                var corners = new Vector3[4];
                spot.GetWorldCorners(corners);                           // overlay canvas: screen pixels
                float discH = corners[1].y - corners[0].y, cx = (corners[0].x + corners[2].x) * 0.5f, cy = (corners[0].y + corners[1].y) * 0.5f;
                float wpp = cam.orthographic ? 2f * cam.orthographicSize / Screen.height
                                             : 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                float pipH = discH * PipPop.HeightShare;
                Vector2 end = PipPop.FeetTarget(new Vector2(cx, cy), discH, pipH, Screen.safeArea, out _);
                Vector3 from = cam.ScreenToWorldPoint(new Vector3(cx, cy, depth));                   // behind the disc's centre
                Vector3 to = cam.ScreenToWorldPoint(new Vector3(end.x, end.y, depth));
                pip.SetPositionAndRotation(from, PipFaceCamera.Facing(from, cam, pip.rotation));
                pip.localScale = Vector3.one * (pipH * wpp / PipBuilder.ModelHeight);
                pip.GetComponent<PipIdle>().Rebase();
                pip.GetComponent<PipMascot>().PopUp(1.0f, false);       // the spring: starts hidden below, overshoots, settles
                for (float t = 0; t < total; t += Time.unscaledDeltaTime)
                {
                    float k = Mathf.Clamp01(t / slide);
                    pip.position = Vector3.Lerp(from, to, 1f - (1f - k) * (1f - k));   // the diagonal: same fast-out as the rise
                    yield return null;
                }
                pip.position = to;
            }
            SceneFlow.Go(scene);
        }

        void PlacePip(Vector2 spotAnchor, bool portrait)
        {
            if (cam == null || pip == null) return;
            var sp = new Vector2(spotAnchor.x * Screen.width, spotAnchor.y * Screen.height);
            sp += portrait ? new Vector2(-Screen.width * 0.27f, -Screen.height * 0.07f) : new Vector2(-Screen.width * 0.07f, Screen.height * 0.14f);
            var w = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, 7f));
            pip.SetPositionAndRotation(w, PipFaceCamera.Facing(w, cam, pip.rotation));
            pip.localScale = Vector3.one * 0.45f;
            pip.GetComponent<PipIdle>().Rebase();
        }
    }
}
