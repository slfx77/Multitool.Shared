// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Connects an original skin and checked static construction domains to Blender's actual runtime palette graph.</summary>
/// <remarks>The importer must verify the supplied static bounds before saving. Skinned primitive objects and
/// armatures both have identity local transforms under mt_root; their world inverses and modifier products are
/// still executed and never algebraically canceled. Animated joint worlds come from the same hierarchy window;
/// measured rest channels and the input witness apply to true rest only, while unmeasured rest and every
/// animated window attach channel point witnesses built from that window's own joint worlds. Every palette without
/// the input witness carries the shared-coefficient modifier contraction, which uses no measured data.
/// Every inverse site uses the binding's reciprocal schedule; a qualified schedule holds only for the executable
/// whose measurement selected it, and the complete-scene owner records that premise in its fidelity rows.
/// One query's temporary matrices and the retained static recipe are included in the memory charge. Callers must
/// add this charge to complete-scene preparation and retain at most one query per owner. EncloseNormal compares
/// raw source and saved graph normals for that exact query; complete vertex/phase coverage, morph positions,
/// primitive modifiers, source-weight fidelity and final writer admission remain caller obligations.</remarks>
internal sealed class BlendArmatureSceneBinding
{
    private const long MaximumBytes = 256L * 1024 * 1024;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private readonly BlendMatrixEnvelope[] _inverseBoneRests;
    private readonly BlendMatrixInverseWitness?[] _inverseBoneWitnesses;
    private readonly BlendMatrixEnvelope[] _helpers;
    private readonly BlendMatrixEnvelope _armatureWorldInverse;
    private readonly BlendMatrixEnvelope _armatureToTarget;
    private readonly BlendMatrixEnvelope _targetToArmature;
    private readonly SceneAffineMatrixEnvelope _normalOutput;
    private readonly Action<int>? _chargeWork;
    private readonly BlendArmatureInputPointBounds? _inputPointBounds;

