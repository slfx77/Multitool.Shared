namespace Slfx77.Multitool.Media.Models;

/// <summary>The deterministic first normal-preparation outcome for one complete draw instance.</summary>
public enum SceneNormalStatus
{
    /// <summary>Every referenced vertex has a defined transformed normal.</summary>
    Defined,

    /// <summary>An explicitly unlit material bypassed normal transformation.</summary>
    Unlit,

    /// <summary>A referenced vertex has a singular blended or rigid linear map.</summary>
    SingularMap,

    /// <summary>A referenced map failed the caller's reciprocal-condition policy.</summary>
    IllConditionedMap,

    /// <summary>A referenced map or transformed normal could not yield a finite nonzero direction.</summary>
    UndefinedNormalVector,

    /// <summary>Flat shading requires normals derived from each posed triangle; authored normal and tangent buffers are zero.</summary>
    SurfaceDerived,

    /// <summary>The explicit source skin policy has no qualified authored tangent-basis arithmetic.</summary>
    UnsupportedSourceTangents,

    /// <summary>A camera-affected palette has no qualified lowering for the explicit source skin policy.</summary>
    UnsupportedSourcePresentation
}
