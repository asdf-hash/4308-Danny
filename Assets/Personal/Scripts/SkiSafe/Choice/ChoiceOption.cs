using UnityEngine;

namespace SkiSafe
{
    /// <summary>One answer in a freeze-and-choose moment: a big icon, an optional label (shown when text is on).</summary>
    public class ChoiceOption
    {
        public string id;
        public Sprite icon;
        /// <summary>String-table key for the label and the spoken name; may be null.</summary>
        public string labelKey;
        /// <summary>String-table key the instructor says when this (wrong) option is picked; may be null.</summary>
        public string explainKey;

        public ChoiceOption(string id, Sprite icon = null, string labelKey = null, string explainKey = null)
        {
            this.id = id;
            this.icon = icon;
            this.labelKey = labelKey;
            this.explainKey = explainKey;
        }
    }
}
