using System;
using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>Everything saved on the device: all kid profiles plus which one is active.</summary>
    [Serializable]
    public class SaveFile
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string activeId;
        public List<ProfileData> profiles = new List<ProfileData>();
        /// <summary>Parent PIN for the settings gate: salted SHA-256 (hex), empty = not set yet. See <see cref="ParentPin"/>.</summary>
        public string parentPinHash = "";
        public string parentPinSalt = "";

        public ProfileData Find(string id)
        {
            foreach (var p in profiles) if (p.id == id) return p;
            return null;
        }

        public void Sanitize()
        {
            if (profiles == null) profiles = new List<ProfileData>();
            if (parentPinHash == null) parentPinHash = "";
            if (parentPinSalt == null) parentPinSalt = "";
            profiles.RemoveAll(p => p == null || string.IsNullOrEmpty(p.id));
            foreach (var p in profiles) p.Sanitize();
            if (Find(activeId) == null) activeId = profiles.Count > 0 ? profiles[0].id : null;
        }
    }
}
