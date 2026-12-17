namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Overrides one external-tool search without changing shared settings or process environment.</summary>
public sealed record ExternalToolSearchOptions
{
    /// <summary>Gets the authoritative CLI path, or null to consult shared settings.</summary>
    /// <remarks>A provided empty, relative, missing, or unsuitable path is an error and never enables fallback.</remarks>
    public string? ExplicitPath { get; init; }

    /// <summary>Gets whether fully qualified entries in PATH are searched.</summary>
    public bool SearchPath { get; init; } = true;

    /// <summary>Gets a deterministic PATH value, or null to read the process environment.</summary>
    /// <remarks>Empty and relative segments are ignored with evidence; the working directory is never implicitly added.</remarks>
    public string? PathVariable { get; init; }

    /// <summary>Gets replacement install directories, or null to use the descriptor's directories.</summary>
    public IReadOnlyList<string>? KnownInstallDirectories { get; init; }
}
