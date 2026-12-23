using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SkiSafe
{
    public enum ToonScene { Outdoor, Indoor }

    /// <summary>
    /// The one place the world look is applied. Global shader values (cel steps, shade tint, outline) are set once at
    /// start and again whenever the look changes; an Outdoor scene also gets its sun colour, ambient, fog and sky
    /// colours from the look, so switching looks needs no scene rebuild. WebGL: <c>?look=1|2|3</c>, <c>?outline=0</c>,
    /// <c>?post=0</c> in the page address; desktop and editor: F2 cycles the look.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class ToonLook : MonoBehaviour
    {
        public ToonScene kind = ToonScene.Outdoor;

        [Header("Set by LightBaker")]
        public bool baked;
        [Tooltip("Average ambient (linear) when the scene was baked: other looks scale the bake by the difference.")]
        public Color bakedAmbient;
        [Tooltip("Share of the flat ambient on baked scenery. Lodge: added to the lightmap; outdoors: replaces that share of it.")]
        public float ambientFill;

        static ToonLookSettings settings;
        static ToonPreset[] presets;
        static int index;
        static bool outlineOn = true;
        static bool postOn = true;
        static bool urlRead;

        public static ToonLookSettings Settings
        {
            get
            {
                if (settings == null) settings = Resources.Load<ToonLookSettings>(ToonLookSettings.ResourcePath);
                return settings;
            }
        }

        public static ToonPreset[] Presets
        {
            get
            {
                if (presets == null || presets.Length == 0)
                {
                    var s = Settings;
                    presets = s != null && s.presets != null && s.presets.Length > 0 ? s.presets : ToonPresets.Defaults();
                    index = Mathf.Clamp(index, 0, presets.Length - 1);
                }
                return presets;
            }
        }

        public static ToonPreset Current => Presets[Mathf.Clamp(index, 0, Presets.Length - 1)];
        public static int Index => index;
        public static bool OutlineOn => outlineOn;
        public static bool PostOn => postOn;

        public static event System.Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            settings = null; presets = null; urlRead = false;
            index = Settings != null ? Settings.defaultPreset : 0;
            ReadUrl();
            ApplyGlobals();
        }

        static void ReadUrl()
        {
            if (urlRead) return;
            urlRead = true;
            string url = Application.absoluteURL;
            int q = url == null ? -1 : url.IndexOf('?');
            if (q < 0) return;
            foreach (var pair in url.Substring(q + 1).Split('&', '#'))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] == "look" && int.TryParse(kv[1], out int n)) index = Mathf.Clamp(n - 1, 0, Presets.Length - 1);
                else if (kv[0] == "outline") outlineOn = kv[1] != "0";
                else if (kv[0] == "post") postOn = kv[1] != "0";
            }
        }

        public static void SetPreset(int i)
        {
            index = ((i % Presets.Length) + Presets.Length) % Presets.Length;
            ApplyGlobals();
            foreach (var l in FindObjectsByType<ToonLook>(FindObjectsInactive.Exclude)) l.ApplyScene();
            Log.Info("toon", "look " + (index + 1) + " = " + Current.name);
            Changed?.Invoke();
        }

        public static void Cycle() => SetPreset(index + 1);

        /// <summary>Shader globals: cel steps, shade tint, gradient, outline, sky colours.</summary>
        public static void ApplyGlobals(bool indoor = false)
        {
            var p = Current;
            // shader globals are not colour-space converted: hand them over linear (as the picker colours are meant in sRGB)
            Color L(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
            Shader.SetGlobalVector("_ToonBands", new Vector4(p.shadowStep, p.midStep, p.midLevel, p.bandSoftness));
            Shader.SetGlobalColor("_ToonShadowTint", L(indoor ? p.indoorShadowTint : p.shadowTint));
            Shader.SetGlobalFloat("_ToonGradient", p.gradient);
            Shader.SetGlobalVector("_ToonOutline", outlineOn ? new Vector4(p.outlineScreen, p.outlineWorld, 0, 0) : Vector4.zero);
            Shader.SetGlobalColor("_ToonOutlineColor", L(p.outlineColor));
            Shader.SetGlobalColor("_ToonSkyHorizon", L(p.skyHorizon));
            Shader.SetGlobalColor("_ToonSkyZenith", L(p.skyZenith));
            Shader.SetGlobalColor("_ToonSkyGround", L(p.skyGround));
            Shader.SetGlobalColor("_ToonSun", new Color(L(p.sunGlow).r, L(p.sunGlow).g, L(p.sunGlow).b, p.sunGlowStrength));
            DebugInfo.Set("look", (index + 1) + " " + p.name + (outlineOn ? "" : ", no outline") + (postOn ? "" : ", no post"));
        }

        void Awake()
        {
            ReadUrl();
            ApplyScene();
        }

        /// <summary>Applies the current look to this scene (Outdoor: sun, ambient, fog; both: globals, post volumes).</summary>
        public void ApplyScene()
        {
            ApplyTo(kind, FindSun());
            ApplyBake(this);
        }

        /// <summary>Average ambient colour of the active scene, linear.</summary>
        public static Color AmbientAverage() =>
            (RenderSettings.ambientSkyColor.linear + RenderSettings.ambientEquatorColor.linear + RenderSettings.ambientGroundColor.linear) / 3f;

        /// <summary>Shader globals of a baked scene (null or not baked = neutral).</summary>
        public static void ApplyBake(ToonLook look)
        {
            bool on = look != null && look.baked;
            float fill = on ? look.ambientFill : 0f;
            Shader.SetGlobalColor("_ToonFillSky", RenderSettings.ambientSkyColor.linear * fill);
            Shader.SetGlobalColor("_ToonFillMid", RenderSettings.ambientEquatorColor.linear * fill);
            Shader.SetGlobalColor("_ToonFillGround", RenderSettings.ambientGroundColor.linear * fill);
            var shift = Vector4.zero;
            if (on && look.kind == ToonScene.Outdoor)
            {
                Color now = AmbientAverage(), then = look.bakedAmbient;
                for (int c = 0; c < 3; c++) shift[c] = now[c] / Mathf.Max(then[c], 0.01f) - 1f;
                shift.w = fill;
            }
            Shader.SetGlobalVector("_ToonBakeShift", shift);
        }

        static Light FindSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional) return l;
            return null;
        }

        /// <summary>Also callable in the editor (scene builders) so the saved scene already shows the look.</summary>
        public static void ApplyTo(ToonScene kind, Light sun)
        {
            var p = Current;
            ApplyGlobals(kind == ToonScene.Indoor);
            if (kind == ToonScene.Outdoor)
            {
                if (sun != null) { sun.color = p.sunColor; sun.intensity = p.sunIntensity; }
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = p.ambientSky;
                RenderSettings.ambientEquatorColor = p.ambientEquator;
                RenderSettings.ambientGroundColor = p.ambientGround;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = p.skyHorizon;
                RenderSettings.fogStartDistance = p.fogStart;
                RenderSettings.fogEndDistance = p.fogEnd;
                DynamicGI.UpdateEnvironment();
            }
            if (Application.isPlaying)
                foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Exclude)) v.enabled = postOn;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f2Key.wasPressedThisFrame) Cycle();
        }
    }
}
