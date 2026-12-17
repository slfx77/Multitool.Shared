namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Describes a writer's handling of one feature instance; pending work has no outcome yet.</summary>
public enum ModelFidelityOutcome
{
    /// <summary>Source bits or a standard carrier with identical semantics are retained.</summary>
    Exact,

    /// <summary>A lossless representation change, with any derived rounding stated on the row.</summary>
    Converted,

    /// <summary>A measured change within the row's declared domain and error bound.</summary>
    Approximated,

    /// <summary>No suitable representation exists or the approximation exceeds its declared bound.</summary>
    Degraded,

    /// <summary>Nonvisual data is carried only as metadata.</summary>
    Metadata,

    /// <summary>The feature is not carried; the row must name the reason.</summary>
    Dropped
}
