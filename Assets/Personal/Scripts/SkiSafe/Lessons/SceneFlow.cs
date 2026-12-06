using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkiSafe
{
    /// <summary>Scene names and moves of the game flow: Boot → Map → lesson → (results in the lesson) → Map.</summary>
    public static class SceneFlow
    {
        public const string Boot = "Boot";
        public const string Map = "Map";
        public const string GearUp = "Gear Up";
        public const string Falling = "Falling";
        public const string Lift = "Lift";
        public const string LiftOff = "Lift Off";

        /// <summary>Order in Build Settings (the first one is where a build starts).</summary>
        public static readonly string[] BuildOrder = { Boot, Map, GearUp, Falling, Lift, LiftOff };

        public static void Go(string scene)
        {
            var from = SceneManager.GetActiveScene().name;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Log.Error("scene", "not in build settings: " + scene);
                return;
            }
            Speech.Stop();
            Time.timeScale = 1f;
            Log.State("scene", from, scene);
            SceneManager.LoadScene(scene);
        }

        public static void ToMap() => Go(Map);
        public static void ToBoot() => Go(Boot);
    }
}
