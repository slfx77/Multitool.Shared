namespace Slfx77.Multitool.Core.Models;

/// <summary>Selects the component expression used by an affine blend factor.</summary>
/// <remarks>
///     Colors retain their supplied numeric domain. This vocabulary does not apply gamma conversion,
///     premultiplication, fixed-point quantization, or an implicit clamp.
/// </remarks>
public enum SceneBlendInput
{
    /// <summary>Zero in every component, leaving only the factor's constant.</summary>
    Zero,

    /// <summary>The source color, including its alpha component.</summary>
    SourceColor,

    /// <summary>The destination color, including its alpha component.</summary>
    DestinationColor,

    /// <summary>The source alpha replicated to every component.</summary>
    SourceAlpha,

    /// <summary>The destination alpha replicated to every component.</summary>
    DestinationAlpha,

    /// <summary>RGB is min(source alpha, 1 - destination alpha); alpha is one.</summary>
    SourceAlphaSaturate
}
