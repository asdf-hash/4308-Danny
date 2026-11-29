namespace SkiSafe
{
    /// <summary>
    /// What gets spoken (settings: Read aloud). Saved per profile; never reorder (JsonUtility stores the number).
    /// TierDefault (0, also what older saves load as) = Everything for Little, Instructor for Big.
    /// </summary>
    public enum ReadAloudMode
    {
        TierDefault = 0,
        /// <summary>Nothing is spoken; every line shows as a subtitle.</summary>
        Off = 1,
        /// <summary>Only the instructor's lines are spoken.</summary>
        Instructor = 2,
        /// <summary>Instructor lines, plus anything the kid taps (item names, ...) is read out.</summary>
        Everything = 3,
    }
}
