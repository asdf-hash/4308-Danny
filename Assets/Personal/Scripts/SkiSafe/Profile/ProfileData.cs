using System;
using System.Collections.Generic;

namespace SkiSafe
{
    /// <summary>
    /// One kid's profile. Serialized with JsonUtility: public fields only, add new fields with safe defaults,
    /// never rename (old saves and save codes would lose the value).
    /// </summary>
    [Serializable]
    public class ProfileData
    {
        public string id;
        public ProfileAvatar avatar;
        public AgeTier tier;
        public bool textOn;
        public string language = "en";
        public List<LessonStars> stars = new List<LessonStars>();
        public List<string> unlocks = new List<string>();
        public List<OutfitPiece> outfit = new List<OutfitPiece>();
        public int skinTone;
        /// <summary>Lost-child rule variant (a setting so a resort can swap in its own). "default" = plan default.</summary>
        public string lostRule = "default";
        /// <summary>Read aloud setting (0 = tier default, so older saves keep working).</summary>
        public ReadAloudMode readAloud;
        /// <summary>Background music off (stored inverted so older saves default to music on).</summary>
        public bool musicOff;

        /// <summary>Which kid appears in lessons: 0 = picked from the avatar, 1 = girl, 2 = boy.</summary>
        public int character;

        /// <summary>Optional name typed by a grown-up; empty = shown by avatar only. See <see cref="ProfileName"/>.</summary>
        public string name = "";

        public static ProfileData Create(ProfileAvatar avatar, AgeTier tier, Lang lang)
        {
            return new ProfileData
            {
                id = Guid.NewGuid().ToString("N").Substring(0, 10),
                avatar = avatar,
                tier = tier,
                textOn = AgeTierRules.DefaultTextOn(tier),
                language = LangInfo.Code(lang),
            };
        }

        public Lang Lang => LangInfo.FromCode(language);

        public int GetStars(string lesson)
        {
            foreach (var s in stars) if (s.lesson == lesson) return s.stars;
            return 0;
        }

        /// <summary>Keeps the best result. Returns true if it improved.</summary>
        public bool RecordStars(string lesson, int count)
        {
            if (count < 0) count = 0;
            if (count > 3) count = 3;
            foreach (var s in stars)
            {
                if (s.lesson != lesson) continue;
                if (count <= s.stars) return false;
                s.stars = count;
                return true;
            }
            stars.Add(new LessonStars { lesson = lesson, stars = count });
            return count > 0;
        }

        public bool IsUnlocked(string item) => unlocks.Contains(item);

        public void Unlock(string item)
        {
            if (!string.IsNullOrEmpty(item) && !unlocks.Contains(item)) unlocks.Add(item);
        }

        /// <summary>Parent "reset progress": clears stars and unlocks; keeps avatar, tier, language and settings.</summary>
        public void ResetProgress()
        {
            stars.Clear();
            unlocks.Clear();
        }

        public int TotalStars()
        {
            int n = 0;
            foreach (var s in stars) n += s.stars;
            return n;
        }

        /// <summary>Fixes nulls left by old or hand-pasted saves.</summary>
        public void Sanitize()
        {
            if (stars == null) stars = new List<LessonStars>();
            if (unlocks == null) unlocks = new List<string>();
            if (outfit == null) outfit = new List<OutfitPiece>();
            if (string.IsNullOrEmpty(language)) language = "en";
            if (string.IsNullOrEmpty(lostRule)) lostRule = "default";
            name = ProfileName.Clean(name);
            stars.RemoveAll(s => s == null || string.IsNullOrEmpty(s.lesson));
            outfit.RemoveAll(o => o == null);
        }
    }
}
