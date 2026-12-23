using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The project id and web key from Firebase's own <c>StreamingAssets/google-services-desktop.json</c> (git-ignored, shipped
    /// inside the build). An optional <c>"emulator": {"auth": "localhost:9099", "firestore": "localhost:8080"}</c> block sends
    /// everything to a local Firebase emulator instead (tests).
    /// </summary>
    public sealed class FirebaseWebConfig
    {
        public const string FileName = "google-services-desktop.json";

        public string ProjectId, ApiKey, AuthEmulator, FirestoreEmulator;

        public string AuthBase => string.IsNullOrEmpty(AuthEmulator) ? "https://" : "http://" + AuthEmulator + "/";
        public string FirestoreBase => string.IsNullOrEmpty(FirestoreEmulator) ? "https://firestore.googleapis.com" : "http://" + FirestoreEmulator;

        public string AccountUrl(string method) => AuthBase + "identitytoolkit.googleapis.com/v1/accounts:" + method + "?key=" + ApiKey;
        public string TokenUrl => AuthBase + "securetoken.googleapis.com/v1/token?key=" + ApiKey;
        public string UserDocUrl(string uid) => FirestoreBase + "/v1/projects/" + ProjectId + "/databases/(default)/documents/users/" + Uri.EscapeDataString(uid);

        /// <summary>Null when the file is missing, broken or has no key.</summary>
        public static FirebaseWebConfig Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var f = JsonUtility.FromJson<GoogleServices>(json);
                if (f?.project_info == null || f.client == null || f.client.Length == 0 || f.client[0].api_key == null || f.client[0].api_key.Length == 0) return null;
                var c = new FirebaseWebConfig { ProjectId = f.project_info.project_id, ApiKey = f.client[0].api_key[0].current_key };
                if (f.emulator != null) { c.AuthEmulator = f.emulator.auth; c.FirestoreEmulator = f.emulator.firestore; }
                return string.IsNullOrEmpty(c.ProjectId) || string.IsNullOrEmpty(c.ApiKey) ? null : c;
            }
            catch (ArgumentException) { return null; }
        }

#pragma warning disable 0649   // filled by JsonUtility
        [Serializable] class GoogleServices { public Project project_info; public Client[] client; public Emulator emulator; }
        [Serializable] class Project { public string project_id; }
        [Serializable] class Client { public Key[] api_key; }
        [Serializable] class Key { public string current_key; }
        [Serializable] class Emulator { public string auth, firestore; }
#pragma warning restore 0649
    }
}
