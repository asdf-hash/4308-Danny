namespace SkiSafe
{
    /// <summary>
    /// The lesson spots on the map hub, in final game order. Only lessons with a scene are playable, and each one opens
    /// only once the lesson before it is complete (has stars, as every finished run earns at least one, or was skipped by
    /// a grown-up in settings).
    /// </summary>
    public static class LessonCatalog
    {
        public struct Spot
        {
            public string id;
            /// <summary>Scene to load, or null while the lesson is not built yet.</summary>
            public string scene;
            public string NameKey => "lesson." + id + ".name";
            public bool Playable => !string.IsNullOrEmpty(scene);
            public Spot(string id, string scene) { this.id = id; this.scene = scene; }
        }

        public static readonly Spot[] Spots =
        {
            new Spot(GearUpRules.Lesson, SceneFlow.GearUp),
            new Spot(FallRules.Lesson, SceneFlow.Falling),
            new Spot(LiftRules.Lesson, SceneFlow.Lift),
            new Spot(LiftOffRules.Lesson, SceneFlow.LiftOff),
            new Spot("slope", null),
            new Spot("help", null),
        };

        /// <summary>Spot i can be played: it has a scene and it is the first, or the spot before it has stars.</summary>
        public static bool IsOpen(int i, ProfileData profile)
        {
            if (i < 0 || i >= Spots.Length || !Spots[i].Playable) return false;
            return i == 0 || IsComplete(i - 1, profile);
        }

        /// <summary>Scene of the lesson after <paramref name="lesson"/>, or null (last one, or the next is not built yet).</summary>
        public static string NextScene(string lesson)
        {
            int i = System.Array.FindIndex(Spots, s => s.id == lesson);
            return i >= 0 && i + 1 < Spots.Length && Spots[i + 1].Playable ? Spots[i + 1].scene : null;
        }

        /// <summary>Unlock entry a grown-up's "skip this level" leaves (opens the next level, gives no stars).</summary>
        public static string SkippedKey(string lesson) => "skipped." + lesson;

        /// <summary>Spot i has been finished at least once, or a grown-up skipped it.</summary>
        public static bool IsComplete(int i, ProfileData profile) =>
            profile != null && i >= 0 && i < Spots.Length
            && (profile.GetStars(Spots[i].id) > 0 || profile.IsUnlocked(SkippedKey(Spots[i].id)));
    }
}
