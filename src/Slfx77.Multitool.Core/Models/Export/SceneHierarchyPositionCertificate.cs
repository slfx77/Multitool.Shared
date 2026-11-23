// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Extends supplied hierarchy evidence to one rigid Float32 position under an explicit point-arithmetic profile.</summary>
/// <remarks>
///     Both point evaluations use the existing conservative binary32 dot-product profile: round-to-nearest multiplication
///     and addition, arbitrary association or fused subsets, and optional denormal input/output flushing. The source's
///     already-qualified parent arithmetic, including Granny1Pc53, remains in its document-world errors; no different
///     parent policy is substituted. This point profile is a caller premise, not new evidence about an engine's vertex
///     kernel. The same exact stored input position is used on both sides. Skinning, morphs, input-coordinate conversion,
///     inverse binds, normals, constraints and pixel effects require their own evidence. Optional point contraction
///     takes O(depth) work, capped at 256 hierarchy nodes, with O(1) auxiliary storage and no vertex cache.
/// </remarks>
public static class SceneHierarchyPositionCertificate
{
    /// <summary>
    ///     Bounds rounded source world-point evaluation followed by ideal output conversion against the actual
    ///     destination point.
    /// </summary>
    /// <param name="hierarchy">Completed node evidence for the common source and destination parameter window.</param>
    /// <param name="position">The same finite exact Float32 local vertex position used by both executions.</param>
    /// <param name="output">The ideal output context used by the hierarchy certificate; null means document-space comparison.</param>
    /// <param name="cancellationToken">Cancels before and between bounded arithmetic stages and before publication.</param>
    /// <returns>Separate source/destination axis errors, combined coordinate bounds and maximum Euclidean displacement.</returns>
    /// <exception cref="ArgumentNullException">Hierarchy evidence is null.</exception>
    /// <exception cref="ArgumentException">The supplied output context does not match the hierarchy comparison reference.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The local position is nonfinite.</exception>
    /// <exception cref="NotSupportedException">
    ///     The declared point arithmetic or resulting displacement has no finite
    ///     enclosure.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; no partial result is published.</exception>
    public static SceneHierarchyPositionError Enclose(SceneHierarchyNodeError hierarchy, Vector3 position,
        SceneHierarchyOutputTransform? output = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(position),
                "A rigid position requires finite Float32 coordinates.");
        }

        return EncloseBox(hierarchy, position, position, output, cancellationToken);
    }

    /// <summary>Certifies every actual Float32 position within one closed local axis-aligned box.</summary>
    /// <param name="hierarchy">Completed node evidence over the common source/destination parameter window.</param>
    /// <param name="minimum">Finite inclusive local X, Y, Z minima.</param>
    /// <param name="maximum">Finite inclusive local X, Y, Z maxima, each at least its corresponding minimum.</param>
    /// <param name="output">The ideal output context used for the hierarchy; null retains document-space comparison.</param>
    /// <param name="cancellationToken">Cancels before and between bounded arithmetic stages and before publication.</param>
    /// <returns>One joint displacement bound for every point and time admitted by the box and hierarchy envelopes.</returns>
    /// <exception cref="ArgumentNullException">Hierarchy evidence is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A box endpoint is nonfinite.</exception>
    /// <exception cref="ArgumentException">A box axis is reversed or the output context does not match.</exception>
    /// <exception cref="NotSupportedException">The point arithmetic or resulting displacement has no finite enclosure.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; no partial result is published.</exception>
    /// <remarks>
    ///     Source and destination use the same point inside the box, not independently selected positions. Their errors
    ///     are measured against the same exact-real expression. An independent actual-image comparison can tighten
    ///     the combined displacement; broad motion or point images never replace a tighter common-reference proof.
    ///     The box is a conservative hull and may contain positions absent from the mesh. Input positions are already
    ///     Float32, so no vertex-decoding or coordinate-quantization claim is inferred. A singleton retains the point API's
    ///     exact original reference and error arithmetic. Optional hierarchy contraction takes O(depth) work with a
    ///     256-node limit and O(1) auxiliary storage; work does not depend on mesh vertex count.
    /// </remarks>
    public static SceneHierarchyPositionError EncloseBox(SceneHierarchyNodeError hierarchy, Vector3 minimum,
        Vector3 maximum, SceneHierarchyOutputTransform? output = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(minimum.X) || !float.IsFinite(minimum.Y) || !float.IsFinite(minimum.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(minimum), "Rigid position box minima must be finite.");
        }

        if (!float.IsFinite(maximum.X) || !float.IsFinite(maximum.Y) || !float.IsFinite(maximum.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(maximum), "Rigid position box maxima must be finite.");
        }

        if (maximum.X < minimum.X || maximum.Y < minimum.Y || maximum.Z < minimum.Z)
        {
            throw new ArgumentException("Rigid position box axes must not be reversed.", nameof(maximum));
        }

        RequireMatchingOutput(hierarchy, output);
        cancellationToken.ThrowIfCancellationRequested();

        // An affine translation's homogeneous last row is exactly [x,y,z,1]. Reusing the existing dot-product
        // certificate keeps association, FMA, overflow and FTZ/DAZ policy identical to hierarchy arithmetic.
        var point = SceneHierarchyArithmetic.Identity();
        point[12] = Coordinate(minimum.X, maximum.X);
        point[13] = Coordinate(minimum.Y, maximum.Y);
        point[14] = Coordinate(minimum.Z, maximum.Z);
        var pointRuntime = SceneHierarchyArithmetic.Envelope(point);
        var sourceWorld =
            SceneHierarchyArithmetic.Nodes(hierarchy.SourceDocumentWorld, hierarchy.SourceDocumentArithmeticErrors);
        SceneHierarchyArithmetic.RequireFloatMatrix(sourceWorld);
        var sourcePoint = SceneHierarchyArithmetic.FloatProduct(point, sourceWorld,
            pointRuntime, hierarchy.SourceDocumentRuntimeWorld, out var sourceRuntime);
        cancellationToken.ThrowIfCancellationRequested();
        if (output is not null)
        {
            sourcePoint = SceneHierarchyArithmetic.ExactProduct(sourcePoint,
                SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform));
        }

        var destinationWorld = SceneHierarchyArithmetic.Nodes(hierarchy.ReferenceWorld, hierarchy.DestinationErrors);
        SceneHierarchyArithmetic.RequireFloatMatrix(destinationWorld);
        var destinationPoint = SceneHierarchyArithmetic.FloatProduct(point, destinationWorld,
            pointRuntime, hierarchy.DestinationRuntimeWorld, out var destinationRuntime);
        cancellationToken.ThrowIfCancellationRequested();
        var reference = new SceneClockInterval[3];
        var sourceErrors = new double[3];
        var destinationErrors = new double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            // Exact-real (p * documentWorld) * idealOutput equals p * comparisonWorld; only the source execution
            // rounds its document-space point before output conversion. These errors retain the common reference.
            reference[axis] = destinationPoint[12 + axis].Value;
            sourceErrors[axis] = sourcePoint[12 + axis].Error;
            destinationErrors[axis] = destinationPoint[12 + axis].Error;
        }

        var comparison = CompareRuntimePoints(sourceRuntime, destinationRuntime, output);
        var correlated = CompareCorrelatedPoints(hierarchy, point, output, cancellationToken);
        if (correlated is not null)
        {
            for (var axis = 0; axis < correlated.Length; axis++)
            {
                correlated[axis] = Math.Min(correlated[axis], comparison?[axis] ?? double.PositiveInfinity);
            }
        }

        comparison = correlated ?? comparison;
        var result = new SceneHierarchyPositionError(reference, sourceErrors, destinationErrors, comparison);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Propagates a same-time world difference through the shared point and independent point arithmetic.</summary>
    /// <param name="hierarchy">Completed world comparison evidence for this phase.</param>
    /// <param name="point">Affine point-row nodes with exact input coordinate ranges and no input error.</param>
    /// <param name="output">Ideal post-transform applied after source point rounding, or null.</param>
    /// <param name="token">Cancellation before arithmetic, during optional ancestor traversal and before refinement.</param>
    /// <returns>Three finite direct coordinate-difference bounds, or null for unbounded optional arithmetic.</returns>
    /// <exception cref="OperationCanceledException">Cancellation prevents publishing an incomplete comparison.</exception>
    /// <remarks>
    ///     The difference matrix has an exactly zero fourth column. Its magnitude propagation does not
    ///     introduce a homogeneous identity or assume that the two independent point executions round alike.
    ///     Only after the complete original comparison succeeds may a point-contracted hierarchy bound refine it.
    ///     Both independently executed point losses remain charged, with source rounding transformed only after
    ///     document-space point evaluation. Unsupported contraction preserves the original comparison exactly.
    /// </remarks>
    private static double[]? CompareCorrelatedPoints(SceneHierarchyNodeError hierarchy, Scalar[] point,
        SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var source = SceneHierarchyArithmetic.Nodes(hierarchy.SourceDocumentRuntimeWorld);
        var destination = SceneHierarchyArithmetic.Nodes(hierarchy.DestinationRuntimeWorld);
        Span<double> sourceRounding = stackalloc double[3];
        Span<double> pointRounding = stackalloc double[3];
        for (var axis = 0; axis < sourceRounding.Length; axis++)
        {
            sourceRounding[axis] = SceneHierarchyDotArithmetic.Enclose(point, source, 3, axis);
        }

        var result = new double[3];
        for (var axis = 0; axis < result.Length; axis++)
        {
            var difference = 0d;
            for (var lane = 0; lane < 4; lane++)
            {
                difference = SceneHierarchyArithmetic.Sum(difference, SceneHierarchyArithmetic.Product(
                    point[12 + lane].Value.Magnitude(), hierarchy.RuntimeComparisonErrors[lane * 4 + axis]));
            }

            var sourceError = sourceRounding[axis];
            if (output is not null)
            {
                sourceError = 0;
                for (var lane = 0; lane < 3; lane++)
                {
                    sourceError = SceneHierarchyArithmetic.Sum(sourceError, SceneHierarchyArithmetic.Product(
                        sourceRounding[lane], output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude()));
                }
            }

            pointRounding[axis] = SceneHierarchyArithmetic.Sum(sourceError,
                SceneHierarchyDotArithmetic.Enclose(point, destination, 3, axis));
            result[axis] = SceneHierarchyArithmetic.Sum(difference, pointRounding[axis]);
            if (!double.IsFinite(result[axis]))
            {
                return null;
            }
        }

        if (hierarchy.PointComparison is not { } comparison)
        {
            return result;
        }

        Span<SceneClockInterval> coordinates = stackalloc SceneClockInterval[4];
        Span<double> candidate = stackalloc double[3];
        for (var lane = 0; lane < coordinates.Length; lane++)
        {
            coordinates[lane] = point[12 + lane].Value;
        }

        if (!comparison.TryEnclose(coordinates, output, candidate, token))
        {
            return result;
        }

        for (var axis = 0; axis < candidate.Length; axis++)
        {
            candidate[axis] = SceneHierarchyArithmetic.Sum(candidate[axis], pointRounding[axis]);
            if (!double.IsFinite(candidate[axis]))
            {
                return result;
            }
        }

        token.ThrowIfCancellationRequested();
        for (var axis = 0; axis < result.Length; axis++)
        {
            result[axis] = Math.Min(result[axis], candidate[axis]);
        }

        return result;
    }

    /// <summary>
    ///     Provides an independent actual-point difference bound without substituting runtime images for the original
    ///     reference.
    /// </summary>
    /// <param name="source">Complete stored document-space source point image, after point arithmetic.</param>
    /// <param name="destination">Complete destination point image in comparison space.</param>
    /// <param name="output">Ideal post-transform applied only after the source point's Float32 evaluation.</param>
    /// <returns>Three complete coordinate-difference bounds, or null if optional finite evidence is unavailable.</returns>
    /// <remarks>
    ///     The images may vary independently here. Their difference is always an enclosure, but can be
    ///     wider than the existing common-reference proof for broad motion or point boxes. The caller retains the
    ///     smaller independent bound on each axis while preserving both individual reference-relative errors.
    /// </remarks>
    private static double[]? CompareRuntimePoints(SceneAffineMatrixEnvelope source,
        SceneAffineMatrixEnvelope destination, SceneHierarchyOutputTransform? output)
    {
        try
        {
            if (output is not null)
            {
                source = SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
                    SceneHierarchyArithmetic.Nodes(source),
                    SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform)));
            }

            var result = new double[3];
            for (var axis = 0; axis < result.Length; axis++)
            {
                var difference = source.Components[12 + axis] - destination.Components[12 + axis];
                if (!double.IsFinite(difference.Low) || !double.IsFinite(difference.High))
                {
                    return null;
                }

                result[axis] = difference.Magnitude();
            }

            return result;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Encloses one exact stored input-coordinate range without inventing an input rounding error.</summary>
    /// <param name="minimum">The finite inclusive coordinate minimum.</param>
    /// <param name="maximum">The finite inclusive coordinate maximum, at least the minimum.</param>
    /// <returns>An exact singleton or outward continuous hull containing every admitted stored Float32 coordinate.</returns>
    private static Scalar Coordinate(float minimum, float maximum)
    {
        return new Scalar(Scalar.Enclose(minimum, maximum),
            SceneClockInterval.Exact(0), SceneClockInterval.Exact(0), 0);
    }

    /// <summary>Rejects an omitted or different output context rather than comparing unrelated coordinate spaces.</summary>
    /// <param name="hierarchy">The immutable source document and comparison-space references.</param>
    /// <param name="output">The caller's original ideal output context, or null.</param>
    /// <exception cref="ArgumentException">Reconstructing the reference does not match the recorded hierarchy evidence.</exception>
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Reference envelopes must be exactly the recorded hierarchy construction; a tolerance could admit a different coordinate space.")]
    internal static void RequireMatchingOutput(SceneHierarchyNodeError hierarchy, SceneHierarchyOutputTransform? output)
    {
        var expected = output is null
            ? hierarchy.SourceDocumentWorld
            : SceneHierarchyArithmetic.Envelope(
                SceneHierarchyArithmetic.ExactProduct(SceneHierarchyArithmetic.Nodes(hierarchy.SourceDocumentWorld),
                    SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform)));
        for (var index = 0; index < 16; index++)
        {
            var actual = hierarchy.ReferenceWorld.Components[index];
            var reference = expected.Components[index];
            if (actual.Low != reference.Low || actual.High != reference.High)
            {
                throw new ArgumentException("The rigid position output context must match the hierarchy certificate.",
                    nameof(output));
            }
        }
    }
}
