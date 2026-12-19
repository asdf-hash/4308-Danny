namespace SkiSafe
{
    /// <summary>Holder for the active cloud backend. Defaults to <see cref="NullCloudAccount"/>; a platform assembly replaces it at startup.</summary>
    public static class CloudAccount
    {
        static ICloudAccount current;

        public static ICloudAccount Current
        {
            get => current ??= new NullCloudAccount();
            set => current = value;
        }

        /// <summary>Settings shows the Cloud save row only when this is true.</summary>
        public static bool ShowSettingsRow => Current != null && Current.IsAvailable;
    }
}
