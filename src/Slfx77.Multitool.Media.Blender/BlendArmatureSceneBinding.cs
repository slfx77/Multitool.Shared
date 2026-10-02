// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Connects an original skin and checked static construction domains to Blender's actual runtime palette graph.</summary>
/// <remarks>The importer must verify the supplied static bounds before saving. Skinned primitive objects and
/// armatures both have identity local transforms under mt_root; their world inverses and modifier products are
/// still executed and never algebraically canceled. Animated joint worlds come from the same hierarchy window.
/// One query's temporary matrices and the retained static recipe are included in the memory charge. Callers must
/// add this charge to complete-scene preparation and retain at most one query per owner. Normals, morph positions,
/// primitive modifiers, source-weight fidelity and final writer admission remain separate obligations.</remarks>
internal sealed class BlendArmatureSceneBinding
{
    private const long MaximumBytes = 256L * 1024 * 1024;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private readonly BlendMatrixEnvelope[] _inverseBoneRests;
    private readonly BlendMatrixEnvelope[] _helpers;
    private readonly BlendMatrixEnvelope _armatureWorldInverse;
    private readonly BlendMatrixEnvelope _armatureToTarget;
    private readonly BlendMatrixEnvelope _targetToArmature;
    private readonly Action<int>? _chargeWork;

    /// <summary>Builds complete static factors only after source, storage and work admission.</summary>
    private BlendArmatureSceneBinding(BlendNativeHierarchyLayout layout, BlendArmatureStaticBounds bounds,
        long retainedBytes, Action<int>? chargeWork, CancellationToken token)
    {
        Layout = layout;
        StaticBounds = bounds;
        RetainedBytes = retainedBytes;
        _chargeWork = chargeWork;
        var root = BlendMatrixEnvelope.FromAffine(BlendRootPrecision.Context(bounds.Source, bounds.OptionScale).ActualDestinationRoot);
        MeshWorld = ChildWorld(root, Identity, token);
        // Separate actual inversion/product steps remain even though both objects have the same input transform.
        _armatureWorldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(MeshWorld, token);
        _armatureToTarget = A.ProductSequential(MeshWorld, _armatureWorldInverse, token);
        _targetToArmature = BlendMatrixInverseBounds.Enclose(_armatureToTarget, token);
        _inverseBoneRests = new BlendMatrixEnvelope[bounds.JointNodeIndices.Count];
        _helpers = new BlendMatrixEnvelope[_inverseBoneRests.Length];
        for (var joint = 0; joint < _helpers.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            _inverseBoneRests[joint] = BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromAffine(bounds.RestMatrices[joint]), token);
            _helpers[joint] = BlendMatrixEnvelope.FromAffine(bounds.HelperParentInverses[joint]);
        }
    }

    /// <summary>The exact original-node layout used by every supplied animation window.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }
    /// <summary>The immutable static recipe that must be carried to, and enforced by, the package importer.</summary>
    internal BlendArmatureStaticBounds StaticBounds { get; }
    /// <summary>Actual skinned primitive mesh world, including the two identity-child products under the evaluated root.</summary>
    internal BlendMatrixEnvelope MeshWorld { get; }
    /// <summary>Conservative retained-plus-one-query byte charge, including borrowed static envelopes and recipe endpoints.</summary>
    internal long RetainedBytes { get; }

    /// <summary>Prepares fixed bone and object inverse graphs without changing the source or importer rest selection.</summary>
    /// <param name="layout">Exact bounded destination hierarchy layout.</param>
    /// <param name="bounds">Source-associated static rest and helper domains that the importer must check.</param>
    /// <param name="token">Cancels bounded construction before publication.</param>
    /// <param name="chargeWork">Optional persistent complete-export accounting for preparation and every query.</param>
    /// <returns>An immutable binding owner conditional on the recipe's actual storage checks.</returns>
    /// <exception cref="ArgumentException">The static recipe belongs to a different source.</exception>
    /// <exception cref="NotSupportedException">Memory admission or a complete native inverse graph refuses.</exception>
    internal static BlendArmatureSceneBinding Prepare(BlendNativeHierarchyLayout layout, BlendArmatureStaticBounds bounds,
        CancellationToken token, Action<int>? chargeWork = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(bounds);
        token.ThrowIfCancellationRequested();
        layout.RequireSource(bounds.Source);
        bounds.RequireSource(layout.Source, bounds.SkinIndex, bounds.OptionScale);
        var retained = EstimateRetainedBytes(bounds);
        chargeWork?.Invoke(bounds.JointNodeIndices.Count);
        token.ThrowIfCancellationRequested();
        var result = new BlendArmatureSceneBinding(layout, bounds, retained, chargeWork, token);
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
        var retained = 16_384L + jointCount * 4096L + BlendArmatureStaticBounds.EstimateRetainedBytes(jointCount);
        if (retained > MaximumBytes)
            throw SceneBoundResourceFailure.Create("Blender armature preparation exceeds its 256 MiB retained and query allowance.");
        return retained;
    }

    /// <summary>Evaluates every helper and pose-channel product for the same original hierarchy window.</summary>
    /// <param name="window">The unchanged layout, source and output scale; stored joint worlds are already enclosed.</param>
    /// <param name="token">Cancels work admission, matrix traversal and result publication.</param>
    /// <returns>Full sixteen-lane runtime palette and modifier-space matrices for weighted-position comparison.</returns>
    /// <exception cref="ArgumentException">The window belongs to a different layout, source, scale or node domain.</exception>
    internal BlendArmatureDestinationPalette Enclose(BlendNativeHierarchyWindow window, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(window);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(Layout, window.Layout) || window.Hierarchy.Count != Layout.NodeCount ||
            !ReferenceEquals(StaticBounds.Source, window.SourcePose.Document))
            throw new ArgumentException("The Blender armature window must retain its exact prepared hierarchy layout.", nameof(window));
        StaticBounds.RequireSource(window.Layout.Source, StaticBounds.SkinIndex, window.OptionScale);
        _chargeWork?.Invoke(_helpers.Length);
        token.ThrowIfCancellationRequested();
        var worlds = new BlendMatrixEnvelope[_helpers.Length];
        for (var joint = 0; joint < worlds.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var parent = window.Hierarchy[StaticBounds.JointNodeIndices[joint]].DestinationRuntimeWorld;
            worlds[joint] = ChildWorld(BlendMatrixEnvelope.FromAffine(parent), _helpers[joint], token);
        }
        return BlendArmatureDestinationPalette.FromConstraintTargets(worlds, _inverseBoneRests,
            _armatureWorldInverse, _targetToArmature, _armatureToTarget, token);
    }

    /// <summary>Matches solve_parenting: row-vector identity-basis times the stored parent-inverse/parent-world product.</summary>
    private static BlendMatrixEnvelope ChildWorld(BlendMatrixEnvelope parent, BlendMatrixEnvelope parentInverse,
        CancellationToken token) => A.Product(Identity, A.Product(parentInverse, parent, token), token);
}
