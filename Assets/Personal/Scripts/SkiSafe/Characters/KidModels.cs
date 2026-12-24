using UnityEngine;

namespace SkiSafe
{
    /// <summary>The characters lessons spawn (Resources/SkiSafe/Kids, built by KidPrefabBuilder): the profile's kid and the instructor.</summary>
    public static class KidModels
    {
        public const string Boy = "SkiSafe/Kids/Kid Boy";
        public const string Girl = "SkiSafe/Kids/Kid Girl";
        public const string Coach = "SkiSafe/Kids/Instructor";

        static GameObject Load(string path, GameObject fallback)
        {
            var p = Resources.Load<GameObject>(path);
            if (p != null) return p;
            Log.Warn("kids", path + " is missing (Ski Safe > Rebuild Characters)");
            return fallback;
        }

        public static GameObject Player(GameObject fallback = null) => Load(ActiveProfile.Character == 1 ? Girl : Boy, fallback);

        public static GameObject Instructor(GameObject fallback = null) => Load(Coach, fallback);
    }
}
