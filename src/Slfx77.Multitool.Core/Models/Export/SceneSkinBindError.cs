// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneSkinPositionArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains shared joint perturbations through the inverse bind and a subsequent exact-real point dot.</summary>
/// <remarks>
///     Regrouping applies only to inherited error coefficients. Actual palette multiplication, point evaluation,
///     weights and output conversion keep their existing operation order and require their original arithmetic bounds.
///     Preparation and the original per-axis queries use constant work and auxiliary storage. The optional three-axis
///     comparison traverses at most the bounded hierarchy depth, using constant scratch. The owner retains two
///     sixteen-component roundoff arrays and references to immutable bind and hierarchy evidence, never point results.
/// </remarks>
internal sealed class SceneSkinBindError
{
    private readonly double[] _destinationRoundoff;
    private readonly SceneAffineMatrixEnvelope _inverseBind;
    private readonly SceneHierarchyNodeError _joint;
    private readonly int _nativeReferenceNode;
    private readonly SceneSourcePoseEnclosure? _nativeReferencePose;
    private readonly double[] _sourceRoundoff;

    /// <summary>Owns completed palette-rounding arrays and borrows immutable bind and hierarchy evidence.</summary>
    /// <param name="inverseBind">Exact stored inverse-bind components.</param>
    /// <param name="joint">Independent source and destination joint-world error domains.</param>
    /// <param name="sourceRoundoff">Sixteen source palette multiplication-only allowances.</param>
    /// <param name="destinationRoundoff">Sixteen destination palette multiplication-only allowances.</param>
    /// <param name="nativeReferencePose">Optional qualified actual source-world owner.</param>
    /// <param name="nativeReferenceNode">Its original node corresponding to this exact joint and bind.</param>
    private SceneSkinBindError(SceneAffineMatrixEnvelope inverseBind, SceneHierarchyNodeError joint,
        double[] sourceRoundoff, double[] destinationRoundoff,
        SceneSourcePoseEnclosure? nativeReferencePose = null, int nativeReferenceNode = -1)
    {
        _inverseBind = inverseBind;
        _joint = joint;
        _sourceRoundoff = sourceRoundoff;
        _destinationRoundoff = destinationRoundoff;
        _nativeReferencePose = nativeReferencePose;
        _nativeReferenceNode = nativeReferenceNode;
    }

    /// <summary>Shares the completed generic proof while retaining a separately qualified native point-image owner.</summary>
    /// <param name="pose">The immutable source pose already matched by world identity, bind bits and output.</param>
    /// <param name="node">The corresponding original source node, without hierarchy compaction or remapping.</param>
    /// <returns>An immutable variant retaining every original generic array and runtime owner.</returns>
    internal SceneSkinBindError WithNativeReference(SceneSourcePoseEnclosure pose, int node)
    {
        return new SceneSkinBindError(_inverseBind, _joint, _sourceRoundoff, _destinationRoundoff, pose, node);
    }

