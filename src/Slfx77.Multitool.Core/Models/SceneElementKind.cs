namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies an indexed domain in a model without using display names or application record types.</summary>
public enum SceneElementKind
{
    /// <summary>The complete document.</summary>
    Document,

    /// <summary>An entry in the document's scene definitions.</summary>
    Scene,

    /// <summary>An entry in the document's nodes.</summary>
    Node,

    /// <summary>An entry in the document's reusable meshes.</summary>
    Mesh,

    /// <summary>A primitive within one mesh.</summary>
    Primitive,

    /// <summary>An entry in the document's materials.</summary>
    Material,

    /// <summary>An entry in the document's images.</summary>
    Image,

    /// <summary>An entry in the document's samplers.</summary>
    Sampler,

    /// <summary>An entry in the document's skin palettes.</summary>
    Skin,

    /// <summary>An entry in the document's animation clips.</summary>
    Animation,

    /// <summary>A morph target within one mesh primitive.</summary>
    MorphTarget,

    /// <summary>An entry in the document's original color palettes, independent of skin joint palettes.</summary>
    Palette,

    /// <summary>An entry in the document's authored camera definitions, independent of viewer state.</summary>
    Camera
}
