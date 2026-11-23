namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Describes an external executable without depending on a particular application or media format.</summary>
public sealed record ExternalToolDescriptor
{
    /// <summary>Creates a descriptor using the shared settings key and executable names for the current platform.</summary>
    /// <param name="toolId">The lowercase tool identifier used by the shared settings store.</param>
    /// <param name="displayName">The name used in diagnostics.</param>
    /// <param name="executableNames">Plain file names, searched in the supplied order.</param>
    public ExternalToolDescriptor(string toolId, string displayName, IReadOnlyList<string> executableNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(executableNames);
        if (toolId[0] is < 'a' or > 'z' || toolId.Any(character =>
                character is not (>= 'a' and <= 'z') and not (>= '0' and <= '9') and not '.' and not '-' and not '_'))
        {
            throw new ArgumentException("The tool identifier must use the shared settings key syntax.", nameof(toolId));
        }

        if (executableNames.Count is < 1 or > 16 || executableNames.Any(name => string.IsNullOrWhiteSpace(name) ||
                name.Length > 255 || name is "." or ".." || name.IndexOfAny(['/', '\\', ':', '\0']) >= 0))
        {
            throw new ArgumentException("Provide 1 to 16 plain executable file names, each at most 255 characters.",
                nameof(executableNames));
        }

        ToolId = toolId;
        DisplayName = displayName;
        ExecutableNames = Array.AsReadOnly(executableNames.ToArray());
    }

    /// <summary>Gets the machine-shared settings key.</summary>
    public string ToolId { get; }

    /// <summary>Gets the name used in diagnostics.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the executable names searched within each candidate directory.</summary>
    public IReadOnlyList<string> ExecutableNames { get; }

    /// <summary>Gets whether an explicit or saved path may name a directory containing an executable.</summary>
    public bool AllowDirectoryPath { get; init; }

    /// <summary>Gets the minimum accepted metadata version, or null when no minimum is required.</summary>
    /// <remarks>A minimum requires a non-None version reader. Versions are installation metadata, not runtime proof.</remarks>
    public Version? MinimumVersion { get; init; }

    /// <summary>Gets the metadata reader; None performs executable discovery only.</summary>
    public ExternalToolVersionReaderProfile VersionReaderProfile { get; init; }

    /// <summary>Gets up to 256 fully qualified install directories searched after PATH, in caller-supplied order.</summary>
    /// <remarks>Callers supply platform installation conventions. No application-local bundled directory is added.</remarks>
    public IReadOnlyList<string> KnownInstallDirectories { get; init; } = [];
}
