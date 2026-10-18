namespace Slfx77.Multitool.Core.Models;

/// <summary>Classifies an adapter observation for presentation, without changing rendering capability admission.</summary>
public enum SceneDiagnosticSeverity
{
    /// <summary>Source facts or interpretation notes that do not themselves declare omitted content.</summary>
    Information,

    /// <summary>An actual source limitation, omission or fallback that requires attention.</summary>
    Warning,

    /// <summary>A reported source or processing failure retained alongside the available scene.</summary>
    Error
}
