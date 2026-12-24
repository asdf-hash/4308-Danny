using UnityEngine;

namespace SkiSafe
{
    /// <summary>Boot and Map: Pip waves hello a moment after the screen appears, and again every 12–18 s while idle (engages a waiting child).</summary>
    public class PipGreeter : MonoBehaviour
    {
        public float firstDelay = 0.8f;
        PipMascot mascot;
        float next;

        void Start()
        {
            mascot = GetComponent<PipMascot>();
            next = GameClock.Time + firstDelay;
        }

        void Update()
        {
            if (mascot == null || GameClock.Time < next) return;
            if (mascot.Current != PipMascot.Mood.Idle) { next = GameClock.Time + 1f; return; }
            mascot.Wave();
            next = GameClock.Time + Random.Range(12f, 18f);
        }
    }
}
