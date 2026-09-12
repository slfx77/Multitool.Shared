namespace Slfx77.Multitool.DevTools;

/// <summary>Declares an ordered source layering, its scope, and its recorded allowances.</summary>
/// <remarks>
///     <see cref="Layers" /> is ordered from the most general layer to the most specific: a media category is
///     depended upon by a format, which is depended upon by a game adapter. A dependency that runs the other way
///     — a lower rank reaching a higher one — is the violation this policy exists to name.
/// </remarks>
public sealed record LayeringPolicy
{
    /// <summary>Gets the supported policy schema revision.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets the patterns this layering governs; an empty scope governs every analyzed file.</summary>
    public string[] Scope { get; init; } = [];

    /// <summary>Gets the layers in dependency order, most general first.</summary>
    public LayerRule[] Layers { get; init; } = [];

    /// <summary>Gets the dependencies permitted despite the layering, each with its recorded reason.</summary>
    public LayerAllowance[] Allowances { get; init; } = [];

    /// <summary>Gets whether a scoped file matching no layer is a failure rather than a reported gap.</summary>
    public bool RequireEveryScopedFileClassified { get; init; }
}
