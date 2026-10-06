// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Compares unchanged four-slot native and written skin points at the same output time.</summary>
/// <remarks>The complete range proof must execute first. This optional refinement bounds the smooth reference
/// difference by its endpoint residual and second derivative, then adds each execution's separate arithmetic error.
/// Runtime stores remain discontinuous; derivatives are never taken through a rounded value.</remarks>
public sealed class SceneGranny2SkinMotion
{
    private readonly SceneSourcePoseEnclosure _source;
    private readonly Scalar[][] _original;
    private readonly Scalar[][] _written;
    private readonly SceneHierarchyOutputTransform? _output;
    private readonly SceneSkinPositionPalette? _palette;
    private readonly SceneAffineMatrixEnvelope[]? _sourceRuntime;
    private readonly SceneAffineMatrixEnvelope[]? _destinationRuntime;

    /// <summary>Takes exclusive ownership of three completed palette phases and borrows the exact source owner.</summary>
    internal SceneGranny2SkinMotion(SceneSourcePoseEnclosure source, Scalar[][] original, Scalar[][] written,
        SceneHierarchyOutputTransform? output)
        : this(source, original, written, output, null, CancellationToken.None)
    {
    }

    /// <summary>Completes optional runtime contractions before the exact existing palette publishes this owner.</summary>
    /// <param name="source">Exact completed source window.</param><param name="original">Three owned native palette phases.</param>
    /// <param name="written">Three owned destination palette phases.</param><param name="output">Their unchanged output context.</param>
    /// <param name="palette">The original fully admitted matching palette, or null for position-only evidence.</param>
    /// <param name="token">Cancels per-joint contraction before any attachment.</param>
    /// <remarks>Completed same-window images also tighten each owned phase's execution error. The common
    /// smooth references and derivatives remain unchanged; source stays in document space, while destination
    /// already includes its output root. No owner is published until every joint completes.</remarks>
    internal SceneGranny2SkinMotion(SceneSourcePoseEnclosure source, Scalar[][] original, Scalar[][] written,
        SceneHierarchyOutputTransform? output, SceneSkinPositionPalette? palette, CancellationToken token)
    {
        _source = source;
        _original = original;
        _written = written;
        _output = output;
        _palette = palette;
        if (palette is null) return;
        _sourceRuntime = new SceneAffineMatrixEnvelope[palette.JointCount];
        _destinationRuntime = new SceneAffineMatrixEnvelope[palette.JointCount];
        var remainderScale = (Bound.Exact(source.StopSeconds) - Bound.Exact(source.StartSeconds)).Square() / Bound.Exact(8);
        for (var joint = 0; joint < palette.JointCount; joint++)
        {
            token.ThrowIfCancellationRequested();
            var entry = palette.Joint(joint);
            _sourceRuntime[joint] = SceneMotionRuntimeImages.Contract(entry.SourceRuntime,
                original[0].AsSpan(joint * 16, 16), original[1].AsSpan(joint * 16, 16),
                original[2].AsSpan(joint * 16, 16), remainderScale, token);
            _destinationRuntime[joint] = SceneMotionRuntimeImages.Contract(entry.DestinationRuntime,
                written[0].AsSpan(joint * 16, 16), written[1].AsSpan(joint * 16, 16),
                written[2].AsSpan(joint * 16, 16), remainderScale, token);
            for (var phase = 0; phase < 3; phase++)
            {
                SceneMotionRuntimeImages.ContractErrors(original[phase].AsSpan(joint * 16, 16), _sourceRuntime[joint], token);
                SceneMotionRuntimeImages.ContractErrors(written[phase].AsSpan(joint * 16, 16), _destinationRuntime[joint], token);
            }
        }
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Checks the exact original phase owner rather than inferring correspondence from overlapping values.</summary>
    internal bool Matches(SceneSkinPositionPalette palette) => ReferenceEquals(_palette, palette);

    /// <summary>Returns one optional completed native stored palette image in document space.</summary>
    internal SceneAffineMatrixEnvelope? SourceRuntime(int joint) => _sourceRuntime?[joint];

    /// <summary>Returns one optional completed target palette image with its actual output transform already applied.</summary>
    internal SceneAffineMatrixEnvelope? DestinationRuntime(int joint) => _destinationRuntime?[joint];

    /// <summary>Refines a completed original source direction range using the same four-byte native kernel.</summary>
    /// <param name="indices">All four original ordered slots, including duplicate and zero-weight entries.</param>
    /// <param name="sourceWeights">Their unchanged original bytes, without renormalization.</param>
    /// <param name="direction">The exact stored source normal before output conversion.</param>
    /// <param name="completedOriginal">At least three already admitted original stored direction intervals; trailing lanes remain unchanged.</param>
    /// <param name="cancellationToken">Cancels optional arithmetic and atomic publication.</param>
    /// <exception cref="ArgumentException">The original result, vector or influence domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">No partial direction refinement is published.</exception>
    /// <remarks>The caller first runs TransformDirectionDefined on its exact original palette. This optional
    /// second image does not replace that admission, move normalization/output across source stores, or alter
    /// byte-to-Float32 conversion and paired reduction. Unsupported optional arithmetic keeps all three lanes.</remarks>
    public void RefineSourceDirection(ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights,
        Vector3 direction, Span<Bound> completedOriginal, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (completedOriginal.Length < 3) throw new ArgumentException("A source direction requires three completed lanes.", nameof(completedOriginal));
        if (indices.Length != 4 || sourceWeights.Length != 4 || !SceneValidation.IsFinite(direction))
            throw new ArgumentException("Source direction refinement requires four original slots and a finite stored vector.");
        for (var slot = 0; slot < indices.Length; slot++)
            if ((uint)indices[slot] >= (uint)(_original[0].Length / 16))
                throw new ArgumentException("Every source direction slot must address the retained palette.", nameof(indices));
        for (var axis = 0; axis < 3; axis++)
            if (!double.IsFinite(completedOriginal[axis].Low) || !double.IsFinite(completedOriginal[axis].High) ||
                completedOriginal[axis].Low > completedOriginal[axis].High)
                throw new ArgumentException("The original direction proof must be finite and complete.", nameof(completedOriginal));
        if (_sourceRuntime is null) return;
        try
        {
            Span<Bound> candidate = stackalloc Bound[3];
            SceneGranny2SkinBounds.TransformDirectionDefined(direction, indices, sourceWeights,
                _sourceRuntime, candidate, cancellationToken);
            for (var axis = 0; axis < 3; axis++)
            {
                var original = completedOriginal[axis];
                var low = candidate[axis].Low > original.Low ? candidate[axis].Low : original.Low;
                var high = candidate[axis].High < original.High ? candidate[axis].High : original.High;
                if (low > high) return;
                candidate[axis] = Bound.FromBounds(low, high);
            }
            cancellationToken.ThrowIfCancellationRequested();
            candidate.CopyTo(completedOriginal);
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (ArithmeticException)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Returns a no-larger complete displacement after the same vertex's original native proof succeeds.</summary>
    /// <param name="indices">Four ordered palette identities, preserving duplicate and zero-weight slots.</param>
    /// <param name="sourceWeights">Original four weight bytes.</param><param name="writtenWeights">Actual emitted weights.</param>
    /// <param name="position">Unchanged stored vertex position.</param><param name="originalBound">Completed original Euclidean bound.</param>
    /// <param name="cancellationToken">Cancels each phase and publication.</param>
    /// <returns>The smaller of independent complete bounds; unsupported optional arithmetic retains the original.</returns>
    /// <remarks>O(1) arithmetic and stack storage per vertex; no key traversal, source resampling or heap arrays.</remarks>
    public double Refine(ReadOnlySpan<int> indices, ReadOnlySpan<byte> sourceWeights,
        ReadOnlySpan<float> writtenWeights, Vector3 position, double originalBound,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!double.IsFinite(originalBound) || originalBound < 0) throw new ArgumentOutOfRangeException(nameof(originalBound));
        if (indices.Length != 4 || sourceWeights.Length != 4 || writtenWeights.Length != 4)
            throw new ArgumentException("Motion comparison requires all four original influence slots.");
        if (!SceneValidation.IsFinite(position)) throw new ArgumentException("Motion positions must be finite.", nameof(position));
        for (var slot = 0; slot < 4; slot++)
            if ((uint)indices[slot] >= (uint)(_original[0].Length / 16) || !float.IsFinite(writtenWeights[slot]))
                throw new ArgumentException("Motion slots must address this palette with finite written weights.");
        try
        {
            Span<Scalar> sources = stackalloc Scalar[9];
            Span<Scalar> targets = stackalloc Scalar[18];
            Span<Scalar> sourcePoint = stackalloc Scalar[3];
            Span<Scalar> targetMatrices = stackalloc Scalar[64];
            for (var phase = 0; phase < 3; phase++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SceneGranny2SkinTaylor.TransformPosition(position, indices, sourceWeights, _original[phase], sourcePoint, cancellationToken);
                for (var axis = 0; axis < 3; axis++)
                {
                    var value = sourcePoint[axis];
                    if (_output is not null)
                    {
                        value = Scalar.Constant(0);
                        for (var lane = 0; lane < 3; lane++)
                            value = value.Add(sourcePoint[lane].Multiply(new Scalar(
                                _output.IdealSourceTransform.Components[lane * 4 + axis], default, default, 0)));
                    }
                    value.RequireFinite();
                    sources[phase * 3 + axis] = value;
                }
                for (var slot = 0; slot < 4; slot++)
                    _written[phase].AsSpan(indices[slot] * 16, 16).CopyTo(targetMatrices.Slice(slot * 16, 16));
                SceneGranny2SkinPosition.EncloseDestination(targetMatrices, writtenWeights, position,
                    targets.Slice(phase * 6, 6), cancellationToken);
            }
            var duration = Bound.Exact(_source.StopSeconds) - Bound.Exact(_source.StartSeconds);
            var remainderScale = duration.Square() / Bound.Exact(8);
            var normSquared = Bound.Exact(0);
            for (var axis = 0; axis < 3; axis++)
            {
                var maximum = 0d;
                for (var grouping = 0; grouping < 2; grouping++)
                {
                    var lane = grouping * 3 + axis;
                    var first = (targets[6 + lane].Value - sources[3 + axis].Value).Magnitude();
                    var last = (targets[12 + lane].Value - sources[6 + axis].Value).Magnitude();
                    var curvature = (targets[lane].Second - sources[axis].Second).Magnitude();
                    var bound = Bound.Exact(Math.Max(first, last)) + remainderScale * Bound.Exact(curvature) +
                        Bound.Exact(targets[lane].Error) + Bound.Exact(sources[axis].Error);
                    maximum = Math.Max(maximum, bound.High);
                }
                normSquared += Bound.Exact(maximum).Square();
            }
            var candidate = normSquared.Sqrt().High;
            cancellationToken.ThrowIfCancellationRequested();
            return double.IsFinite(candidate) ? Math.Min(originalBound, candidate) : originalBound;
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure)) { return originalBound; }
        catch (ArithmeticException) { return originalBound; }
    }
}
