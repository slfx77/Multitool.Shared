// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Conditions both actual skin executions on shared closed clock cells and combines their complete error
///     certificates.
/// </summary>
/// <remarks>
///     Only completed 2/4/8-cell covers can replace the earlier proof. Boundaries overlap, so even
///     continuous destination interpolation has no omitted real-time gap. Each cell runs ordinary source clock
///     partitioning and destination key lookup, or reuses their identical completed images for the exact
///     window/support. Each completed cover uses the maximum of its cell norms; the XYZ diagnostic hull is
///     independently conservative and need not have that same norm. Point arithmetic is always repeated.
///     No endpoint sampling or monotonicity premise is used; neither keys, persistent work nor native revision are reset
///     by reuse.
/// </remarks>
internal static class BlendNativeSkinClockCells
{
    /// <summary>Admits only a completed retained cover, before the ordinary full-window contraction pipeline.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Keeps current point, weights and output transforms independent of the retained pose evidence.")]
    internal static bool TryAdmit(BlendArmatureSceneBinding binding, BlendNativeHierarchyPhase phase,
        BlendNativeHierarchyWindow window, BlendNativeSkinClockCache cache, ReadOnlySpan<int> slots,
        ReadOnlySpan<byte> bytes, ReadOnlySpan<BlendNativeSkinGroup> groups, Vector3 originalPosition,
        Vector3 writtenPosition, SceneAffineMatrixEnvelope sourceOutput, BlendMatrixEnvelope destinationOutput,
        int vertex, double allowance, Span<B> differences, out double bound,
        out BlendNativePositionDiagnostic diagnostic, CancellationToken token)
    {
        bound = 0;
        diagnostic = default;
        phase.RequireMotionWindow(window);
        var first = BitConverter.SingleToInt32Bits(window.SourcePose.StartSeconds);
        var last = BitConverter.SingleToInt32Bits(window.SourcePose.StopSeconds);
        var chargeFailed = false;

        void Charge(int count)
        {
            try
            {
                phase.ChargeSelectedWork(count, token);
            }
            catch
            {
                chargeFailed = true;
                throw;
            }
        }

        Span<BlendNativeSkinGroup> compactGroups = stackalloc BlendNativeSkinGroup[4];
        for (var group = 0; group < groups.Length; group++)
        {
            compactGroups[group] = new BlendNativeSkinGroup(group, groups[group].Weight);
        }

        Span<B> sourcePoint = stackalloc B[3];
        Span<B> cellError = stackalloc B[3];
        Span<B> cellSource = stackalloc B[3];
        Span<B> cellDestination = stackalloc B[3];
        Span<B> unionError = stackalloc B[3];
        Span<B> unionSource = stackalloc B[3];
        Span<B> unionDestination = stackalloc B[3];
        try
        {
            for (var cells = 2; cells <= 8 && cells <= last - first; cells *= 2)
            {
                if (!cache.ContainsCover(binding, window, slots, groups, cells, Charge, token))
                {
                    continue;
                }

                var candidate = 0d;
                for (var cell = 0; cell < cells; cell++)
                {
                    var start = Boundary(first, last, cell, cells);
                    var stop = Boundary(first, last, cell + 1, cells);
                    if (!cache.TryGet(start, stop, Charge, token, out var source, out var palette))
                    {
                        throw new InvalidOperationException("A guarded complete clock cover lost retained evidence.");
                    }

                    source.EnclosePosition(originalPosition, bytes, sourcePoint, token);
                    var cellBound = BlendNativeSkinPositionBounds.EncloseCell(writtenPosition,
                        compactGroups[..groups.Length], sourcePoint, palette, sourceOutput, destinationOutput,
                        cellError, cellSource, cellDestination, token);
                    Charge(1);
                    candidate = Math.Max(candidate, cellBound);
                    for (var axis = 0; axis < 3; axis++)
                    {
                        unionError[axis] = Hull(unionError[axis], cellError[axis], cell == 0);
                        unionSource[axis] = Hull(unionSource[axis], cellSource[axis], cell == 0);
                        unionDestination[axis] = Hull(unionDestination[axis], cellDestination[axis], cell == 0);
                    }
                }

                phase.RequireMotionWindow(window);
                token.ThrowIfCancellationRequested();
                if (candidate <= allowance)
                {
                    var axis = 0;
                    for (var next = 1; next < 3; next++)
                    {
                        if (unionError[next].Magnitude() > unionError[axis].Magnitude())
                        {
                            axis = next;
                        }
                    }

                    diagnostic = new BlendNativePositionDiagnostic(vertex, axis, unionSource[axis],
                        unionDestination[axis],
                        unionError[axis].Magnitude(), false);
                    unionError.CopyTo(differences);
                    bound = candidate;
                    return true;
                }
            }
        }
        catch (NotSupportedException error) when (!chargeFailed && !SceneBoundResourceFailure.IsResourceFailure(error))
        {
            // Numerical refusal falls through to the ordinary proof, without publishing a partial cover.
        }
        catch (ArithmeticException) when (!chargeFailed)
        {
            // Work-owner failures are never optional numerical refusal.
        }

        phase.RequireMotionWindow(window);
        token.ThrowIfCancellationRequested();
        return false;
    }

