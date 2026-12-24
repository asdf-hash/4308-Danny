using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The instructor's talking mouth: while his voice plays, a patch over the modelled mouth ("Face Talk") flips through
    /// drawn mouth shapes (instructor_mouth.png, 4 x 2 cells, drawn by Tools/kid/mouth.py). A voice clip has a track of shapes
    /// made from its sound (<see cref="MouthTrack"/>); for device TTS, whose sound we can't see, open and nearly closed
    /// shapes take turns. Hidden when nothing is heard, so expressions show.
    /// </summary>
    public class InstructorMouth : MonoBehaviour
    {
        /// <summary>The sheet's cells, left to right, top row first (same order as FRAMES in mouth.py).</summary>
        public enum Shape { Closed, Small, Mid, Wide, Ee, Oh, Oo, Bite }

        public const string PatchName = "Face Talk";
        const int Columns = 4, Rows = 2;
        const float MinHold = 0.16f, MaxHold = 0.26f;   // device TTS only

        static readonly Shape[] Open = { Shape.Mid, Shape.Mid, Shape.Wide, Shape.Ee, Shape.Ee, Shape.Oh, Shape.Oo };
        static readonly Shape[] Between = { Shape.Small, Shape.Small, Shape.Closed, Shape.Bite };
        static readonly int SheetId = Shader.PropertyToID("_BaseMap_ST");

        Instructor coach;
        Renderer patch;
        MaterialPropertyBlock block;
        System.Random rng;
        float left;
        bool open;

        public Shape Current { get; private set; }
        /// <summary>The talking mouth is showing.</summary>
        public bool Moving => patch != null && patch.gameObject.activeSelf;

        /// <summary>Null when the model has no talking mouth.</summary>
        public static InstructorMouth Attach(Instructor coach)
        {
            var t = InstructorArmIK.FindDeep(coach.transform, PatchName);
            var r = t != null ? t.GetComponent<Renderer>() : null;
            if (r == null) return null;
            var m = coach.gameObject.AddComponent<InstructorMouth>();
            m.coach = coach;
            m.patch = r;
            m.block = new MaterialPropertyBlock();
            m.rng = new System.Random(17);
            t.gameObject.SetActive(false);
            return m;
        }

        void Update()
        {
            bool talk = coach.IsTalking && Speech.IsSpeaking;
            if (talk != Moving)
            {
                patch.gameObject.SetActive(talk);
                left = 0f;
                open = false;
            }
            if (!talk) return;
            var heard = Speech.Mouth;
            if (heard.HasValue)
            {
                if (heard.Value != Current || left == 0f) Show(heard.Value);
                left = -1f;   // shown at least once since the mouth appeared
                return;
            }
            if ((left -= GameClock.DeltaTime) > 0f) return;
            open = !open;
            var from = open ? Open : Between;
            Shape next;
            do next = from[rng.Next(from.Length)]; while (next == Current);
            Show(next);
            left = Mathf.Lerp(MinHold, MaxHold, (float)rng.NextDouble());
        }

        void Show(Shape s)
        {
            Current = s;
            // a property block, not the material: Glow swaps the materials while he is cued
            block.SetVector(SheetId, SheetOffset(s));
            patch.SetPropertyBlock(block);
        }

        /// <summary>Texture scale (xy) and offset (zw) that move the patch's UVs from the first cell to a shape's.</summary>
        public static Vector4 SheetOffset(Shape s) => new Vector4(1, 1, (int)s % Columns / (float)Columns, -((int)s / Columns) / (float)Rows);
    }
}
