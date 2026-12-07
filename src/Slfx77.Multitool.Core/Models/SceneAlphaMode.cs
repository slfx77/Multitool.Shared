namespace Slfx77.Multitool.Core.Models;

/// <summary>Portable alpha behavior already selected by the adapter.</summary>
public enum SceneAlphaMode
{
    /// <summary>Alpha does not affect visibility.</summary>
    Opaque,

    /// <summary>Alpha is tested against the material cutoff.</summary>
    Mask,

    /// <summary>Standard source-alpha blending.</summary>
    Blend,

    /// <summary>Adds nonpremultiplied source RGB multiplied by source alpha to destination RGB, and adds both alpha values.</summary>
    /// <remarks>
    ///     This depth-tested effect does not write depth and follows ordinary transparent draws.
    ///     RGB uses source-alpha/one factors; alpha uses one/one, both with addition. Standard glTF BLEND is only an
    ///     interchange fallback; exact rendering requires the retained additive presentation metadata.
    /// </remarks>
    Additive,

    /// <summary>
    ///     Subtracts nonpremultiplied source RGB multiplied by source alpha from destination RGB, and keeps destination
    ///     alpha.
    /// </summary>
    /// <remarks>
    ///     This depth-tested effect does not write depth and is drawn with the transparent draws. RGB uses source-alpha/one
    ///     factors with reverse subtraction (destination minus source), clamped by the target; alpha uses zero/one with
    ///     addition. Standard glTF BLEND is only an interchange fallback; exact rendering requires the retained subtractive
    ///     presentation metadata.
    /// </remarks>
    Subtractive
}