    [SuppressMessage("Sonar", "S107",
        Justification = "Retains both original arithmetic inputs, exact owners, and complete earlier proof outputs.")]
    internal static double Refine(BlendArmatureSceneBinding binding, BlendNativeHierarchyPhase phase,
        BlendNativeHierarchyWindow window, BlendNativeSkinClockCache cache, ReadOnlySpan<int> slots,
        ReadOnlySpan<byte> bytes,
        ReadOnlySpan<BlendNativeSkinGroup> groups, Vector3 originalPosition, Vector3 writtenPosition,
        int vertex, double allowance, double bound, Span<B> differences,
        ref BlendNativePositionDiagnostic diagnostic, CancellationToken token)
    {
        phase.RequireMotionWindow(window);
        var first = BitConverter.SingleToInt32Bits(window.SourcePose.StartSeconds);
        var last = BitConverter.SingleToInt32Bits(window.SourcePose.StopSeconds);
        if (last - first < 2)
        {
            return bound;
        }

        var chargeFailed = false;

        void Charge(int count)
        {
            try
            {
                phase.ChargeSelectedWork(count, token);
            }
            catch
            {
                chargeFailed = true;
                throw;
            }
        }

        var selection = cache.Select(binding, phase, window, slots, groups, Charge, token);
        if (selection is null)
        {
            return bound;
        }

        Span<BlendNativeSkinGroup> compactGroups = stackalloc BlendNativeSkinGroup[4];
        for (var group = 0; group < groups.Length; group++)
        {
            compactGroups[group] = new BlendNativeSkinGroup(group, groups[group].Weight);
        }

        Span<B> sourcePoint = stackalloc B[3];
        Span<B> cellError = stackalloc B[3];
        Span<B> cellSource = stackalloc B[3];
        Span<B> cellDestination = stackalloc B[3];
        Span<B> unionError = stackalloc B[3];
        Span<B> unionSource = stackalloc B[3];
        Span<B> unionDestination = stackalloc B[3];
        Span<B> best = stackalloc B[3];
        differences[..3].CopyTo(best);
        var context = diagnostic;
        var improved = false;
        try
        {
            for (var cells = 2; cells <= 8 && cells <= last - first; cells *= 2)
            {
                Charge(1);
                var candidate = 0d;
                for (var cell = 0; cell < cells; cell++)
                {
                    token.ThrowIfCancellationRequested();
                    var start = Boundary(first, last, cell, cells);
                    var stop = Boundary(first, last, cell + 1, cells);
                    BlendArmatureDestinationPalette palette;
                    if (cache.TryGet(start, stop, Charge, token, out var source, out var retainedPalette))
                    {
                        source.EnclosePosition(originalPosition, bytes, sourcePoint, token);
                        palette = retainedPalette;
                    }
                    else
                    {
                        var selected = phase.EncloseSelected(window, selection, start, stop, Charge, token);
                        selected.Source.EnclosePosition(originalPosition, bytes, sourcePoint, token);
                        palette = binding.EncloseSelected(window, selected.Hierarchy, groups, Charge, token);
                        phase.RequireMotionWindow(window);
                        cache.Retain(start, stop, selected.Source, palette, Charge, token);
                    }

                    var cellBound = BlendNativeSkinPositionBounds.EncloseCell(writtenPosition,
                        compactGroups[..groups.Length], sourcePoint,
                        palette, window.Output.IdealSourceTransform, binding.MeshWorld, cellError, cellSource,
                        cellDestination, token);
                    Charge(1);
                    candidate = Math.Max(candidate, cellBound);
                    for (var axis = 0; axis < 3; axis++)
                    {
                        unionError[axis] = Hull(unionError[axis], cellError[axis], cell == 0);
                        unionSource[axis] = Hull(unionSource[axis], cellSource[axis], cell == 0);
                        unionDestination[axis] = Hull(unionDestination[axis], cellDestination[axis], cell == 0);
                    }
                }

                phase.RequireMotionWindow(window);
                token.ThrowIfCancellationRequested();
                if (candidate < bound)
                {
                    bound = candidate;
                    unionError.CopyTo(best);
                    var axis = 0;
                    for (var next = 1; next < 3; next++)
                    {
                        if (unionError[next].Magnitude() > unionError[axis].Magnitude())
                        {
                            axis = next;
                        }
                    }

                    context = new BlendNativePositionDiagnostic(vertex, axis, unionSource[axis], unionDestination[axis],
                        unionError[axis].Magnitude(), false);
                    improved = true;
                }

                if (bound <= allowance)
                {
                    break;
                }
            }
        }
        catch (NotSupportedException error) when (!chargeFailed && !SceneBoundResourceFailure.IsResourceFailure(error))
        {
            // Numerical refusal retains only earlier complete covers; callback failures never become fallback.
        }
        catch (ArithmeticException) when (!chargeFailed)
        {
            // No partially completed level contributes an axis to the retained proof.
        }

        phase.RequireMotionWindow(window);
        token.ThrowIfCancellationRequested();
        if (improved)
        {
            best.CopyTo(differences);
            diagnostic = context;
        }

        return bound;
    }

    /// <summary>Uses one identical inclusive boundary on both neighboring cells, including adjacent Float32 values.</summary>
    internal static float Boundary(int firstBits, int lastBits, int index, int count)
    {
        return BitConverter.Int32BitsToSingle(checked(firstBits + (int)((long)(lastBits - firstBits) * index / count)));
    }

    private static B Hull(B earlier, B current, bool first)
    {
        return first ? current : B.FromBounds(Math.Min(earlier.Low, current.Low), Math.Max(earlier.High, current.High));
    }
}
