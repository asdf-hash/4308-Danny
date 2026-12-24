using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkiSafe
{
    /// <summary>
    /// Background music (client: jolly, kid-friendly, winter). One looping track for the whole game, auto-created and
    /// kept across scenes so it never restarts on a scene change. Quiet under everything else, and ducked further
    /// while a line is spoken so the voice stays clear. Track: <c>Resources/SkiSafe/Music/winter_synths.ogg</c>
    /// (CC0, see LICENSE.txt next to it). Main menu > Settings, Music on/off (<see cref="ActiveProfile.MusicOn"/>, per player)
    /// fades it out; <see cref="Enabled"/> turns it off (tests).
    /// </summary>
    public class BackgroundMusic : MonoBehaviour
    {
        public const string TrackPath = "SkiSafe/Music/winter_synths";
        public const float Volume = 0.09f;       // under the wind loops (0.25) and the voice (1)
        public const float DuckedShare = 0.45f;  // share of Volume while someone talks
        public const float LessonShare = 0.5f;   // share of Volume in a lesson (any scene but Boot and Map)
        const float FadeSpeed = 1.5f;            // volume units per second toward the target share

        public static BackgroundMusic Instance { get; private set; }
        public static bool Enabled = true;

        AudioSource source;
        float share;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (Instance != null || !Enabled) return;
            var clip = Resources.Load<AudioClip>(TrackPath);
            if (clip == null) { Log.Warn("music", "track missing: Resources/" + TrackPath); return; }
            var go = new GameObject("[SkiSafe Music]");
            DontDestroyOnLoad(go);
            go.AddComponent<BackgroundMusic>().Begin(clip);
        }

        void Begin(AudioClip clip)
        {
            Instance = this;
            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;           // never stolen by effects
            source.volume = 0f;
            source.Play();
            Log.Info("music", "playing " + clip.name);
        }

        void Update()
        {
            float want = !Enabled || !ActiveProfile.MusicOn ? 0f : Speech.IsSpeaking ? DuckedShare : 1f;
            var scene = SceneManager.GetActiveScene().name;
            if (scene != SceneFlow.Boot && scene != SceneFlow.Map) want *= LessonShare;
            share = Mathf.MoveTowards(share, want, FadeSpeed * GameClock.DeltaTime);
            source.volume = Volume * share;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
