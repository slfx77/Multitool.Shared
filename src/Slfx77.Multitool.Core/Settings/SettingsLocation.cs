namespace Slfx77.Multitool.Core.Settings;

/// <summary>Locates per-user configuration on each supported operating system.</summary>
public static class SettingsLocation
{
    /// <summary>Returns the default preferences path without creating directories.</summary>
    /// <param name="applicationId">A single directory-safe application identifier.</param>
    /// <returns>The platform-appropriate preferences file path.</returns>
    public static string ForApplication(string applicationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        if (applicationId is "." or ".." || applicationId.IndexOfAny(['/', '\\', ':', '\0']) >= 0 ||
            applicationId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("The application identifier must be one directory name.",
                nameof(applicationId));
        }

        string root;
        if (OperatingSystem.IsWindows())
        {
            root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
        else if (OperatingSystem.IsMacOS())
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library",
                "Application Support");
        }
        else
        {
            var configured = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            root = !string.IsNullOrEmpty(configured) && Path.IsPathFullyQualified(configured)
                ? configured
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        if (string.IsNullOrEmpty(root))
        {
            throw new InvalidOperationException("A user configuration directory is unavailable.");
        }

        return Path.Combine(root, applicationId, "preferences.json");
    }
}
