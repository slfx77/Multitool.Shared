// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Supplies a continuous piecewise cubic reference and separate source-arithmetic allowances for quaternion
///     conversion.
/// </summary>
/// <remarks>
///     Reference spans meet continuously at their exact boundaries and hold their endpoint values outside
///     the timeline. Arithmetic allowances cover every source span and endpoint hold; they are not polynomial
///     control uncertainty and must not shrink during subdivision or contribute to reference angular speed.
/// </remarks>
internal interface IModelGltfQuaternionCurve
{
    /// <summary>The positive number of original reference spans, before adaptive subdivision.</summary>
    int SpanCount { get; }

    /// <summary>The exact finite nonnegative first source time.</summary>
    float StartSeconds { get; }

    /// <summary>The exact finite last source time, strictly after the first.</summary>
    float StopSeconds { get; }

    /// <summary>
    ///     A finite nonnegative global Euclidean radius between raw runtime components and the reference,
    ///     including source time-mapping arithmetic; zero supplies no additional runtime-rounding certificate.
    /// </summary>
    double SourceRoundingRadius { get; }

    /// <summary>A finite nonnegative global SO(3) angular allowance in radians for subsequent runtime normalization.</summary>
    double NormalizedRoundingErrorRadians { get; }

    /// <summary>Encloses four key-major XYZW cubic Bernstein controls for one exact-real reference span.</summary>
    /// <param name="span">The zero-based reference span.</param>
    /// <param name="controls">Storage for sixteen interval-enclosed components, excluding source rounding allowances.</param>
    /// <param name="cancellationToken">Cancels source extraction before publication.</param>
    void ReadControls(int span, Span<SceneClockInterval> controls, CancellationToken cancellationToken);

    /// <summary>Encloses an original exact source boundary without accumulating rounded time steps.</summary>
    /// <param name="index">A boundary from zero through <see cref="SpanCount" /> inclusive.</param>
    /// <returns>The exact-real source-time enclosure; outer boundaries equal the declared Float32 endpoints.</returns>
    SceneClockInterval Boundary(int index);
}
