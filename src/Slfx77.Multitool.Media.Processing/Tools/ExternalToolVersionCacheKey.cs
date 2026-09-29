namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Separates executable identities, reader profiles, and adjacent metadata dependencies in the bounded cache.</summary>
/// <param name="Path">The normalized executable path, with Windows casing normalized.</param>
/// <param name="Length">The executable length.</param>
/// <param name="LastWriteTicks">The executable's last modification time in UTC ticks.</param>
/// <param name="Profile">The requested reader profile.</param>
/// <param name="Dependency">The adjacent metadata snapshot, if that reader uses one.</param>
internal readonly record struct ExternalToolVersionCacheKey(
    string Path,
    long Length,
    long LastWriteTicks,
    ExternalToolVersionReaderProfile Profile,
    string Dependency);
