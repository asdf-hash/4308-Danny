using System;

namespace SkiSafe
{
    /// <summary>One row of the string table.</summary>
    [Serializable]
    public class LocEntry
    {
        public string key;
        public string en;
        public string fr;
        public string zh;

        public string Get(Lang l)
        {
            switch (l)
            {
                case Lang.Fr: return fr;
                case Lang.ZhHans: return zh;
                default: return en;
            }
        }
    }
}
