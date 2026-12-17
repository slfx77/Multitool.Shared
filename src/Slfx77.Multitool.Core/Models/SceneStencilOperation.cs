namespace Slfx77.Multitool.Core.Models;

/// <summary>Names an update to the stored stencil value before the write mask is applied.</summary>
/// <remarks>
///     The admitted stencil surface's bit width defines inversion, saturation and wrapping.
///     Numeric enum values are not identifiers from a source format or a graphics API.
/// </remarks>
public enum SceneStencilOperation
{
    /// <summary>Retain the stored value.</summary>
    Keep,

    /// <summary>Replace the value with zero.</summary>
    Zero,

    /// <summary>Replace the value with the stencil reference.</summary>
    Replace,

    /// <summary>Increment the value, saturating at the maximum representable stencil value.</summary>
    IncrementSaturate,

    /// <summary>Decrement the value, saturating at zero.</summary>
    DecrementSaturate,

    /// <summary>Invert the bits within the admitted stencil surface's bit width.</summary>
    Invert,

    /// <summary>Increment the value, wrapping the maximum value to zero.</summary>
    IncrementWrap,

    /// <summary>Decrement the value, wrapping zero to the maximum value.</summary>
    DecrementWrap
}
