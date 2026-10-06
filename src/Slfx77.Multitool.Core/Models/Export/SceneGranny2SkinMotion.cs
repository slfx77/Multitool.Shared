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

    /// <summary>Takes exclusive ownership of three completed palette phases and borrows the exact source owner.</summary>
    internal SceneGranny2SkinMotion(SceneSourcePoseEnclosure source, Scalar[][] original, Scalar[][] written,
        SceneHierarchyOutputTransform? output)
    {
        _source = source;
        _original = original;
        _written = written;
        _output = output;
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
