// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds point displacement under the supplying certificate's declared source and destination arithmetic.</summary>
/// <remarks>
///     Components and displacement use the supplied comparison-space units. The creating certificate establishes the
///     exact local position or box, hierarchy, optional skinning and arithmetic profiles. This result does not itself
///     qualify an engine's kernel, morphs, vertex decoding, normals, constraints or pixel fidelity. Source point rounding
///     occurs in document space before ideal output conversion. A stored-source certificate may use the actual source
///     point as its reference with zero source arithmetic error; destination errors then include its complete difference
///     from that reference. A rigid or generic skin certificate retains its own declared reference and error split.
/// </remarks>
public sealed class SceneHierarchyPositionError
{
    /// <summary>Publishes the original source-plus-destination displacement evidence without a separate comparison.</summary>
    /// <param name="reference">Three exact-real comparison-space position enclosures.</param>
    /// <param name="source">Complete source arithmetic errors relative to that reference.</param>
    /// <param name="destination">Complete destination errors relative to the same reference.</param>
    /// <exception cref="NotSupportedException">A combined axis or Euclidean bound is not finite.</exception>
    internal SceneHierarchyPositionError(SceneClockInterval[] reference, double[] source, double[] destination)
        : this(reference, source, destination, null)
    {
    }

    /// <summary>Publishes completed private axis evidence and an outward Euclidean displacement bound.</summary>
    /// <param name="reference">Three exact-real comparison-space position enclosures.</param>
    /// <param name="source">Source point and hierarchy arithmetic errors after ideal output conversion.</param>
    /// <param name="destination">Destination conversion, hierarchy and point arithmetic errors.</param>
    /// <param name="comparisonAxisBounds">
    ///     Optional independently proved actual source-to-destination displacement bounds, in
    ///     the same space and phase.
    /// </param>
    /// <exception cref="ArgumentException">Optional comparison evidence is not three finite nonnegative axis bounds.</exception>
    /// <exception cref="NotSupportedException">A combined axis or Euclidean bound is not finite.</exception>
    internal SceneHierarchyPositionError(SceneClockInterval[] reference, double[] source, double[] destination,
        double[]? comparisonAxisBounds)
    {
        if (comparisonAxisBounds is not null && (comparisonAxisBounds.Length != 3 ||
                                                 comparisonAxisBounds.Any(static value =>
                                                     !double.IsFinite(value) || value < 0)))
        {
            throw new ArgumentException("Comparison evidence must contain three finite nonnegative axis bounds.",
                nameof(comparisonAxisBounds));
        }

        var combined = new double[3];
        var originalMaximum = 0d;
        for (var axis = 0; axis < 3; axis++)
        {
            combined[axis] = SceneHierarchyArithmetic.Sum(source[axis], destination[axis]);
            if (!double.IsFinite(combined[axis]) || combined[axis] < 0)
            {
                throw new NotSupportedException("Rigid position displacement has no finite axis bound.");
            }

            originalMaximum = Math.Max(originalMaximum, combined[axis]);
        }

        if (comparisonAxisBounds is not null)
        {
            // Independent tighter evidence does not bypass the original finite displacement admission.
            _ = EuclideanBound(combined, originalMaximum);
            for (var axis = 0; axis < combined.Length; axis++)
            {
                combined[axis] = Math.Min(combined[axis], comparisonAxisBounds[axis]);
            }
        }

        for (var axis = 0; axis < combined.Length; axis++)
        {
            MaximumAbsoluteAxisError = Math.Max(MaximumAbsoluteAxisError, combined[axis]);
        }

        ReferencePosition = Array.AsReadOnly(reference);
        SourceArithmeticErrors = Array.AsReadOnly(source);
        DestinationErrors = Array.AsReadOnly(destination);
        MaximumAbsoluteAxisErrors = Array.AsReadOnly(combined);
        MaximumEuclideanDisplacement = EuclideanBound(combined, MaximumAbsoluteAxisError);
    }

    /// <summary>Three exact-real position enclosures in comparison-space X, Y, Z order.</summary>
    public IReadOnlyList<SceneClockInterval> ReferencePosition { get; }

    /// <summary>Source hierarchy and point arithmetic versus the common reference, after ideal output conversion.</summary>
    public IReadOnlyList<double> SourceArithmeticErrors { get; }

    /// <summary>Destination conversion, hierarchy and point arithmetic versus the same reference.</summary>
    public IReadOnlyList<double> DestinationErrors { get; }

    /// <summary>
    ///     Three outward bounds on actual coordinate differences. Independent runtime comparison may tighten
    ///     the source-plus-destination sum without changing either reference-relative error array.
    /// </summary>
    public IReadOnlyList<double> MaximumAbsoluteAxisErrors { get; }

    /// <summary>The maximum of the three absolute coordinate-error bounds.</summary>
    public double MaximumAbsoluteAxisError { get; }

    /// <summary>The outward Euclidean displacement bound in the hierarchy's comparison-space units.</summary>
    public double MaximumEuclideanDisplacement { get; }

    /// <summary>Bounds the vector norm without overflowing intermediate squares of finite large axis bounds.</summary>
    /// <param name="errors">Three nonnegative finite axis bounds.</param>
    /// <param name="scale">Their maximum, used only for exact-real rescaling.</param>
    /// <returns>An outward finite norm bound, including exact zero when all errors are zero.</returns>
    private static double EuclideanBound(IReadOnlyList<double> errors, double scale)
    {
        if (scale <= 0)
        {
            return 0;
        }

        var sum = SceneClockInterval.Exact(0);
        foreach (var error in errors)
        {
            sum += (SceneClockInterval.Exact(error) / SceneClockInterval.Exact(scale)).Square();
        }

        var result = (sum.Sqrt() * SceneClockInterval.Exact(scale)).High;
        if (!double.IsFinite(result))
        {
            throw new NotSupportedException("Rigid position displacement has no finite Euclidean bound.");
        }

        return result;
    }
}
