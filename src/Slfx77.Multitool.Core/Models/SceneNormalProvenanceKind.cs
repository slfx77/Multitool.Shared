namespace Slfx77.Multitool.Core.Models;

/// <summary>Distinguishes original normal directions from explicitly derived shading.</summary>
public enum SceneNormalProvenanceKind
{
    /// <summary>The source stores the retained normal directions.</summary>
    Authored = 0,

    /// <summary>The reader generated smooth directions using an identified rule.</summary>
    DerivedSmooth,

    /// <summary>The surface uses geometric flat normals.</summary>
    Flat
}
