using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Runs the lesson camera last in the frame (LateUpdate, <see cref="ExecOrder.Camera"/>): after the lesson's
    /// coroutines moved the characters and both pose rigs solved, so the camera frames where they are now, not where
    /// they were before this frame's moves. Added to the camera by <see cref="LessonBase"/>.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Camera)]
    public class LessonCamera : MonoBehaviour
    {
        public LessonBase lesson;
        void LateUpdate() { if (lesson != null && lesson.isActiveAndEnabled) lesson.TickCamera(); }
    }
}
