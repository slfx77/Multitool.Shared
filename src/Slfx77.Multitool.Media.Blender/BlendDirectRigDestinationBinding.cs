// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Prepares actual direct-bone rest, parent and modifier operations once for repeated window queries.</summary>
/// <remarks>Conditional on final native operand checks and already qualified local matrix images. Stored rest
/// operands come from this set's native readback, not inverse-parent reconstruction. Inverses retain the complete
/// admitted native reciprocal schedule and all sixteen output lanes. This owner never invokes the numeric point
/// predictor or accepts legacy constraint-based geometry evidence. One bounded query is allocated at a time.</remarks>
internal sealed class BlendDirectRigDestinationBinding
{
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private readonly int[] _parents;
    private readonly int[] _order;
    private readonly BlendMatrixEnvelope[] _offsets;
    private readonly BlendMatrixEnvelope[] _inverseRest;
    private readonly BlendMatrixEnvelope _targetToArmature;
    private readonly BlendMatrixEnvelope _armatureToTarget;
    private readonly Action<int>? _chargeWork;

    internal BlendDirectRigDestinationBinding(BlendDirectRigSet set, int skinIndex, CancellationToken token)
        : this(set, skinIndex, BlendInverseProfile.Admitted, token)
    {
    }

    internal BlendDirectRigDestinationBinding(BlendDirectRigSet set, int skinIndex, BlendInverseProfile inverseProfile,
        CancellationToken token)
        : this(set, skinIndex, inverseProfile, null, token)
    {
    }

