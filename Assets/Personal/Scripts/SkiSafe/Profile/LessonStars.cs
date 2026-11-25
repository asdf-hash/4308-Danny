using System;

namespace SkiSafe
{
    /// <summary>Best star count (1–3, 0 = not played) for one lesson. A list of these because JsonUtility has no dictionaries.</summary>
    [Serializable]
    public class LessonStars
    {
        public string lesson;
        public int stars;
    }
}
