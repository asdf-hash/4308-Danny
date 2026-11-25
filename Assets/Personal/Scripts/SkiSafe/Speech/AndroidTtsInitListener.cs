#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>Java TextToSpeech.OnInitListener; status 0 = SUCCESS. Called on a Java thread.</summary>
    public class AndroidTtsInitListener : AndroidJavaProxy
    {
        readonly Action<bool> done;

        public AndroidTtsInitListener(Action<bool> done) : base("android.speech.tts.TextToSpeech$OnInitListener")
        {
            this.done = done;
        }

        // name and signature must match the Java interface
        void onInit(int status)
        {
            done?.Invoke(status == 0);
        }
    }
}
#endif
