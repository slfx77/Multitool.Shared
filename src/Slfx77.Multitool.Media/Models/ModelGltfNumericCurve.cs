// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Borrows one immutable numeric key sequence without assigning node, morph or rotation semantics.</summary>
/// <remarks>
///     The owner must keep both lists unchanged for this view's lifetime. Values are key-major,
///     with incoming/value/outgoing component vectors for CUBICSPLINE. Width four is ordinary numeric data.
///     Width may exceed four for packed output; each consumer admits its own input width and time domain.
/// </remarks>
internal sealed class ModelGltfNumericCurve
{
    /// <summary>Retains already owned buffers without copying, normalizing or applying clocks.</summary>
    /// <param name="times">Borrowed immutable key times in seconds.</param>
    /// <param name="values">Borrowed immutable numeric values and optional cubic derivatives.</param>
    /// <param name="width">The positive complete component count at each key.</param>
    /// <param name="interpolation">The explicit numeric interpolation policy.</param>
    internal ModelGltfNumericCurve(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        Times = times;
        Values = values;
        Width = width;
        Interpolation = interpolation;
    }

    /// <summary>The borrowed immutable key times, with no implicit wrapping or retiming.</summary>
    internal IReadOnlyList<float> Times { get; }

    /// <summary>The borrowed key-major numeric payload, including cubic tangent vectors when declared.</summary>
    internal IReadOnlyList<float> Values { get; }

    /// <summary>The complete component count, independent of target or quaternion interpretation.</summary>
    internal int Width { get; }

    /// <summary>The declared interpolation policy, which packing validates before use.</summary>
    internal SceneInterpolation Interpolation { get; }
}