    /// <summary>Qualifies an authoritative actual-world reference and its unchanged original stored inverse bind.</summary>
    /// <param name="world">The exact native pose's immutable actual stored world envelope.</param>
    /// <param name="inverseBind">The original native skin's stored inverse bind for this ordered joint.</param>
    /// <returns>True only for identical source-world owners, zero additional source error and the exact bind lanes.</returns>
    /// <remarks>
    ///     Numerically equal world boxes do not establish common provenance. Both the reference and runtime
    ///     owners must be the supplied object. Bind endpoints must equal the original stored constants bit for bit,
    ///     including signed zero. Output ownership and ordered weight correspondence remain caller checks.
    ///     Work and storage are O(1); no generic source arithmetic is reused as a native execution allowance.
    /// </remarks>
    internal bool MatchesNativeReference(SceneAffineMatrixEnvelope world, Matrix4x4 inverseBind)
    {
        if (!ReferenceEquals(_joint.SourceDocumentWorld, world) ||
            !ReferenceEquals(_joint.SourceDocumentRuntimeWorld, world))
        {
            return false;
        }

        ReadOnlySpan<float> bind =
        [
            inverseBind.M11, inverseBind.M12, inverseBind.M13, inverseBind.M14,
            inverseBind.M21, inverseBind.M22, inverseBind.M23, inverseBind.M24,
            inverseBind.M31, inverseBind.M32, inverseBind.M33, inverseBind.M34,
            inverseBind.M41, inverseBind.M42, inverseBind.M43, inverseBind.M44
        ];
        for (var lane = 0; lane < bind.Length; lane++)
        {
            if (!_joint.SourceDocumentArithmeticErrors[lane].Equals(0d))
            {
                return false;
            }

            var expected = BitConverter.DoubleToInt64Bits(bind[lane]);
            var actual = _inverseBind.Components[lane];
            if (BitConverter.DoubleToInt64Bits(actual.Low) != expected ||
                BitConverter.DoubleToInt64Bits(actual.High) != expected)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Prepares optional bind-correlated error evidence without changing existing palette admission or references.</summary>
    /// <param name="bindRuntime">The exact finite Float32 inverse bind used by both actual palette products.</param>
    /// <param name="joint">Completed hierarchy evidence for the same joint, output context and parameter window.</param>
    /// <param name="evidence">Receives the immutable optional proof, or null when preparation is unsupported.</param>
    /// <returns>Whether finite multiplication-only allowances were prepared independently for both executions.</returns>
    internal static bool TryCreate(SceneAffineMatrixEnvelope bindRuntime, SceneHierarchyNodeError joint,
        out SceneSkinBindError? evidence)
    {
        return TryCreate(bindRuntime, joint, Span<double>.Empty, Span<double>.Empty, out evidence);
    }

    /// <summary>Retains raw palette dot bounds for immediate reuse within this exact joint's preparation.</summary>
    /// <param name="bindRuntime">The unchanged exact stored bind.</param>
    /// <param name="joint">The completed world evidence for this phase.</param>
    /// <param name="sourceArithmetic">Empty or sixteen caller-owned source scratch lanes.</param>
    /// <param name="destinationArithmetic">Empty or sixteen matching destination scratch lanes.</param>
    /// <param name="evidence">Receives the original immutable bind proof, or null on failure.</param>
    /// <returns>Whether both complete palette-rounding proofs succeeded.</returns>
    /// <remarks>
    ///     Only raw arithmetic-only DP values are exported. Final refined errors remain private, and a
    ///     failed preparation invalidates both scratch arrays rather than exposing one completed side.
    /// </remarks>
    internal static bool TryCreate(SceneAffineMatrixEnvelope bindRuntime, SceneHierarchyNodeError joint,
        Span<double> sourceArithmetic, Span<double> destinationArithmetic,
        out SceneSkinBindError? evidence)
    {
        evidence = null;
        sourceArithmetic.Fill(double.NaN);
        destinationArithmetic.Fill(double.NaN);
        if (!ExactStoredBind(bindRuntime) || !FiniteErrors(joint.SourceDocumentArithmeticErrors) ||
            !FiniteErrors(joint.DestinationErrors))
        {
            return false;
        }

        try
        {
            var source = PaletteRoundoff(bindRuntime, joint.SourceDocumentRuntimeWorld, sourceArithmetic);
            var destination = PaletteRoundoff(bindRuntime, joint.DestinationRuntimeWorld, destinationArithmetic);
            if (!FiniteErrors(source) || !FiniteErrors(destination))
            {
                return false;
            }

            evidence = new SceneSkinBindError(bindRuntime, joint, source, destination);
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
        finally
        {
            if (evidence is null)
            {
                sourceArithmetic.Fill(double.NaN);
                destinationArithmetic.Fill(double.NaN);
            }
        }
    }

    /// <summary>Bounds the source point's inherited joint and palette errors before point rounding or ideal output conversion.</summary>
    /// <param name="point">Four finite exact-reference point lanes with zero runtime error and homogeneous component one.</param>
    /// <param name="axis">Document-space output coordinate, from zero through two.</param>
    /// <returns>A nonnegative optional allowance, or positive infinity when point evidence is unsupported.</returns>
    internal double SourceError(ReadOnlySpan<Scalar> point, int axis)
    {
        return Error(point, axis, _joint.SourceDocumentArithmeticErrors, _sourceRoundoff);
    }

    /// <summary>Bounds the destination point's inherited joint and palette errors before point or weight arithmetic.</summary>
    /// <param name="point">Four finite exact-reference point lanes with zero runtime error and homogeneous component one.</param>
    /// <param name="axis">Comparison-space output coordinate, from zero through two.</param>
    /// <returns>A nonnegative optional allowance, or positive infinity when point evidence is unsupported.</returns>
    internal double DestinationError(ReadOnlySpan<Scalar> point, int axis)
    {
        return Error(point, axis, _joint.DestinationErrors, _destinationRoundoff);
    }

    /// <summary>Optionally contracts destination-only ancestor errors while preserving palette multiplication losses.</summary>
    /// <param name="point">Four exact-reference point lanes ending in homogeneous one.</param>
    /// <param name="output">The same palette output owner.</param>
    /// <param name="errors">Three caller-owned fallback/result lanes.</param>
    /// <param name="token">Cancels the bounded ancestor traversal and atomic publication.</param>
    internal void DestinationErrors(ReadOnlySpan<Scalar> point, SceneHierarchyOutputTransform? output,
        Span<double> errors, CancellationToken token)
    {
        DestinationErrors(point, output, errors, out _, token);
    }

    /// <summary>Contracts as above and copies the hierarchy and palette terms behind each published lane.</summary>
    /// <param name="point">Four exact-reference point lanes ending in homogeneous one.</param>
    /// <param name="output">The same palette output owner.</param>
    /// <param name="errors">Three caller-owned fallback/result lanes.</param>
    /// <param name="split">
    ///     Receives the uncontracted and contracted hierarchy terms, the completed palette rounding and the
    ///     winning cut per axis.
    /// </param>
    /// <param name="token">Cancels the bounded ancestor traversal and atomic publication.</param>
    /// <remarks>
    ///     The split is diagnostic: it copies the same locals, the published lanes are unchanged, and nothing is
    ///     retained by this owner. The palette term uses the completed roundoff arrays, never preparation scratch.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Zero carried error is a structural premise for exact-real coefficient contraction.")]
    internal void DestinationErrors(ReadOnlySpan<Scalar> point, SceneHierarchyOutputTransform? output,
        Span<double> errors, out SceneSkinBindDestinationSplit split, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (errors.Length != 3)
        {
            throw new ArgumentException("A point comparison requires three coordinate lanes.", nameof(errors));
        }

        Span<double> hierarchy = stackalloc double[3];
        Span<double> palette = stackalloc double[3];
        for (var axis = 0; axis < 3; axis++)
        {
            errors[axis] = Error(point, axis, _joint.DestinationErrors, _destinationRoundoff, out var jointPart,
                out var palettePart);
            hierarchy[axis] = jointPart;
            palette[axis] = palettePart;
        }

        var unavailable =
            new SceneAxisTriple(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        split = new SceneSkinBindDestinationSplit
        {
            UncontractedHierarchy = SceneAxisTriple.From(hierarchy),
            PaletteRoundoff = SceneAxisTriple.From(palette),
            ContractedHierarchy = unavailable,
            CutDepth = new SceneAxisIndices(-2, -2, -2)
        };
        if (point.Length != 4 || _joint.DestinationPointComparison is not { } comparison ||
            !comparison.MatchesDestinationReference(_joint.ReferenceWorld, output))
        {
            return;
        }

        foreach (var value in point)
        {
            if (!value.IsFinite || !value.Error.Equals(0d))
            {
                return;
            }
        }

        Span<Bound> original = stackalloc Bound[4];
        Span<Bound> bindPoint = stackalloc Bound[4];
        Span<double> candidate = stackalloc double[3];
        Span<double> contracted = stackalloc double[3];
        Span<int> cutDepths = stackalloc int[3];
        Span<SceneHierarchyPointAxisAttribution>
            hierarchyAttribution = stackalloc SceneHierarchyPointAxisAttribution[3];
        for (var row = 0; row < original.Length; row++)
        {
            original[row] = point[row].Value;
        }

        if (!SceneHierarchyPointComparison.TransformPoint(original, _inverseBind, bindPoint))
        {
            return;
        }

        Span<Bound> referenceImage = stackalloc Bound[3];
        var hasReferenceImage = TryNativeReferenceImage(bindPoint, output, referenceImage, token);
        if (!comparison.TryEnclose(bindPoint, output, candidate, cutDepths, hierarchyAttribution,
                hasReferenceImage ? referenceImage : ReadOnlySpan<Bound>.Empty, token))
        {
            return;
        }

        if (_nativeReferencePose is { } pose)
        {
            comparison.TryContractNative(pose, _nativeReferenceNode, bindPoint, output, candidate, cutDepths,
                hierarchyAttribution, token);
        }

        candidate.CopyTo(contracted);
        for (var axis = 0; axis < 3; axis++)
        {
            for (var row = 0; row < 4; row++)
            {
                candidate[axis] = Arithmetic.Sum(candidate[axis], Arithmetic.Product(
                    point[row].Value.Magnitude(), _destinationRoundoff[row * 4 + axis]));
            }

            if (!double.IsFinite(candidate[axis]))
            {
                return;
            }
        }

        token.ThrowIfCancellationRequested();
        split = split with
        {
            ContractedHierarchy = SceneAxisTriple.From(contracted),
            ContractionUsed = new SceneAxisFlags(candidate[0] < errors[0], candidate[1] < errors[1],
                candidate[2] < errors[2]),
            CutDepth = SceneAxisIndices.From(cutDepths),
            HierarchyAttribution = SceneHierarchyPointAttribution.From(hierarchyAttribution)
        };
        for (var axis = 0; axis < 3; axis++)
        {
            errors[axis] = Math.Min(errors[axis], candidate[axis]);
        }
    }

    /// <summary>Contracts the same exact-real bind point through its qualified actual native world and ideal output.</summary>
    /// <param name="bindPoint">Four complete exact-real bind-space point lanes, ending in one.</param>
    /// <param name="output">The unchanged already matched linear output owner.</param>
    /// <param name="image">Three private comparison-space lanes, changed together only on success.</param>
    /// <param name="token">Cancels source ancestors, source basis proof and publication.</param>
    /// <returns>False when native ownership or a finite complete optional point image is unavailable.</returns>
    /// <remarks>
    ///     The caller has completed the original bind point and generic destination admission. Source
    ///     ancestor visits are prepaid through Granny2ReferenceImageWork; no work callback is caught here. This
    ///     image includes native world construction errors, not a newly executed point or palette transform.
    /// </remarks>
    private bool TryNativeReferenceImage(ReadOnlySpan<Bound> bindPoint, SceneHierarchyOutputTransform? output,
        Span<Bound> image, CancellationToken token)
    {
        if (_nativeReferencePose is not { } pose)
        {
            return false;
        }

        Span<Bound> document = stackalloc Bound[4];
        if (!SceneGranny2WorldPointImages.TryEnclose(pose, _nativeReferenceNode, bindPoint[..3], document[..3],
                null, token))
        {
            return false;
        }

        document[3] = Bound.Exact(1);
        Span<Bound> mapped = stackalloc Bound[4];
        if (output is null)
        {
            document.CopyTo(mapped);
        }
        else if (!SceneHierarchyPointComparison.TransformPoint(document, output.IdealSourceTransform, mapped))
        {
            return false;
        }

        token.ThrowIfCancellationRequested();
        mapped[..3].CopyTo(image);
        return true;
    }

    /// <summary>Contracts direct joint-world comparison through the exact bind-space point without canceling palette rounding.</summary>
    /// <param name="point">Four finite zero-error point lanes ending in exact homogeneous one.</param>
    /// <param name="axis">Comparison-space output column, from zero through two.</param>
    /// <param name="output">The palette's already matched ideal linear source post-transform, or null for identity.</param>
    /// <returns>An optional exact-real palette-point difference bound, or infinity when its finite premises fail.</returns>
    /// <remarks>
    ///     The inherited term uses p * inverseBind before taking magnitudes. Source and destination palette
    ///     multiplication losses remain independent; source losses are transformed only after their document-space dot.
    ///     Actual point evaluation, weights and the final source store require separate arithmetic allowances.
    /// </remarks>
    internal double ComparisonError(ReadOnlySpan<Scalar> point, int axis, SceneHierarchyOutputTransform? output)
    {
        var result = Error(point, axis, _joint.RuntimeComparisonErrors, _destinationRoundoff);
        if (!double.IsFinite(result))
        {
            return double.PositiveInfinity;
        }

        for (var lane = 0; lane < 3; lane++)
        {
            var coefficient = lane == axis ? 1d : 0d;
            if (output is not null)
            {
                coefficient = output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude();
            }

            var rounding = 0d;
            for (var row = 0; row < 4; row++)
            {
                rounding = Arithmetic.Sum(rounding,
                    Arithmetic.Product(point[row].Value.Magnitude(), _sourceRoundoff[row * 4 + lane]));
            }

            result = Arithmetic.Sum(result, Arithmetic.Product(coefficient, rounding));
        }

        return double.IsFinite(result) ? result : double.PositiveInfinity;
    }

    /// <summary>Optionally contracts the hierarchy parent recurrence once for all three palette-point comparison axes.</summary>
    /// <param name="point">Four finite zero-error point lanes ending in exact homogeneous one.</param>
    /// <param name="output">The palette's already matched ideal source output context.</param>
    /// <param name="errors">Exactly three caller-owned comparison lanes, initialized with the original per-axis result.</param>
    /// <param name="token">Cancellation before evaluation, per ancestor and before optional publication.</param>
    /// <exception cref="ArgumentException">The result does not have three coordinate lanes.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before completion.</exception>
    /// <remarks>
    ///     Only the inherited joint difference is contracted. Independent palette roundoff remains weighted by
    ///     the original point; actual point evaluation, weights and the final source store are still charged by the caller.
    ///     Missing, mismatched, too-deep or nonfinite optional evidence preserves all original per-axis results exactly.
    /// </remarks>
    internal void ComparisonErrors(ReadOnlySpan<Scalar> point, SceneHierarchyOutputTransform? output,
        Span<double> errors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (errors.Length != 3)
        {
            throw new ArgumentException("A point comparison requires three coordinate lanes.", nameof(errors));
        }

        var finite = true;
        for (var axis = 0; axis < 3; axis++)
        {
            errors[axis] = ComparisonError(point, axis, output);
            finite &= double.IsFinite(errors[axis]);
        }

        if (!finite || _joint.PointComparison is not { } comparison)
        {
            return;
        }

        Span<Bound> original = stackalloc Bound[4];
        Span<Bound> bindPoint = stackalloc Bound[4];
        Span<double> candidate = stackalloc double[3];
        for (var row = 0; row < 4; row++)
        {
            original[row] = point[row].Value;
        }

        if (!SceneHierarchyPointComparison.TransformPoint(original, _inverseBind, bindPoint) ||
            !comparison.TryEnclose(bindPoint, output, candidate, token))
        {
            return;
        }

        for (var axis = 0; axis < 3; axis++)
        {
            for (var row = 0; row < 4; row++)
            {
                candidate[axis] = Arithmetic.Sum(candidate[axis], Arithmetic.Product(
                    point[row].Value.Magnitude(), _destinationRoundoff[row * 4 + axis]));
            }

            for (var lane = 0; lane < 3; lane++)
            {
                var coefficient = lane == axis ? 1d : 0d;
                if (output is not null)
                {
                    coefficient = output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude();
                }

                var rounding = 0d;
                for (var row = 0; row < 4; row++)
                {
                    rounding = Arithmetic.Sum(rounding, Arithmetic.Product(
                        point[row].Value.Magnitude(), _sourceRoundoff[row * 4 + lane]));
                }

                candidate[axis] = Arithmetic.Sum(candidate[axis], Arithmetic.Product(coefficient, rounding));
            }

            if (!double.IsFinite(candidate[axis]))
            {
                return;
            }
        }

        token.ThrowIfCancellationRequested();
        for (var axis = 0; axis < 3; axis++)
        {
            errors[axis] = Math.Min(errors[axis], candidate[axis]);
        }
    }

    /// <summary>Combines bind-space joint coefficients with separately charged palette multiplication errors.</summary>
    /// <param name="point">The unchanged point domain; no point sampling error is absorbed here.</param>
    /// <param name="axis">One of the three affine output columns.</param>
    /// <param name="jointErrors">World-matrix component deviations in this execution's coordinate domain.</param>
    /// <param name="paletteRoundoff">Only the actual inverse-bind times joint multiplication's rounding.</param>
    /// <returns>The optional exact-real point-dot allowance, with infinity preserving the caller's original proof.</returns>
    private double Error(ReadOnlySpan<Scalar> point, int axis, IReadOnlyList<double> jointErrors,
        double[] paletteRoundoff)
    {
        return Error(point, axis, jointErrors, paletteRoundoff, out _, out _);
    }

    /// <summary>
    ///     Combines bind-space joint coefficients with palette errors while separately copying both parts for
    ///     diagnostics.
    /// </summary>
    /// <param name="point">The unchanged point domain; no point sampling error is absorbed here.</param>
    /// <param name="axis">One of the three affine output columns.</param>
    /// <param name="jointErrors">World-matrix component deviations in this execution's coordinate domain.</param>
    /// <param name="paletteRoundoff">Only the actual inverse-bind times joint multiplication's rounding.</param>
    /// <param name="hierarchy">Receives the joint-coefficient part alone, or positive infinity with the result.</param>
    /// <param name="palette">Receives the palette part alone, or positive infinity with the result.</param>
    /// <returns>The optional exact-real point-dot allowance, with infinity preserving the caller's original proof.</returns>
    /// <remarks>
    ///     The returned allowance accumulates both parts in the original interleaved order; the parts are summed
    ///     separately only for attribution and never replace it.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Homogeneous one and zero point error are structural proof premises; approximate equality would discard real uncertainty.")]
    private double Error(ReadOnlySpan<Scalar> point, int axis, IReadOnlyList<double> jointErrors,
        double[] paletteRoundoff, out double hierarchy, out double palette)
    {
        hierarchy = double.PositiveInfinity;
        palette = double.PositiveInfinity;
        if (point.Length != 4 || (uint)axis >= 3 || !point[3].Value.Low.Equals(1d) ||
            !point[3].Value.High.Equals(1d))
        {
            return double.PositiveInfinity;
        }

        foreach (var value in point)
        {
            if (!value.IsFinite || !value.Error.Equals(0d))
            {
                return double.PositiveInfinity;
            }
        }

        var result = 0d;
        var jointPart = 0d;
        var palettePart = 0d;
        for (var component = 0; component < 4; component++)
        {
            var coefficient = Bound.Exact(0);
            var initialized = false;
            for (var row = 0; row < 4; row++)
            {
                var bind = _inverseBind.Components[row * 4 + component];
                if (bind.Magnitude().Equals(0d) || point[row].Value.Magnitude().Equals(0d))
                {
                    continue;
                }

                var term = point[row].Value * bind;
                coefficient = initialized ? coefficient + term : term;
                initialized = true;
            }

            if (!double.IsFinite(coefficient.Low) || !double.IsFinite(coefficient.High))
            {
                return double.PositiveInfinity;
            }

            var jointTerm = Arithmetic.Product(coefficient.Magnitude(), jointErrors[component * 4 + axis]);
            var paletteTerm =
                Arithmetic.Product(point[component].Value.Magnitude(), paletteRoundoff[component * 4 + axis]);
            result = Arithmetic.Sum(result, jointTerm);
            result = Arithmetic.Sum(result, paletteTerm);
            jointPart = Arithmetic.Sum(jointPart, jointTerm);
            palettePart = Arithmetic.Sum(palettePart, paletteTerm);
        }

        if (!double.IsFinite(result))
        {
            return double.PositiveInfinity;
        }

        hierarchy = jointPart;
        palette = palettePart;
        return result;
    }

    /// <summary>Charges only palette multiplication by making actual joint images error-free operand references.</summary>
    /// <param name="bind">Exact unchanged inverse-bind matrix.</param>
    /// <param name="runtimeWorld">Actual joint matrix image for this execution and parameter window.</param>
    /// <param name="dotArithmetic">Optional scratch for raw dot bounds evaluated over these exact error-free operands.</param>
    /// <returns>Sixteen rounding allowances; inherited joint errors are deliberately absent.</returns>
    /// <exception cref="NotSupportedException">The original finite palette multiplication profile cannot be proved.</exception>
    private static double[] PaletteRoundoff(SceneAffineMatrixEnvelope bind, SceneAffineMatrixEnvelope runtimeWorld,
        Span<double> dotArithmetic)
    {
        var product = SceneHierarchyArithmetic.FloatProduct(SceneHierarchyArithmetic.Nodes(bind),
            SceneHierarchyArithmetic.Nodes(runtimeWorld), bind, runtimeWorld, out _, dotArithmetic);
        return SceneHierarchyArithmetic.Errors(product);
    }

    /// <summary>Checks that bind correlation uses precisely one stored value per lane, with no unstated bind uncertainty.</summary>
    /// <param name="bind">Validated affine matrix envelope supplied by palette preparation.</param>
    /// <returns>Whether every component is an exact finite Float32 singleton.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exact singleton stored binds permit cancellation without an additional bind-error term.")]
    private static bool ExactStoredBind(SceneAffineMatrixEnvelope bind)
    {
        return bind.Components.All(static value => value.Low.Equals(value.High) && float.IsFinite((float)value.Low) &&
                                                   ((double)(float)value.Low).Equals(value.Low));
    }

    /// <summary>Rejects an optional matrix error array with an unsupported size or nonfinite allowance.</summary>
    /// <param name="errors">One nonnegative allowance per row-major affine component.</param>
    /// <returns>Whether all sixteen entries are finite and nonnegative.</returns>
    private static bool FiniteErrors(IReadOnlyList<double> errors)
    {
        return errors.Count == 16 && errors.All(static error => double.IsFinite(error) && error >= 0);
    }
}
