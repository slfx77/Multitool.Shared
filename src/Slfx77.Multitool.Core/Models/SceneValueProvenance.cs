namespace Slfx77.Multitool.Core.Models;

/// <summary>Describes the evidence supporting a scene value without changing that value's source representation.</summary>
public enum SceneValueProvenance
{
    /// <summary>No verified source interpretation is available; a fallback value is not an authored fact.</summary>
    Unknown = 0,

    /// <summary>The value is explicitly stored in the source data.</summary>
    Authored = 1,

    /// <summary>The interpretation was established by examining the source implementation or its documented behavior.</summary>
    ReverseEngineered = 2,

    /// <summary>The value is a stated working assumption that still requires confirmation.</summary>
    Assumed = 3
}
