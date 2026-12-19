using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Loads and saves all kid profiles as one JSON file (<c>profiles.json</c>) in a folder,
    /// by default <see cref="Application.persistentDataPath"/>. Saves go to a temp file first and keep a
    /// <c>.bak</c>; a corrupt file falls back to the backup, then to an empty save (kept as <c>.corrupt</c>).
    /// On WebGL every save is flushed to IndexedDB.
    /// </summary>
    public class ProfileStore
    {
        public const string FileName = "profiles.json";
        public const int MaxProfiles = 6;
        const string Area = "profile";

        static ProfileStore defaultStore;

        /// <summary>The device's store, loaded on first use.</summary>
        public static ProfileStore Default
        {
            get
            {
                if (defaultStore == null) { defaultStore = new ProfileStore(Application.persistentDataPath); defaultStore.Load(); }
                return defaultStore;
            }
        }

        public static bool HasDefault => defaultStore != null;

        public readonly string Folder;
        public string FilePath => Path.Combine(Folder, FileName);
        public SaveFile Data { get; private set; } = new SaveFile();
        public IReadOnlyList<ProfileData> Profiles => Data.profiles;
        public ProfileData Active => Data.Find(Data.activeId);
        public bool IsFull => Data.profiles.Count >= MaxProfiles;

        /// <summary>Raised after any change that was saved (create, remove, switch, import, explicit Save).</summary>
        public event Action Changed;

        public ProfileStore(string folder) { Folder = folder; }

        public void Load()
        {
            var main = TryRead(FilePath);
            if (main == null && File.Exists(FilePath))
            {
                Log.Warn(Area, "save file unreadable, kept as .corrupt, trying .bak");
                try { File.Copy(FilePath, FilePath + ".corrupt", true); } catch (Exception e) { Log.Warn(Area, e.Message); }
            }
            Data = main ?? TryRead(FilePath + ".bak") ?? new SaveFile();
            Data.Sanitize();
            Log.Info(Area, "loaded " + Data.profiles.Count + " profile(s), active=" + (Data.activeId ?? "none") + " from " + FilePath);
        }

        static SaveFile TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                var f = JsonUtility.FromJson<SaveFile>(json);
                return f != null && f.profiles != null ? f : null;
            }
            catch (Exception) { return null; }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data));
                if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".bak", true);
                File.Copy(tmp, FilePath, true);
                File.Delete(tmp);
                WebGLStorage.Flush();
                Log.Info(Area, "saved " + Data.profiles.Count + " profile(s)");
            }
            catch (Exception e)
            {
                Log.Error(Area, "save failed: " + e.Message);
            }
            Changed?.Invoke();
        }

        public bool IsAvatarTaken(ProfileAvatar avatar)
        {
            foreach (var p in Data.profiles) if (p.avatar.Equals(avatar)) return true;
            return false;
        }

        /// <summary>Adds a profile, makes it active and saves. Null if the avatar is taken, invalid, or the store is full.</summary>
        public ProfileData Create(ProfileAvatar avatar, AgeTier tier, Lang lang = Lang.En)
        {
            if (!avatar.IsValid) { Log.Warn(Area, "invalid avatar " + avatar); return null; }
            if (IsAvatarTaken(avatar)) { Log.Warn(Area, "avatar taken " + avatar); return null; }
            if (IsFull) { Log.Warn(Area, "max " + MaxProfiles + " profiles"); return null; }
            var p = ProfileData.Create(avatar, tier, lang);
            Data.profiles.Add(p);
            string prev = Data.activeId;
            Data.activeId = p.id;
            Log.Info(Area, "created " + p.id + " avatar=" + avatar + " tier=" + tier);
            Log.State(Area + ".active", prev ?? "none", p.id);
            Save();
            return p;
        }

        public bool SetActive(string id)
        {
            if (Data.Find(id) == null) return false;
            if (Data.activeId == id) return true;
            Log.State(Area + ".active", Data.activeId ?? "none", id);
            Data.activeId = id;
            Save();
            return true;
        }

        public bool Remove(string id)
        {
            var p = Data.Find(id);
            if (p == null) return false;
            Data.profiles.Remove(p);
            Log.Info(Area, "removed " + id);
            if (Data.activeId == id)
            {
                string next = Data.profiles.Count > 0 ? Data.profiles[0].id : null;
                Log.State(Area + ".active", id, next ?? "none");
                Data.activeId = next;
            }
            Save();
            return true;
        }

        /// <summary>Manual save code: the PIN travels with it, the account fields never do.</summary>
        public string ExportCode() => SaveCode.Encode(SaveCode.Strip(Data, false));

        /// <summary>Cloud backup: no PIN, no account fields.</summary>
        public string ExportCloudCode() => SaveCode.Encode(SaveCode.Strip(Data, true));

        /// <summary>
        /// Replaces every profile on this device with the ones in the code, then saves. The device's own account fields
        /// are always kept; <paramref name="keepPin"/> also keeps its PIN (cloud restore).
        /// </summary>
        public bool ImportCode(string code, out string error, bool keepPin = false)
        {
            if (!SaveCode.TryDecode(code, out var file, out error))
            {
                Log.Warn(Area, "import rejected: " + error);
                return false;
            }
            var old = Data;
            if (old != null)
            {
                file.parentMode = old.parentMode;
                file.parentEmail = old.parentEmail;
                file.parentPwHash = old.parentPwHash;
                file.parentPwSalt = old.parentPwSalt;
                if (keepPin) { file.parentPinHash = old.parentPinHash; file.parentPinSalt = old.parentPinSalt; }
            }
            Data = file;
            Log.Info(Area, "imported " + file.profiles.Count + " profile(s)");
            Save();
            return true;
        }
    }
}
