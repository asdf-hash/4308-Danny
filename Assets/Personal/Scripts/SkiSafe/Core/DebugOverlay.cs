using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SkiSafe
{
    /// <summary>
    /// On-screen debug overlay (IMGUI), created automatically and hidden by default.
    /// Toggle: F1 or ` (backquote) on a keyboard, or hold three fingers on the screen for 1.5 s.
    /// Shows scene, active profile, language, speech backend, every <see cref="DebugInfo"/> line, FPS
    /// and the last log lines (all [SkiSafe] lines plus warnings, errors and exceptions).
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        const int MaxLines = 14;
        const float HoldSeconds = 1.5f;

        public static DebugOverlay Instance { get; private set; }
        public bool Visible { get; private set; }

        readonly Queue<string> lines = new Queue<string>();
        readonly StringBuilder sb = new StringBuilder();
        float holdTimer;
        bool holdFired;
        float fps;
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoCreate()
        {
            if (Instance != null) return;
            var go = new GameObject("[SkiSafe Debug]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugOverlay>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            SceneManager.activeSceneChanged -= OnSceneChanged;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnSceneChanged(Scene from, Scene to) => Log.State("scene", from.name, to.name);

        void OnLog(string msg, string stack, LogType type)
        {
            bool ours = msg.StartsWith(Log.Prefix);
            if (!ours && type == LogType.Log) return;
            if (!ours) msg = type + ": " + msg;
            if (msg.Length > 160) msg = msg.Substring(0, 160) + "…";
            lines.Enqueue(msg);
            while (lines.Count > MaxLines) lines.Dequeue();
        }

        public void SetVisible(bool on)
        {
            if (Visible == on) return;
            Visible = on;
            Log.Info("debug", "overlay " + (on ? "shown" : "hidden"));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f) fps = Mathf.Lerp(fps, 1f / dt, 0.1f);

            var kb = Keyboard.current;
            if (kb != null && (kb.f1Key.wasPressedThisFrame || kb.backquoteKey.wasPressedThisFrame))
                SetVisible(!Visible);

            var ts = Touchscreen.current;
            int down = 0;
            if (ts != null)
                foreach (var t in ts.touches)
                    if (t.press.isPressed) down++;
            if (down >= 3)
            {
                holdTimer += dt;
                if (!holdFired && holdTimer >= HoldSeconds) { holdFired = true; SetVisible(!Visible); }
            }
            else { holdTimer = 0f; holdFired = false; }
        }

        void OnGUI()
        {
            if (!Visible) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = true,
                    richText = false,
                    fontSize = Mathf.Max(12, Screen.height / 60),
                };
                style.normal.textColor = Color.white;
            }

            sb.Clear();
            sb.Append("scene: ").Append(SceneManager.GetActiveScene().name)
              .Append("   fps: ").Append(Mathf.RoundToInt(fps)).Append('\n');
            var p = ProfileStore.HasDefault ? ProfileStore.Default.Active : null;
            sb.Append("profile: ").Append(p == null ? "none" : p.avatar + " " + p.tier + " text=" + p.textOn)
              .Append("   lang: ").Append(LangInfo.Code(Loc.Current))
              .Append("   speech: ").Append(Speech.BackendName).Append('\n');
            foreach (var k in DebugInfo.Keys) sb.Append(k).Append(": ").Append(DebugInfo.Get(k)).Append('\n');
            sb.Append("── log ──\n");
            foreach (var l in lines) sb.Append(l).Append('\n');

            float w = Mathf.Min(Screen.width - 20, 900);
            GUI.Box(new Rect(10, 10, w, Screen.height * 0.6f), sb.ToString(), style);
        }
    }
}
