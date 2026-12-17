namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Describes registry-wide recognition without silently resolving competing readers.</summary>
public enum ModelSourceSelectionKind
{
    /// <summary>No registered reader recognized model content.</summary>
    NotAModel,

    /// <summary>Exactly one reader recognized and supports the content.</summary>
    Supported,

    /// <summary>Exactly one reader recognized the content but explicitly declined it.</summary>
    Unsupported,

    /// <summary>Multiple readers recognized content; explicit resolution is required before reading.</summary>
    Ambiguous
}
