#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace SkiSafe
{
    /// <summary>
    /// On WebGL, Application.persistentDataPath lives in an in-memory file system backed by IndexedDB.
    /// Writes only reach IndexedDB after FS.syncfs, so call <see cref="Flush"/> after every save
    /// (see Plugins/WebGL/SkiSafeStorage.jslib). No-op elsewhere.
    /// </summary>
    public static class WebGLStorage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void SkiSafe_SyncFS();
        public static void Flush() => SkiSafe_SyncFS();
#else
        public static void Flush() { }
#endif
    }
}
