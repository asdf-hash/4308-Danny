using UnityEngine;

namespace SkiSafe
{
    /// <summary>The button click: one shared 2D AudioSource (survives scene loads) playing Resources/SkiSafe/Ui/click.</summary>
    public static class UiClick
    {
        static AudioSource source;
        static AudioClip clip;
        static bool tried;

        /// <summary>Off in tests that count audio, or for a later sound setting.</summary>
        public static bool Enabled = true;

        public static void Play()
        {
            if (!Enabled || !Application.isPlaying) return;
            if (!tried) { tried = true; clip = Resources.Load<AudioClip>(UiTheme.ResourceFolder + "/click"); }
            if (clip == null) return;
            if (source == null)
            {
                var go = new GameObject("[SkiSafe UI Click]");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.ignoreListenerPause = true;
            }
            source.pitch = Random.Range(0.95f, 1.12f);
            source.PlayOneShot(clip, UiTheme.ClickVolume);
        }
    }
}
