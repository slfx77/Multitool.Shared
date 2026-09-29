namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Captures bounded directory metadata so independent resource-directory changes invalidate cached versions.</summary>
/// <param name="Directories">The sorted numeric version directories.</param>
/// <param name="Dependency">The stable description of the directories and executable link target.</param>
/// <param name="Problem">An enumeration or bound failure, or null.</param>
internal sealed record ExternalToolVersionDirectorySnapshot(
    IReadOnlyList<string> Directories,
    string Dependency,
    string? Problem);
