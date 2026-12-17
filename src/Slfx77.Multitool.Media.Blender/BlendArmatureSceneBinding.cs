// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Connects an original skin and checked static construction domains to Blender's actual runtime palette graph.</summary>
/// <remarks>
///     The importer must verify the supplied static bounds before saving. Skinned primitive objects and
///     armatures both have identity local transforms under mt_root; their world inverses and modifier products are
///     still executed and never algebraically canceled. Preparation encloses every inverse site of that graph (the
///     object world inverse, the modifier target-to-armature inverse and every edit-bone rest inverse) under the
///     binding's reciprocal schedule, and builds the measured input witness for true rest, so a graph that cannot be
///     enclosed still refuses the write. No palette is queried from these enclosures: the writer samples the saved file
///     instead. A qualified schedule holds only for the executable whose measurement selected it.
///     The retained static recipe and one query's temporary matrices are included in the memory charge.
/// </remarks>
internal sealed class BlendArmatureSceneBinding
{
    private const long MaximumBytes = 256L * 1024 * 1024;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    /// <summary>Encloses every static inverse site only after source, storage and work admission.</summary>
    private BlendArmatureSceneBinding(BlendNativeHierarchyLayout layout, BlendArmatureStaticBounds bounds,
        long retainedBytes, Action<int>? chargeWork, BlendInverseReciprocalSchedule schedule, CancellationToken token)
    {
        Layout = layout;
        StaticBounds = bounds;
        RetainedBytes = retainedBytes;
        InverseSchedule = schedule;
        var root = BlendMatrixEnvelope.FromAffine(BlendRootPrecision.Context(bounds.Source, bounds.OptionScale,
            bounds.EvaluatedRootEnvelope).ActualDestinationRoot);
        MeshWorld = ChildWorld(root, Identity, token);
        // Separate actual inversion/product steps remain even though both objects have the same input transform.
        BlendMatrixInverseWitness? worldInverse = null;
        BlendMatrixEnvelope armatureWorldInverse;
        if (bounds.RestChannelOwner is not null)
        {
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            armatureWorldInverse =
                BlendMatrixInverseBounds.EncloseObjectWorld(MeshWorld, schedule, out worldInverse, token);
        }
        else
        {
            armatureWorldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(MeshWorld, schedule, token);
        }

        var armatureToTarget = A.Product(MeshWorld, armatureWorldInverse, token);
        if (bounds.RestChannelOwner is { } measured)
        {
            _ = BlendMatrixInverseBounds.Enclose(armatureToTarget, schedule, out var inputWitness, token);
            if (inputWitness is not null)
            {
                var inputPointBounds = new BlendArmatureInputPointBounds(measured, inputWitness, armatureToTarget);
                if (worldInverse is not null)
                {
                    _ = inputPointBounds.WithObjectInverse(MeshWorld, worldInverse, schedule, chargeWork, token);
                }
            }
        }
        else
        {
            _ = BlendMatrixInverseBounds.Enclose(armatureToTarget, schedule, token);
        }

        for (var joint = 0; joint < bounds.JointNodeIndices.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            _ = BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromAffine(bounds.RestMatrices[joint]),
                schedule, out _, token);
        }
    }

    /// <summary>The exact original-node layout of the bound armature.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }

    /// <summary>The immutable static recipe that must be carried to, and enforced by, the package importer.</summary>
    internal BlendArmatureStaticBounds StaticBounds { get; }

    /// <summary>Actual skinned primitive mesh world, including the two identity-child products under the evaluated root.</summary>
    internal BlendMatrixEnvelope MeshWorld { get; }

    /// <summary>Conservative retained-plus-one-query byte charge, including borrowed static envelopes and recipe endpoints.</summary>
    internal long RetainedBytes { get; }

    /// <summary>The reciprocal schedule used by every inverse site of this binding.</summary>
    internal BlendInverseReciprocalSchedule InverseSchedule { get; }

    /// <summary>Prepares fixed bone and object inverse graphs without changing the source or importer rest selection.</summary>
    /// <param name="layout">Exact bounded destination hierarchy layout.</param>
    /// <param name="bounds">Source-associated static rest and helper domains that the importer must check.</param>
    /// <param name="token">Cancels bounded construction before publication.</param>
    /// <param name="chargeWork">Optional persistent complete-export accounting for preparation.</param>
    /// <param name="schedule">The reciprocal schedule of the executable that will evaluate this binding.</param>
    /// <returns>An immutable binding owner conditional on the recipe's actual storage checks.</returns>
    /// <exception cref="ArgumentException">The static recipe belongs to a different source.</exception>
    /// <exception cref="NotSupportedException">Memory admission or a complete native inverse graph refuses.</exception>
    internal static BlendArmatureSceneBinding Prepare(BlendNativeHierarchyLayout layout,
        BlendArmatureStaticBounds bounds,
        CancellationToken token, Action<int>? chargeWork = null,
        BlendInverseReciprocalSchedule schedule = BlendInverseReciprocalSchedule.Admitted)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(bounds);
        token.ThrowIfCancellationRequested();
        layout.RequireSource(bounds.Source);
        bounds.RestChannelOwner?.RequireLayout(layout);
        bounds.RequireSource(layout.Source, bounds.SkinIndex, bounds.OptionScale);
        var retained = EstimateRetainedBytes(bounds);
        chargeWork?.Invoke(checked(bounds.JointNodeIndices.Count * 2 + (bounds.RestChannelOwner is null ? 0 : 1)));
        token.ThrowIfCancellationRequested();
        var result = new BlendArmatureSceneBinding(layout, bounds, retained, chargeWork, schedule, token);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Reserves static preparation and one palette query before creating the complete-scene work owner.</summary>
    /// <param name="bounds">The immutable recipe whose retained endpoints and joint count determine storage.</param>
    /// <returns>A conservative byte charge including the recipe, inverses, helper factors and one query.</returns>
    /// <exception cref="NotSupportedException">The reservation exceeds the complete-scene 256 MiB allowance.</exception>
    internal static long EstimateRetainedBytes(BlendArmatureStaticBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        return EstimateRetainedBytes(bounds.JointNodeIndices.Count);
    }

    /// <summary>Reserves a binding and its static recipe before either owner has allocated palette arrays.</summary>
    /// <param name="jointCount">Original skin joint count, unchanged by preparation.</param>
    /// <returns>Conservative retained and one-query bytes for every palette lane.</returns>
    /// <exception cref="NotSupportedException">The joint domain or complete reservation exceeds its limit.</exception>
    internal static long EstimateRetainedBytes(int jointCount)
    {
        var retained = 16_384L + BlendArmatureChannelPointBounds.WorkingBytes +
                       BlendArmatureInputPointBounds.RetainedBytes + BlendArmatureInputPointBounds.MaximumBranchBytes +
                       BlendMatrixInverseWitness.RetainedBytes +
                       jointCount * (4096L + BlendArmatureChannelPointBounds.RetainedBytes +
                                     BlendMatrixInverseWitness.RetainedBytes) +
                       BlendArmatureStaticBounds.EstimateRetainedBytes(jointCount);
        if (retained > MaximumBytes)
        {
            throw SceneBoundResourceFailure.Create(
                "Blender armature preparation exceeds its 256 MiB retained and query allowance.");
        }

        return retained;
    }

    /// <summary>Matches solve_parenting: row-vector identity-basis times the stored parent-inverse/parent-world product.</summary>
    private static BlendMatrixEnvelope ChildWorld(BlendMatrixEnvelope parent, BlendMatrixEnvelope parentInverse,
        CancellationToken token)
    {
        return A.Product(Identity, A.Product(parentInverse, parent, token), token);
    }
}
