// SPDX-License-Identifier: 0BSD

using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses the actual linear Blender armature weighted-position graph independently of source skinning.</summary>
/// <remarks>
///     Blender 5.1.1 armature_deform.cc accumulates weighted displacement from the armature-space point,
///     then divides by the Float32 weight total only when that total exceeds 0.0001f. This owner includes
///     both object-space transformations even for no groups. It assumes a single unmasked linear modifier,
///     deforming ordinary single-segment bones, no envelopes, no dual quaternions and no cached previous modifier.
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/armature_deform.cc .
///     Palette inputs are conditional runtime enclosures; this is neither palette derivation nor source fidelity evidence.
/// </remarks>
internal static class BlendArmatureDestinationBounds
{
    internal const float ContributionThreshold = .0001f;

    /// <summary>Encloses a stored vertex after the armature modifier in mesh-object local coordinates.</summary>
    /// <param name="position">The finite emitted, stored Float32 mesh position.</param>
    /// <param name="groups">Zero to four actual stored unique groups in increasing joint insertion order.</param>
    /// <param name="palette">Conditional actual pose-channel and modifier-space matrix bounds.</param>
    /// <param name="destination">Receives three lanes atomically; any trailing lanes remain untouched.</param>
    /// <param name="token">Cancels fixed-size arithmetic before the destination is changed.</param>
    /// <remarks>
    ///     Original raw weight slots are not accepted, normalized or rewritten here. The caller separately
    ///     establishes emitted group formation and point correspondence. A zero-weight group does not evaluate
    ///     its bone transform; an empty group list still executes the modifier's object-space round trip.
    /// </remarks>
    internal static void EnclosePosition(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups,
        BlendArmatureDestinationPalette palette, Span<B> destination, CancellationToken token)
    {
        EnclosePosition(position, groups, palette, destination, out _, token);
    }

    /// <summary>Retains only the widest weighted channel's existing stage operands alongside the unchanged output.</summary>
    internal static void EnclosePosition(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups,
        BlendArmatureDestinationPalette palette, Span<B> destination,
        out BlendArmaturePointDiagnostic? diagnostic, CancellationToken token)
    {
        EnclosePositionCore(position, groups, palette, destination, true, out diagnostic, token);
    }

    /// <summary>Encloses the complete stored modifier graph without its optional channel or input contractions.</summary>
    /// <remarks>
    ///     A caller may admit this conservative bound only after comparing both complete output-space positions.
    ///     Numerical refusal here does not establish refusal of the fully contracted enclosure.
    /// </remarks>
    internal static void EnclosePositionUnrefined(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups,
        BlendArmatureDestinationPalette palette, Span<B> destination,
        out BlendArmaturePointDiagnostic? diagnostic, CancellationToken token)
    {
        EnclosePositionCore(position, groups, palette, destination, false, out diagnostic, token);
    }

    /// <summary>Shares the unchanged stored graph, selecting only whether optional proof contractions execute.</summary>
    private static void EnclosePositionCore(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups,
        BlendArmatureDestinationPalette palette, Span<B> destination, bool refine,
        out BlendArmaturePointDiagnostic? diagnostic, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(palette);
        token.ThrowIfCancellationRequested();
        if (destination.Length < 3)
        {
            throw new ArgumentException("A position enclosure requires three output lanes.", nameof(destination));
        }

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        ValidateGroups(groups, palette.Channels.Count);
        Span<B> point = stackalloc B[3];
        point[0] = B.Exact(position.X);
        point[1] = B.Exact(position.Y);
        point[2] = B.Exact(position.Z);
        Span<B> armaturePoint = stackalloc B[3];
        A.Transform(palette.TargetToArmature, point, armaturePoint);
        Span<B> input = stackalloc B[3];
        armaturePoint.CopyTo(input);
        Span<B> images = stackalloc B[12];
        images.Clear();
        Span<B> delta = stackalloc B[3];
        delta.Clear();
        Span<B> transformed = stackalloc B[3];
        var total = B.Exact(0);
        BlendArmaturePointDiagnostic? context = null;
        var maximumWidth = -1d;
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var group = groups[index];
            if (group.Weight <= 0)
            {
                continue;
            }

            var weight = A.Input(B.Exact(group.Weight));
            A.Transform(palette.Channels[group.Joint], armaturePoint, transformed);
            BlendArmaturePointDiagnostic channelDiagnostic;
            if (refine)
            {
                palette.RefinePoint(group.Joint, armaturePoint, transformed, out channelDiagnostic, token);
            }
            else
            {
                channelDiagnostic = BlendArmaturePointDiagnostic.Start(armaturePoint, transformed);
            }

            transformed.CopyTo(images.Slice(index * 3, 3));
            var width = group.Weight * BlendArmaturePointDiagnostic.Width(channelDiagnostic.After);
            if (width > maximumWidth)
            {
                maximumWidth = width;
                context = channelDiagnostic with { Joint = group.Joint, Weight = group.Weight };
            }

            for (var axis = 0; axis < 3; axis++)
            {
                var difference = A.Optional(transformed[axis] - armaturePoint[axis]);
                delta[axis] = A.Store(delta[axis] + A.Optional(weight * difference));
            }

            total = A.Store(total + weight);
        }

        if (context is { } deltaContext)
        {
            context = deltaContext with { ModifierDelta = delta[deltaContext.Axis] };
        }

        if (total.High > ContributionThreshold)
        {
            // The predicate acts on a stored float; exclude equality using the next representable value.
            var activeTotal = B.FromBounds(Math.Max(total.Low, MathF.BitIncrement(ContributionThreshold)), total.High);
            var scale = A.Store(B.Exact(1) / activeTotal);
            for (var axis = 0; axis < 3; axis++)
            {
                var moved = A.Store(armaturePoint[axis] + A.Optional(delta[axis] * scale));
                armaturePoint[axis] = total.Low > ContributionThreshold ? moved : A.Union(armaturePoint[axis], moved);
            }
        }

        if (context is { } movedContext)
        {
            context = movedContext with { ModifierMoved = armaturePoint[movedContext.Axis] };
        }

        A.Transform(palette.ArmatureToTarget, armaturePoint, point);
        if (context is { } outputContext)
        {
            context = outputContext with { ModifierOutput = point[outputContext.Axis] };
        }

        if (refine)
        {
            palette.RefineInputPosition(position, groups, input, images, point, out var inputContext, token);
            if (context is { } completedContext)
            {
                context = completedContext with { InputContraction = inputContext };
            }
        }

        token.ThrowIfCancellationRequested();
        point.CopyTo(destination);
        diagnostic = context;
    }

    /// <summary>Requires exact destination insertion order and validates even zero-weight group identities.</summary>
    private static void ValidateGroups(ReadOnlySpan<BlendNativeSkinGroup> groups, int jointCount)
    {
        if (groups.Length > 4)
        {
            throw new NotSupportedException("The native four-slot skin path emits at most four Blender groups.");
        }

        var previous = -1;
        foreach (var group in groups)
        {
            if (group.Joint <= previous || group.Joint >= jointCount)
            {
                throw new ArgumentException("Blender groups must reference unique increasing palette joints.",
                    nameof(groups));
            }

            if (!float.IsFinite(group.Weight) || group.Weight < 0 || group.Weight > 1)
            {
                throw new ArgumentException("Blender group weights must be finite stored values in [0,1].",
                    nameof(groups));
            }

            previous = group.Joint;
        }
    }
}
