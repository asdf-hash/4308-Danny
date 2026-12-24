using System;

namespace SkiSafe
{
    /// <summary>
    /// A grown-up's cloud account used to back up the save code. Callbacks run on the main thread:
    /// (ok, message) where message is an error text when not ok (Download: the save code when ok).
    /// </summary>
    public interface ICloudAccount
    {
        bool IsAvailable { get; }
        bool IsSignedIn { get; }
        string Email { get; }
        void SignIn(string email, string password, Action<bool, string> done);
        void CreateAccount(string email, string password, Action<bool, string> done);
        void SendPasswordReset(string email, Action<bool, string> done);
        void SignOut();
        /// <summary>Deletes the online backup, then the account itself, and signs out. Needs the password: Firebase refuses to delete on an old sign-in.</summary>
        void DeleteAccount(string password, Action<bool, string> done);
        void Upload(string saveCode, Action<bool, string> done);
        void Download(Action<bool, string> done);
    }
}