    /// <summary>Builds complete static factors only after source, storage and work admission.</summary>
    private BlendArmatureSceneBinding(BlendNativeHierarchyLayout layout, BlendArmatureStaticBounds bounds,
        long retainedBytes, Action<int>? chargeWork, BlendInverseReciprocalSchedule schedule, CancellationToken token)
    {
        Layout = layout;
        StaticBounds = bounds;
        RetainedBytes = retainedBytes;
        InverseSchedule = schedule;
        _chargeWork = chargeWork;
        var root = BlendMatrixEnvelope.FromAffine(BlendRootPrecision.Context(bounds.Source, bounds.OptionScale,
            bounds.EvaluatedRootEnvelope).ActualDestinationRoot);
        MeshWorld = ChildWorld(root, Identity, token);
        _normalOutput = DirectionMap(MeshWorld);
        // Separate actual inversion/product steps remain even though both objects have the same input transform.
        BlendMatrixInverseWitness? worldInverse = null;
        if (bounds.RestChannelOwner is not null)
        {
            _chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            _armatureWorldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(MeshWorld, schedule, out worldInverse, token);
        }
        else _armatureWorldInverse = BlendMatrixInverseBounds.EncloseObjectWorld(MeshWorld, schedule, token);
        _armatureToTarget = A.Product(MeshWorld, _armatureWorldInverse, token);
        if (bounds.RestChannelOwner is { } measured)
        {
            _targetToArmature = BlendMatrixInverseBounds.Enclose(_armatureToTarget, schedule, out var inputWitness, token);
            if (inputWitness is not null)
            {
                var inputPointBounds = new BlendArmatureInputPointBounds(measured, inputWitness, _armatureToTarget);
                _inputPointBounds = worldInverse is null ? inputPointBounds :
                    inputPointBounds.WithObjectInverse(MeshWorld, worldInverse, schedule, _chargeWork, token);
            }
        }
        else _targetToArmature = BlendMatrixInverseBounds.Enclose(_armatureToTarget, schedule, token);
        _inverseBoneRests = new BlendMatrixEnvelope[bounds.JointNodeIndices.Count];
        _inverseBoneWitnesses = new BlendMatrixInverseWitness?[_inverseBoneRests.Length];
        _helpers = new BlendMatrixEnvelope[_inverseBoneRests.Length];
        for (var joint = 0; joint < _helpers.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            _inverseBoneRests[joint] = BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromAffine(bounds.RestMatrices[joint]),
                schedule, out _inverseBoneWitnesses[joint], token);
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
    /// <summary>The reciprocal schedule used by every inverse site of this binding.</summary>
    internal BlendInverseReciprocalSchedule InverseSchedule { get; }

    /// <summary>Prepares fixed bone and object inverse graphs without changing the source or importer rest selection.</summary>
    /// <param name="layout">Exact bounded destination hierarchy layout.</param>
    /// <param name="bounds">Source-associated static rest and helper domains that the importer must check.</param>
    /// <param name="token">Cancels bounded construction before publication.</param>
    /// <param name="chargeWork">Optional persistent complete-export accounting for preparation and every query.</param>
    /// <param name="schedule">The reciprocal schedule of the executable that will evaluate this binding.</param>
    /// <returns>An immutable binding owner conditional on the recipe's actual storage checks.</returns>
    /// <exception cref="ArgumentException">The static recipe belongs to a different source.</exception>
    /// <exception cref="NotSupportedException">Memory admission or a complete native inverse graph refuses.</exception>
    internal static BlendArmatureSceneBinding Prepare(BlendNativeHierarchyLayout layout, BlendArmatureStaticBounds bounds,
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
            BlendArmatureInputPointBounds.RetainedBytes + BlendArmatureInputPointBounds.MaximumBranchBytes + BlendMatrixInverseWitness.RetainedBytes +
            jointCount * (4096L + BlendArmatureChannelPointBounds.RetainedBytes + BlendMatrixInverseWitness.RetainedBytes) +
            BlendArmatureStaticBounds.EstimateRetainedBytes(jointCount);
        if (retained > MaximumBytes)
            throw SceneBoundResourceFailure.Create("Blender armature preparation exceeds its 256 MiB retained and query allowance.");
        return retained;
    }

    /// <summary>Evaluates every helper and pose-channel product for the same original hierarchy window.</summary>
    /// <param name="window">The unchanged layout, source and output scale; stored joint worlds are already enclosed.</param>
    /// <param name="token">Cancels work admission, matrix traversal and result publication.</param>
    /// <returns>Full sixteen-lane runtime palette and modifier-space matrices for weighted-position comparison,
    /// with measured channels and input contraction for true rest or channel point witnesses otherwise.</returns>
    /// <exception cref="ArgumentException">The window belongs to a different layout, source, scale or node domain.</exception>
    internal BlendArmatureDestinationPalette Enclose(BlendNativeHierarchyWindow window, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(window);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(Layout, window.Layout) || window.Hierarchy.Count != Layout.NodeCount ||
            !ReferenceEquals(StaticBounds.Source, window.SourcePose.Document))
            throw new ArgumentException("The Blender armature window must retain its exact prepared hierarchy layout.", nameof(window));
        StaticBounds.RequireSource(window.Layout.Source, StaticBounds.SkinIndex, window.OptionScale);
        if (StaticBounds.EvaluatedRootEnvelope is { } measuredRoot)
            BlendRootPrecision.RequireSame(measuredRoot, window.Output.ActualDestinationRoot);
        _chargeWork?.Invoke(_helpers.Length);
        token.ThrowIfCancellationRequested();
        var worlds = new BlendMatrixEnvelope[_helpers.Length];
        for (var joint = 0; joint < worlds.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var parent = window.Hierarchy[StaticBounds.JointNodeIndices[joint]].DestinationRuntimeWorld;
            worlds[joint] = ChildWorld(BlendMatrixEnvelope.FromAffine(parent), _helpers[joint], token);
        }
        var palette = BlendArmatureDestinationPalette.FromConstraintTargets(worlds, _inverseBoneRests,
            _armatureWorldInverse, _targetToArmature, _armatureToTarget, token).ForWindow(this, window);
        if (window.SourcePose.AnimationIndex is null && StaticBounds.RestChannelOwner is { } measured)
        {
            _chargeWork?.Invoke(checked(_helpers.Length * 3));
            token.ThrowIfCancellationRequested();
            measured.RequireContained(palette.Channels, token);
            var completed = BlendArmatureDestinationPalette.FromRuntimeMatrices(measured.Matrices,
                palette.TargetToArmature, palette.ArmatureToTarget, token).ForWindow(this, window);
            return _inputPointBounds is null ? completed.WithModifierContraction(_chargeWork, token)
                : completed.WithInputPointBounds(_inputPointBounds, _chargeWork, token);
        }
        // The original complete graph remains authoritative for unmeasured rest and every animated window.
        // Reserve optional point-witness work before allocation; numerical fallback inside a witness must
        // never catch this persistent budget callback's failure.
        _chargeWork?.Invoke(checked(_helpers.Length * 4));
        token.ThrowIfCancellationRequested();
        var points = new BlendArmatureChannelPointBounds?[_helpers.Length];
        for (var joint = 0; joint < points.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var node = window.Hierarchy[StaticBounds.JointNodeIndices[joint]];
            points[joint] = BlendArmatureChannelPointBounds.TryCreate(_inverseBoneRests[joint], _helpers[joint],
                BlendMatrixEnvelope.FromAffine(node.DestinationRuntimeWorld), _armatureWorldInverse, palette.Channels[joint],
                _inverseBoneWitnesses[joint], node, window.Output, token);
        }
        return palette.WithPointBounds(points, _chargeWork, token).WithModifierContraction(_chargeWork, token);
    }

