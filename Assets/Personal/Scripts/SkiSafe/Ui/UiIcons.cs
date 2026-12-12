using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>Every icon the UI uses. Never reorder (ids may be stored in data later); add at the end.</summary>
    public enum UiIcon
    {
        None, Home, Gear, Close, Check, Back, Plus, Players, Player, Play, Retry, Lock, SoundOn, SoundOff,
        Trash, Import, Export, Star, Question, Info, Exclaim, List, Save, Prev, Next,
    }

    /// <summary>
    /// White icons on transparent (tint with Image.color): Kenney "Game Icons" (CC0, kenney.nl), 100 px PNGs in
    /// <c>Resources/SkiSafe/Icons/</c> under their pack names. A missing file warns once and shows a plain disc.
    /// </summary>
    public static class UiIcons
    {
        public const string Folder = "SkiSafe/Icons/";
        static readonly Dictionary<UiIcon, Sprite> cache = new Dictionary<UiIcon, Sprite>();

        /// <summary>Pack file name (without .png) for each icon.</summary>
        public static string FileName(UiIcon id)
        {
            switch (id)
            {
                case UiIcon.Home: return "home";
                case UiIcon.Gear: return "gear";
                case UiIcon.Close: return "cross";
                case UiIcon.Check: return "checkmark";
                case UiIcon.Back: return "arrowLeft";
                case UiIcon.Plus: return "plus";
                case UiIcon.Players: return "multiplayer";
                case UiIcon.Player: return "singleplayer";
                case UiIcon.Play: return "right";
                case UiIcon.Retry: return "return";
                case UiIcon.Lock: return "locked";
                case UiIcon.SoundOn: return "audioOn";
                case UiIcon.SoundOff: return "audioOff";
                case UiIcon.Trash: return "trashcan";
                case UiIcon.Import: return "import";
                case UiIcon.Export: return "export";
                case UiIcon.Star: return "star";
                case UiIcon.Question: return "question";
                case UiIcon.Info: return "information";
                case UiIcon.Exclaim: return "exclamation";
                case UiIcon.List: return "menuList";
                case UiIcon.Save: return "save";
                case UiIcon.Prev: return "previous";
                case UiIcon.Next: return "next";
                default: return null;
            }
        }

        public static Sprite Get(UiIcon id)
        {
            if (id == UiIcon.None) return null;
            if (cache.TryGetValue(id, out var s) && s != null) return s;
            string path = Folder + FileName(id);
            s = Resources.Load<Sprite>(path);
            if (s == null)
            {
                // imported as a plain texture (importer not run yet): wrap it
                var tex = Resources.Load<Texture2D>(path);
                if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100);
            }
            if (s == null)
            {
                Log.Warn("ui", "missing icon " + id + " (Resources/" + path + ".png)");
                s = UiSprites.Circle;
            }
            return cache[id] = s;
        }

        /// <summary>True when the icon's PNG loads (tests).</summary>
        public static bool Exists(UiIcon id) =>
            Resources.Load<Sprite>(Folder + FileName(id)) != null || Resources.Load<Texture2D>(Folder + FileName(id)) != null;
    }
}
