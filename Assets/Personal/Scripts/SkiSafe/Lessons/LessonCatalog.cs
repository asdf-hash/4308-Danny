namespace SkiSafe
{
    /// <summary>The lesson spots on the map hub, in final game order. Only lessons with a scene are playable.</summary>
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
    }
}
