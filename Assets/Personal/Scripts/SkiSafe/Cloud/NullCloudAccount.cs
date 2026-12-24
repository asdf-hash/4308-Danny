using System;

namespace SkiSafe
{
    /// <summary>No cloud backend on this platform / build: unavailable, every call fails.</summary>
    public sealed class NullCloudAccount : ICloudAccount
    {
        const string Unavailable = "unavailable";
        public bool IsAvailable => false;
        public bool IsSignedIn => false;
        public string Email => "";
        public void SignIn(string email, string password, Action<bool, string> done) => done?.Invoke(false, Unavailable);
        public void CreateAccount(string email, string password, Action<bool, string> done) => done?.Invoke(false, Unavailable);
        public void SendPasswordReset(string email, Action<bool, string> done) => done?.Invoke(false, Unavailable);
        public void SignOut() { }
        public void DeleteAccount(string password, Action<bool, string> done) => done?.Invoke(false, Unavailable);
        public void Upload(string saveCode, Action<bool, string> done) => done?.Invoke(false, Unavailable);
        public void Download(Action<bool, string> done) => done?.Invoke(false, Unavailable);
    }
}
