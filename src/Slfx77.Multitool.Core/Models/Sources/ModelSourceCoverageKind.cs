namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Classifies each independently declared source element exactly once.</summary>
public enum ModelSourceCoverageKind
{
    /// <summary>The element's semantics are represented in typed model state; native state may also retain its raw form.</summary>
    Typed,

    /// <summary>The element is retained only as native state, with a required explanation.</summary>
    NativeOnly,

    /// <summary>The element is omitted from the document, with a required explanation.</summary>
    Dropped
}
