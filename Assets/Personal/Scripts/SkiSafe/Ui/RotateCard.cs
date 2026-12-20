using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// The game is played in landscape. A phone or tablet held upright gets a full-screen card over everything: a phone
    /// turning on its side and "Turn your phone sideways" (<c>ui.rotate</c>), which also eats every tap; sounds are
    /// paused while it is up. Web pages cannot lock the orientation (iOS never, Android only in fullscreen), so this is
    /// the landscape-only rule on the web; the Android APK is landscape-only in the player settings.
    /// </summary>
    public class RotateCard : MonoBehaviour
    {
        /// <summary>Tests: show the card whenever the screen is taller than wide, also off mobile (null = mobile only).</summary>
        public static bool? Force;
        public static RotateCard Instance { get; private set; }
        public bool Showing => card != null && card.activeSelf;

        Canvas canvas;
        GameObject card;
        RectTransform phone;
        TMPro.TMP_Text label;
        bool pausedAudio;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (Instance != null) return;
            var go = new GameObject("[SkiSafe Rotate Card]");
            DontDestroyOnLoad(go);
            go.AddComponent<RotateCard>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        static bool Wanted => Screen.height > Screen.width && (Force ?? Application.isMobilePlatform);

        void Update()
        {
            bool want = Wanted;
            if (want && card == null) Build();
            if (card != null && card.activeSelf != want)
            {
                card.SetActive(want);
                Log.State("rotate", want ? "landscape" : "upright", want ? "upright" : "landscape");
            }
            if (want != pausedAudio) { pausedAudio = want; AudioListener.pause = want; }
            if (!want) return;
            label.text = Loc.Get("ui.rotate");
            // the phone turns onto its side, waits, and stands up again
            float t = Mathf.Repeat(Time.unscaledTime, 2.4f);
            float k = t < 0.9f ? Mathf.SmoothStep(0, 1, t / 0.9f) : t < 1.8f ? 1f : 1f - Mathf.SmoothStep(0, 1, (t - 1.8f) / 0.6f);
            phone.localEulerAngles = new Vector3(0, 0, -90f * k);
        }

        void OnDestroy()
        {
            if (pausedAudio) AudioListener.pause = false;
            if (Instance == this) Instance = null;
        }

        void Build()
        {
            canvas = UiKit.Canvas("Rotate Card", 1000);
            canvas.transform.SetParent(transform, false);
            var root = UiKit.Fill(canvas.transform, "Card");
            card = root.gameObject;
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.16f, 0.45f, 0.85f);
            bg.raycastTarget = true;   // eats every tap under it

            phone = UiKit.Box(root, "Phone", new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(230, 400));
            UiKit.Image(phone, Color.white);
            var screen = UiKit.Rect(phone, "Screen", Vector2.zero, Vector2.one, new Vector2(18, 40), new Vector2(-18, -40));
            UiKit.Image(screen, new Color(0.55f, 0.8f, 1f));
            var button = UiKit.Box(phone, "Button", new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(26, 26));
            UiKit.Image(button, new Color(0.8f, 0.85f, 0.9f), UiSprites.Circle);

            var text = UiKit.Box(root, "Label", new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(900, 200));
            label = UiKit.Text(text, Loc.Get("ui.rotate"), 64, Color.white);
            UiText.Style(label, UiTextStyle.Title);
        }
    }
}
