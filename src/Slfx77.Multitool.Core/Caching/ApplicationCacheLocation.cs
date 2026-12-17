namespace Slfx77.Multitool.Core.Caching;

/// <summary>Resolves platform per-user cache paths without creating storage or owning application state.</summary>
public static class ApplicationCacheLocation
{
    /// <summary>Rejects identifiers that could redirect, alias or prevent creation of a child directory.</summary>
    /// <param name="applicationId">The exact machine identifier, never a localized display name.</param>
    /// <exception cref="ArgumentException">The identifier is empty, unsafe, too long or a reserved device name.</exception>
    public static void ValidateApplicationId(string applicationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        const string initial = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        if (applicationId.Length > 64 || !initial.Contains(applicationId[0], StringComparison.Ordinal) ||
            applicationId.AsSpan().IndexOfAnyExcept((initial + "-_").AsSpan()) >= 0)
        {
            throw new ArgumentException(
                "Application cache identities require 1 to 64 ASCII letters, digits, hyphens or underscores, beginning with a letter or digit.",
                nameof(applicationId));
        }

        var upper = applicationId.ToUpperInvariant();
        if (upper is "CON" or "PRN" or "AUX" or "NUL" ||
            (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) ||
                                   upper.StartsWith("LPT", StringComparison.Ordinal)) &&
             upper[3] is >= '1' and <= '9'))
        {
            throw new ArgumentException("Application cache identities cannot use reserved device names.",
                nameof(applicationId));
        }
    }

    /// <summary>Locates application cache data using the platform's per-user cache convention.</summary>
    /// <param name="applicationId">A stable application identifier validated without file access.</param>
    /// <param name="category">A stable cache category using the same safe identifier rules.</param>
    /// <returns>An absolute dedicated path without performing a filesystem operation.</returns>
    /// <exception cref="IOException">The runtime supplies no usable per-user directory.</exception>
    public static string GetDirectory(string applicationId, string category)
    {
        ValidateApplicationId(applicationId);
        ValidateApplicationId(category);
        string root;
        if (OperatingSystem.IsWindows())
        {
            root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
        else if (OperatingSystem.IsMacOS())
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Caches");
        }
        else
        {
            var configured = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            root = !string.IsNullOrWhiteSpace(configured) && Path.IsPathFullyQualified(configured)
                ? configured
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache");
        }

        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
        {
            throw new IOException("No per-user application cache directory is available.");
        }

        return Path.Combine(root, "Slfx77", applicationId, category);
    }
}