    /// <summary>Retains the current query owner's charge for the shared modifier contraction.</summary>
    internal BlendDirectRigDestinationBinding(BlendDirectRigSet set, int skinIndex, BlendInverseProfile inverseProfile,
        Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(inverseProfile);
        token.ThrowIfCancellationRequested();
        if ((uint)skinIndex >= (uint)set.Rigs.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(skinIndex));
        }
        Set = set;
        _chargeWork = chargeWork;
        Candidate = set.Rigs[skinIndex];
        var rest = set.Rests[skinIndex];
        var native = rest.NativeParenting ?? throw new NotSupportedException(
            "Direct native parenting requires measured local bone matrices and stored parent lengths.");
        _parents = Candidate.ParentJoints.ToArray();
        _order = ParentOrder(_parents, token);
        if (native.LocalMatrices.Count != _parents.Length || native.Lengths.Count != _parents.Length)
        {
            throw new ArgumentException("Native parenting operands belong to an incomplete palette.", nameof(set));
        }
        _offsets = new BlendMatrixEnvelope[_parents.Length];
        _inverseRest = new BlendMatrixEnvelope[_parents.Length];
        for (var joint = 0; joint < _parents.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            if (rest.Stored[joint] != Candidate.ActualRest[joint] || (rest.Parents[joint] ?? -1) != _parents[joint])
            {
                throw new ArgumentException("Measured rest and action owners have different native bone data.", nameof(set));
            }
            var stored = BlendMatrixEnvelope.FromMatrix(rest.Stored[joint]);
            _inverseRest[joint] = BlendMatrixInverseBounds.Enclose(stored, inverseProfile.Schedule, token);
            if (_parents[joint] < 0)
            {
                _offsets[joint] = stored;
            }
            else
            {
                var lanes = BlendMatrixEnvelope.FromMatrix(native.LocalMatrices[joint]).Components.ToArray();
                lanes[13] = A.Store(A.Sum(A.Input(lanes[13]), A.Input(B.Exact(native.Lengths[_parents[joint]]))));
                _offsets[joint] = new BlendMatrixEnvelope(lanes);
            }
        }
        // The direct package carries these native bits, and its final importer requires the same evaluated root.
        Output = BlendRootPrecision.Context(set.Source, set.OptionScale,
            SceneAffineMatrixEnvelope.FromMatrix(rest.EvaluatedRoot));
        var root = BlendMatrixEnvelope.FromAffine(Output.ActualDestinationRoot);
        // Both identity-child products execute; equal armature/mesh roots do not cancel their inverse/product graph.
        MeshWorld = A.Product(Identity, A.Product(Identity, root, token), token);
        var meshInverse = BlendMatrixInverseBounds.EncloseObjectWorld(MeshWorld, inverseProfile.Schedule, token);
        _armatureToTarget = A.Product(MeshWorld, meshInverse, token);
        _targetToArmature = BlendMatrixInverseBounds.Enclose(_armatureToTarget, inverseProfile.Schedule, token);
        token.ThrowIfCancellationRequested();
    }

    internal BlendDirectRigSet Set { get; }
    internal BlendDirectRigActions Candidate { get; }
    internal BlendMatrixEnvelope MeshWorld { get; }
    internal SceneHierarchyOutputTransform Output { get; }
    internal long RetainedBytes => 4096L + _parents.Length * 8192L;

    /// <summary>Propagates one smooth motion phase through the measured native parenting graph.</summary>
    internal SceneScalarTaylorNode[] MotionChannels(BlendDirectRigDestinationWindow window,
        SceneScalarTaylorNode[] properties, CancellationToken token)
    {
        var poses = new SceneScalarTaylorNode[_parents.Length][];
        var channels = new SceneScalarTaylorNode[checked(_parents.Length * 16)];
        foreach (var joint in _order)
        {
            token.ThrowIfCancellationRequested();
            var parent = _parents[joint];
            var local = BlendDirectRigPoseMotion.Local(properties.AsSpan(joint * 10, 10),
                window.Local.Matrices[joint], token);
            var transform = SceneGranny2SkinMotion.BlenderConstant(_offsets[joint].Components);
            if (parent >= 0)
            {
                transform = SceneGranny2SkinMotion.BlenderProduct(transform, poses[parent], token);
            }
            poses[joint] = BlendDirectRigPoseMotion.Pose(local, transform, parent < 0, token);
            SceneMotionRuntimeImages.ContractErrors(poses[joint], window.Poses[joint].Components, token);
            var inverse = SceneGranny2SkinMotion.BlenderConstant(_inverseRest[joint].Components);
            var channel = SceneGranny2SkinMotion.BlenderProduct(inverse, poses[joint], token);
            SceneMotionRuntimeImages.ContractErrors(channel, window.Palette.Channels[joint].Components, token);
            channel.CopyTo(channels, joint * 16);
        }
        return channels;
    }

    /// <summary>Encloses actual authored controls over one closed clip window before native hierarchy propagation.</summary>
    /// <remarks>Local arithmetic refusal and cancellation propagate; the numeric point predictor is never used.
    /// Final native operand checks and complete source/surface comparison remain independent obligations.</remarks>
    internal BlendDirectRigDestinationWindow Enclose(BlendDirectRigEvaluator evaluator, int sourceClip,
        float startSeconds, float stopSeconds, CancellationToken token)
    {
        RequireEvaluator(evaluator, token);
        return Enclose(BlendDirectRigLocalBounds.Enclose(evaluator, sourceClip, startSeconds, stopSeconds, token), token);
    }

    /// <summary>Encloses the actual unanimated bone defaults through the same native hierarchy and modifier graph.</summary>
    internal BlendDirectRigDestinationWindow EncloseRest(BlendDirectRigEvaluator evaluator, CancellationToken token)
    {
        RequireEvaluator(evaluator, token);
        return Enclose(BlendDirectRigLocalBounds.EncloseRest(evaluator, token), token);
    }

    /// <summary>Rejects unrelated stored controls before any local range construction is admitted.</summary>
    private void RequireEvaluator(BlendDirectRigEvaluator evaluator, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(evaluator.Candidate, Candidate))
        {
            throw new ArgumentException("The evaluator must own this exact prepared direct candidate.", nameof(evaluator));
        }
    }

    /// <summary>Propagates every joint once in parent order and returns original-order native deformation channels.</summary>
    internal BlendDirectRigDestinationWindow Enclose(BlendDirectRigLocalWindow local, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(local);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(local.Evaluator.Candidate, Candidate) || local.Matrices.Count != _parents.Length)
        {
            throw new ArgumentException("Local matrices belong to a different direct candidate.", nameof(local));
        }
        var poses = new BlendMatrixEnvelope[_parents.Length];
        var channels = new BlendMatrixEnvelope[_parents.Length];
        var poseImages = new IReadOnlyList<BlendMatrixEnvelope>[_parents.Length];
        foreach (var joint in _order)
        {
            token.ThrowIfCancellationRequested();
            var parent = _parents[joint];
            var bases = local.Alternatives?[joint] ?? Array.AsReadOnly(new[] { local.Matrices[joint] });
            var parentImages = parent < 0 ? null : poseImages[parent];
            if (bases.Count * (parentImages?.Count ?? 1) > BlendDirectRigLocalAlternatives.MaximumCount)
            {
                // Keep each parent outcome together through multiplication. Every local basis
                // contributes to its parent image before that image is stored for the next joint.
                poseImages[joint] = ComposeByParent(bases, parentImages!, _offsets[joint], token);
            }
            else
            {
                poseImages[joint] = ComposeImages(bases, parentImages, _offsets[joint], token);
            }
            poses[joint] = Hull(poseImages[joint], token);
            if (poseImages[joint].Count == 1)
            {
                channels[joint] = A.Product(_inverseRest[joint], poses[joint], token);
            }
            else
            {
                var channelImages = new BlendMatrixEnvelope[poseImages[joint].Count];
                for (var image = 0; image < channelImages.Length; image++)
                {
                    channelImages[image] = A.Product(_inverseRest[joint], poseImages[joint][image], token);
                }
                // Preserve the whole-matrix alternative through inverse-rest multiplication before taking a lane hull.
                channels[joint] = Hull(channelImages, token);
            }
        }
        // Both routes execute the same modifier movement. Its contraction uses this call's input and channel
        // images, requires no legacy hierarchy witness, and only intersects the complete original enclosure.
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices(channels, _targetToArmature, _armatureToTarget, token)
            .WithModifierContraction(_chargeWork, token);
        token.ThrowIfCancellationRequested();
        return new BlendDirectRigDestinationWindow(this, local, palette, Array.AsReadOnly(poses));
    }

    /// <summary>Propagates every admitted parent/local combination without selecting a native normalization outcome.</summary>
    private static BlendMatrixEnvelope[] ComposeImages(IReadOnlyList<BlendMatrixEnvelope> bases,
        IReadOnlyList<BlendMatrixEnvelope>? parents, BlendMatrixEnvelope offset, CancellationToken token)
    {
        var images = new BlendMatrixEnvelope[bases.Count * (parents?.Count ?? 1)];
        var written = 0;
        for (var parent = 0; parent < (parents?.Count ?? 1); parent++)
        {
            var transform = parents is null ? offset : A.Product(offset, parents[parent], token);
            foreach (var basis in bases)
            {
                token.ThrowIfCancellationRequested();
                images[written++] = BlendDirectRigParentArithmetic.Pose(basis, transform, parents is null, token);
            }
        }
        return images;
    }

    private static BlendMatrixEnvelope[] ComposeByParent(IReadOnlyList<BlendMatrixEnvelope> bases,
        IReadOnlyList<BlendMatrixEnvelope> parents, BlendMatrixEnvelope offset, CancellationToken token)
    {
        var images = new BlendMatrixEnvelope[parents.Count];
        var localImages = new BlendMatrixEnvelope[bases.Count];
        for (var parent = 0; parent < parents.Count; parent++)
        {
            var transform = A.Product(offset, parents[parent], token);
            for (var basis = 0; basis < bases.Count; basis++)
            {
                localImages[basis] = BlendDirectRigParentArithmetic.Pose(bases[basis], transform, false, token);
            }
            images[parent] = Hull(localImages, token);
        }
        return images;
    }

    /// <summary>Joins completed finite native images without changing their homogeneous borders.</summary>
    private static BlendMatrixEnvelope Hull(IReadOnlyList<BlendMatrixEnvelope> images, CancellationToken token)
    {
        if (images.Count == 1)
        {
            return images[0];
        }
        var lanes = images[0].Components.ToArray();
        for (var image = 1; image < images.Count; image++)
        {
            token.ThrowIfCancellationRequested();
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                lanes[lane] = A.Union(lanes[lane], images[image].Components[lane]);
            }
        }
        return new BlendMatrixEnvelope(lanes);
    }

    /// <summary>Visits a bounded complete forest without assuming skin-palette order is parent-first.</summary>
    private static int[] ParentOrder(int[] parents, CancellationToken token)
    {
        if (parents.Length is < 1 or > 4096)
        {
            throw new NotSupportedException("Direct native parenting requires one through 4096 joints.");
        }
        foreach (var parent in parents)
        {
            token.ThrowIfCancellationRequested();
            if (parent < -1 || parent >= parents.Length)
            {
                throw new ArgumentException("Direct native bone parent indices are invalid.", nameof(parents));
            }
        }
        var states = new byte[parents.Length];
        var path = new int[parents.Length];
        var order = new int[parents.Length];
        var written = 0;
        for (var first = 0; first < parents.Length; first++)
        {
            var current = first;
            var depth = 0;
            while (current >= 0 && states[current] != 2)
            {
                token.ThrowIfCancellationRequested();
                if (states[current] == 1 || parents[current] < -1 || parents[current] >= parents.Length)
                {
                    throw new ArgumentException("Direct native bone parents are invalid or cyclic.", nameof(parents));
                }
                states[current] = 1;
                path[depth++] = current;
                current = parents[current];
            }
            while (depth > 0)
            {
                current = path[--depth];
                states[current] = 2;
                order[written++] = current;
            }
        }
        return order;
    }
}