    /// <summary>Evaluates only the actual emitted groups, using their original static factors and selected runtime ancestors.</summary>
    internal BlendArmatureDestinationPalette EncloseSelected(BlendNativeHierarchyWindow window,
        IReadOnlyDictionary<int, SceneHierarchyNodeError> hierarchy, ReadOnlySpan<BlendNativeSkinGroup> groups,
        Action<int> charge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(window.Layout, Layout) || !ReferenceEquals(window.SourcePose.Document, StaticBounds.Source))
        {
            throw new ArgumentException("Selected armature channels require the exact original binding/window.", nameof(window));
        }
        StaticBounds.RequireSource(Layout.Source, StaticBounds.SkinIndex, window.OptionScale);
        charge(checked(groups.Length * 5));
        var worlds = new BlendMatrixEnvelope[groups.Length];
        var inverses = new BlendMatrixEnvelope[groups.Length];
        for (var index = 0; index < groups.Length; index++)
        {
            var joint = groups[index].Joint;
            var parent = hierarchy[StaticBounds.JointNodeIndices[joint]].DestinationRuntimeWorld;
            worlds[index] = ChildWorld(BlendMatrixEnvelope.FromAffine(parent), _helpers[joint], token);
            inverses[index] = _inverseBoneRests[joint];
        }
        var palette = BlendArmatureDestinationPalette.FromConstraintTargets(worlds, inverses,
            _armatureWorldInverse, _targetToArmature, _armatureToTarget, token);
        var points = new BlendArmatureChannelPointBounds?[groups.Length];
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var joint = groups[index].Joint;
            var node = hierarchy[StaticBounds.JointNodeIndices[joint]];
            points[index] = BlendArmatureChannelPointBounds.TryCreate(_inverseBoneRests[joint], _helpers[joint],
                BlendMatrixEnvelope.FromAffine(node.DestinationRuntimeWorld), _armatureWorldInverse,
                palette.Channels[index], _inverseBoneWitnesses[joint], node, window.Output, token);
        }
        return palette.WithPointBounds(points, charge, token).WithModifierContraction(charge, token);
    }

    /// <summary>Extends only this query's completed range proof with the same actual Blender skin/space factors.</summary>
    /// <param name="window">The unchanged source, hierarchy, output and native revision.</param>
    /// <param name="palette">Completed full-window channels produced by this binding for that exact query.</param>
    /// <param name="token">Cancels ownership checks and charged optional preparation.</param>
    /// <returns>Optional same-time motion; unavailable finite arithmetic retains the original range proof.</returns>
    internal SceneGranny2SkinMotion? TryPrepareMotion(BlendNativeHierarchyWindow window,
        BlendArmatureDestinationPalette palette, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(palette);
        palette.RequireWindow(this, window);
        if (!ReferenceEquals(window.Layout, Layout) || !ReferenceEquals(window.SourcePose.Document, StaticBounds.Source))
            throw new ArgumentException("Blender motion requires this exact source and layout.", nameof(window));
        StaticBounds.RequireSource(window.Layout.Source, StaticBounds.SkinIndex, window.OptionScale);
        if (StaticBounds.EvaluatedRootEnvelope is { } measuredRoot)
        {
            BlendRootPrecision.RequireSame(measuredRoot, window.Output.ActualDestinationRoot);
        }
        var motion = window.TryPrepareMotion(token);
        if (motion is null) return null;
        _chargeWork?.Invoke(checked(1 + _helpers.Length * 3));
        token.ThrowIfCancellationRequested();
        var helpers = new IReadOnlyList<SceneClockInterval>[_helpers.Length];
        var inverseRests = new IReadOnlyList<SceneClockInterval>[_helpers.Length];
        var channels = new IReadOnlyList<SceneClockInterval>[_helpers.Length];
        for (var joint = 0; joint < helpers.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            helpers[joint] = _helpers[joint].Components;
            inverseRests[joint] = _inverseBoneRests[joint].Components;
            channels[joint] = palette.Channels[joint].Components;
        }
        return motion.TryPrepareBlenderSkin(window.SourcePose, window.Output,
            StaticBounds.SkinIndex, StaticBounds.JointNodeIndices,
            helpers, inverseRests, _armatureWorldInverse.Components, _targetToArmature.Components,
            _armatureToTarget.Components, MeshWorld.Components, channels, token);
    }

    /// <summary>Compares original raw Granny normal execution with the saved native graph over one complete window.</summary>
    /// <param name="window">The exact current original source and Blender hierarchy window.</param>
    /// <param name="palette">The runtime palette obtained once from Enclose for this same binding and window.</param>
    /// <param name="nodeIndex">Original mesh placement bound to this skin; names are not used for identity.</param>
    /// <param name="primitiveIndex">Original primitive within that placement's mesh.</param>
    /// <param name="vertexIndex">Original vertex before point welding or corner reordering.</param>
    /// <param name="token">Cancels admission, source/native arithmetic and immutable result publication.</param>
    /// <returns>Both stored normal ranges and amplitudes with a complete ideal comparison-space angular bound.</returns>
    /// <exception cref="ArgumentException">A placement, palette, window or original vertex does not correspond.</exception>
    /// <exception cref="NotSupportedException">The normal policy, complete arithmetic or nonzero direction cannot be proved.</exception>
    /// <remarks>Uses the original four-byte slots for the source and their original decoded weights for the graph,
    /// never position groups or point representatives. Matrix ranges, clocks and static storage come from the existing
    /// prepared owner. Output conversion is ideal inverse transpose of each side's own map; this is not a claim about
    /// shader arithmetic, tangents, morph normals or pixels. A refusal can require subdivision by the existing coordinator.</remarks>
    internal SceneStoredNormalPairError EncloseNormal(BlendNativeHierarchyWindow window,
        BlendArmatureDestinationPalette palette, int nodeIndex, int primitiveIndex, int vertexIndex,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(palette);
        token.ThrowIfCancellationRequested();
        palette.RequireWindow(this, window);
        var source = Layout.Source;
        if ((uint)nodeIndex >= (uint)source.Nodes.Count)
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        var node = source.Nodes[nodeIndex];
        if (node.SkinIndex != StaticBounds.SkinIndex || node.MeshIndex is not { } meshIndex)
            throw new ArgumentException("The original mesh placement must use this prepared skin.", nameof(nodeIndex));
        var primitives = source.Meshes[meshIndex].Primitives;
        if ((uint)primitiveIndex >= (uint)primitives.Count)
            throw new ArgumentOutOfRangeException(nameof(primitiveIndex));
        var primitive = primitives[primitiveIndex];
        if ((uint)vertexIndex >= (uint)primitive.Vertices.Count)
            throw new ArgumentOutOfRangeException(nameof(vertexIndex));
        if (primitive.NormalMode != SceneNormalMode.Vertex || primitive.SkinInfluences is not { } influences ||
            influences.InfluencesPerVertex != 4 || influences.Granny2FourWeightBytes is not { } bytes ||
            primitive.MorphTargets.Any(static morph => morph.NormalDeltas is not null))
            throw new NotSupportedException("Complete native normal comparison requires original four-byte Vertex-normal inputs without morph normals.");
        _chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
        Span<int> joints = stackalloc int[4];
        Span<byte> originalBytes = stackalloc byte[4];
        Span<float> originalWeights = stackalloc float[4];
        for (var slot = 0; slot < 4; slot++)
        {
            var index = vertexIndex * 4 + slot;
            joints[slot] = influences.JointIndices[index];
            originalBytes[slot] = bytes[index];
            originalWeights[slot] = influences.Weights[index];
        }
        var normal = primitive.Vertices[vertexIndex].Normal;
        Span<B> original = stackalloc B[3];
        Span<B> raw = stackalloc B[3];
        Span<B> stored = stackalloc B[3];
        SceneGranny2SkinBounds.TransformDirectionDefined(normal, joints, originalBytes,
            window.SourcePose.SkinMatrices[StaticBounds.SkinIndex], original, token);
        BlendSkinNormalDestinationBounds.Enclose(normal, joints, originalWeights, palette, raw, stored, token);
        return SceneDirectionTransportCertificate.EncloseStoredNormalPair(original.ToArray(), stored.ToArray(),
            window.Output.IdealSourceTransform, _normalOutput, token);
    }

    /// <summary>Retains the actual upper block for ideal normal conversion without altering or inverting runtime matrix storage.</summary>
    /// <param name="matrix">The actual mesh world including the executed conversion root.</param>
    /// <returns>An affine carrier of only the nine direction-map lanes; translation and homogeneous terms are not consumed.</returns>
    private static SceneAffineMatrixEnvelope DirectionMap(BlendMatrixEnvelope matrix)
    {
        var lanes = new B[16];
        for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
                lanes[row * 4 + column] = matrix.Components[row * 4 + column];
        lanes[15] = B.Exact(1);
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Matches solve_parenting: row-vector identity-basis times the stored parent-inverse/parent-world product.</summary>
    private static BlendMatrixEnvelope ChildWorld(BlendMatrixEnvelope parent, BlendMatrixEnvelope parentInverse,
        CancellationToken token) => A.Product(Identity, A.Product(parentInverse, parent, token), token);
}
