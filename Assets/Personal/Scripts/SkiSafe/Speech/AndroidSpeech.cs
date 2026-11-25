#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

namespace SkiSafe
{
    /// <summary>android.speech.tts.TextToSpeech through JNI. Created on the UI thread; ready after onInit.</summary>
    public class AndroidSpeech : ISpeech
    {
        const int QueueFlush = 0;
        AndroidJavaObject tts;
        volatile bool ready;
        volatile bool failed;
        int utterance;

        public AndroidSpeech()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    var listener = new AndroidTtsInitListener(ok =>
                    {
                        ready = ok;
                        failed = !ok;
                    });
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, listener);
                    }));
                }
            }
            catch (System.Exception e)
            {
                failed = true;
                Log.Warn("speech", "android TTS unavailable: " + e.Message);
            }
        }

        public string Name => failed ? "android (failed)" : ready ? "android" : "android (starting)";
        public bool IsReady => ready;

        public bool IsSpeaking
        {
            get
            {
                if (!ready || tts == null) return false;
                try { return tts.Call<bool>("isSpeaking"); } catch { return false; }
            }
        }

        static AndroidJavaObject Locale(string tag)
        {
            var parts = tag.Split('-');
            return parts.Length > 1
                ? new AndroidJavaObject("java.util.Locale", parts[0], parts[1])
                : new AndroidJavaObject("java.util.Locale", parts[0]);
        }

        /// <summary>First preferred locale the engine has (isLanguageAvailable >= LANG_AVAILABLE), or null.</summary>
        AndroidJavaObject BestLocale(Lang lang)
        {
            if (!ready || tts == null) return null;
            foreach (var tag in LangInfo.VoicePrefs(lang))
            {
                if (tag == "cmn") continue;
                var loc = Locale(tag);
                try { if (tts.Call<int>("isLanguageAvailable", loc) >= 0) return loc; } catch { }
                loc.Dispose();
            }
            return null;
        }

        public bool HasVoice(Lang lang)
        {
            using (var loc = BestLocale(lang)) return loc != null;
        }

        public bool Speak(string text, Lang lang, float rate)
        {
            using (var loc = BestLocale(lang))
            {
                if (loc == null) return false;
                try
                {
                    tts.Call<int>("setLanguage", loc);
                    tts.Call<int>("setSpeechRate", rate);
                    using (var bundle = new AndroidJavaObject("android.os.Bundle"))
                        return tts.Call<int>("speak", text, QueueFlush, bundle, "skisafe" + (++utterance)) == 0;
                }
                catch (System.Exception e)
                {
                    Log.Warn("speech", "android speak failed: " + e.Message);
                    return false;
                }
            }
        }

        public void Stop()
        {
            if (tts == null) return;
            try { tts.Call<int>("stop"); } catch { }
        }
    }
}
#endif
