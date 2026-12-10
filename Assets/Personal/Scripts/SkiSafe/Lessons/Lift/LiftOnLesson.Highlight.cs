using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Lesson 3 step highlight: a step with only one thing to do keeps that thing glowing in the world (both tiers):
    /// the poles (Little), the red line, the chair (look back, sit), the bar. Choices use FreezeAndChoose tiles instead
    /// (Big poles). The instructor's Cue / ClearCue also switch a Glow on / off, so the highlight is re-asserted each frame.
    /// </summary>
    public partial class LiftOnLesson
    {
        static readonly Color BarGlow = Glow.DefaultColor * 2.2f;              // the cream bar needs a strong pulse to read
        static readonly Color LineGlow = new Color(1f, 0.95f, 0.65f) * 1.8f;   // the flat red strip needs a stronger pulse

        Transform highlight;
        Color highlightColor;

        void Highlight(Transform t) => Highlight(t, Glow.DefaultColor);

        void Highlight(Transform t, Color c)
        {
            if (highlight != null && highlight != t) Glow.Off(highlight);
            highlight = t;
            highlightColor = c;
            if (t != null) Glow.On(t, c);
        }

        void KeepHighlight()
        {
            if (highlight == null) return;
            var g = highlight.GetComponent<Glow>();
            if (g == null) Glow.On(highlight, highlightColor);
            else if (g.color != highlightColor) g.color = highlightColor;   // a Cue on the same thing uses the default colour
        }
    }
}
