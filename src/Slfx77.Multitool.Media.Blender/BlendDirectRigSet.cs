// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns editable pose actions and the native rests used to derive them for one complete source.</summary>
/// <remarks>Construction verifies structural correspondence. Geometry fidelity belongs to the comparison of this
/// particular candidate with its source, independently of the matrix writer.</remarks>
internal sealed class BlendDirectRigSet
{
    private BlendDirectRigSet(ModelDocument source, double optionScale, BlendDirectRigRest[] rests,
        BlendDirectRigActions[] rigs)
    {
        Source = source;
        OptionScale = optionScale;
        Rests = Array.AsReadOnly(rests);
        Rigs = Array.AsReadOnly(rigs);
    }

    internal ModelDocument Source { get; }
    internal double OptionScale { get; }
    internal IReadOnlyList<BlendDirectRigRest> Rests { get; }
    internal IReadOnlyList<BlendDirectRigActions> Rigs { get; }
    internal BlendWriterEnvironment? NativeEnvironment { get; private init; }

    /// <summary>Builds a clock-budget fallback against the same measured rests, retaining exact original knot times.</summary>
    /// <remarks>Affordable candidates are unchanged. Construction or later geometric refusal can still use
    /// the original candidate and its existing time-lattice route under the same writer deadline.</remarks>
    internal BlendDirectRigSet WithLinearChords(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (BlendDirectRigClockBounds.HasAffordableClocks(this, token))
        {
            return this;
        }
        return Create(Source, OptionScale, Rests, NativeEnvironment, true, token) ?? this;
    }

    /// <summary>Replaces only an unaffordable complete clock request with a separately qualified editable candidate.</summary>
    /// <remarks>The source and its playback duration remain unchanged. This is construction, never acceptance;
    /// surface and world comparisons must still enclose this candidate at the original source times.</remarks>
    internal BlendDirectRigSet WithAffordableClocks(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (BlendDirectRigClockBounds.HasAffordableClocks(this, token) ||
            Source.Animations.Any(static clip => clip.Events.Count != 0) ||
            !BlendDirectRigTimeLattice.TryCreate(Rigs, token, out var rigs))
        {
            return this;
        }
        return new BlendDirectRigSet(Source, OptionScale, Rests.ToArray(), rigs)
        {
            NativeEnvironment = NativeEnvironment
        };
    }

    /// <summary>Measures the intended edit bones once and converts each clip against those actual rests.
    /// A source that needs object animation stays on its existing writer path.</summary>
    internal static async Task<BlendDirectRigSet?> TryPrepareAsync(ModelDocument source, double optionScale,
        BlendWriterEnvironment environment, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!SupportsSource(source, token))
        {
            return null;
        }
        var rests = await BlendArmatureNativePreparation.PrepareDirectAsync(source, optionScale, environment, token)
            .ConfigureAwait(false);
        return Create(source, optionScale, rests, environment, token);
    }

    /// <summary>Checks the source against the direct importer before starting the native rest measurement.</summary>
    internal static bool SupportsSource(ModelDocument source, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        token.ThrowIfCancellationRequested();
        if (source.Skins.Count == 0 || source.Animations.Count == 0 || source.Cameras.Count > 0 ||
            source.LayerSets.Count > 0 || source.ReflectedFaces is not null)
        {
            return false;
        }

        var boneNodes = new HashSet<int>();
        foreach (var skin in source.Skins)
        {
            token.ThrowIfCancellationRequested();
            if (skin.BindMode != SceneSkinBindMode.InverseBind || skin.JointNodeIndices.Count == 0 ||
                skin.InverseBindMatrices.Count != skin.JointNodeIndices.Count)
            {
                return false;
            }
            foreach (var node in skin.JointNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)node >= (uint)source.Nodes.Count || source.Nodes[node].Granny2Transform is null)
                {
                    return false;
                }
                boneNodes.Add(node);
            }
        }
        if (!BlendDirectRigSourceHierarchy.TryParents(source, boneNodes, out _, token))
        {
            return false;
        }
        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (!node.Visible || node.CameraIndex.HasValue || node.Presentation is not null ||
                node.Billboard is not null || node.RigidSkinBinding is not null ||
                node.WorldComposition != SceneWorldComposition.Standard ||
                (node.MeshIndex.HasValue && !node.SkinIndex.HasValue))
            {
                return false;
            }
        }
        foreach (var mesh in source.Meshes)
        {
            foreach (var primitive in mesh.Primitives)
            {
                token.ThrowIfCancellationRequested();
                if (primitive.MorphTargets.Count != 0 || primitive.SkinInfluences is null)
                {
                    return false;
                }
            }
        }
        foreach (var clip in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (clip.Clock is not null || clip.MorphTracks.Count != 0 || clip.MorphTargetTracks.Count != 0 ||
                clip.TransformTracks.Count != 0 || clip.TransformBases.Count != 0 ||
                clip.EulerRotationTracks.Count != 0 || clip.PropertyTracks.Count != 0)
            {
                return false;
            }
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Clock is not null || track.Granny2Srt is null || !boneNodes.Contains(track.NodeIndex))
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>Converts the complete ordered skin and clip arrays, returning null for an unsupported source.
    /// A native readback with an inconsistent skin or parent identity fails as invalid data.</summary>
    internal static BlendDirectRigSet? TryCreate(ModelDocument source, double optionScale,
        IReadOnlyList<BlendDirectRigRest> rests, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(rests);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(optionScale);
        if (!double.IsFinite(optionScale))
        {
            throw new ArgumentOutOfRangeException(nameof(optionScale));
        }
        if (!SupportsSource(source, token))
        {
            return null;
        }
        return Create(source, optionScale, rests, null, token);
    }

    private static BlendDirectRigSet? Create(ModelDocument source, double optionScale,
        IReadOnlyList<BlendDirectRigRest> rests, BlendWriterEnvironment? environment, CancellationToken token) =>
        Create(source, optionScale, rests, environment, false, token);

    private static BlendDirectRigSet? Create(ModelDocument source, double optionScale,
        IReadOnlyList<BlendDirectRigRest> rests, BlendWriterEnvironment? environment, bool linearChords,
        CancellationToken token)
    {
        if (rests.Count != source.Skins.Count)
        {
            throw new InvalidDataException("The native rest measurement must cover every source skin.");
        }
        var measured = rests.ToArray();
        var rigs = new BlendDirectRigActions[measured.Length];
        long scalarKeys = 0;
        long streamBytes = 0;
        for (var skin = 0; skin < measured.Length; skin++)
        {
            token.ThrowIfCancellationRequested();
            var rest = measured[skin];
            if (!BlendDirectRigChannels.TryCreate(source, skin, rest.Requested, rest.Stored,
                out var candidate, out _, linearChords: linearChords, token: token))
            {
                return null;
            }
            var rig = candidate!;
            if (skin != 0 && rest.EvaluatedRoot != measured[0].EvaluatedRoot)
            {
                throw new InvalidDataException("Direct rigs in a single scene must share the native root transform.");
            }
            if (rest.Parents.Count != rig.ParentJoints.Count || rest.Lengths.Count != rig.ParentJoints.Count)
            {
                throw new InvalidDataException("The direct rig is missing a measured bone parent or length.");
            }
            for (var joint = 0; joint < rig.ParentJoints.Count; joint++)
            {
                if ((rest.Parents[joint] ?? -1) != rig.ParentJoints[joint])
                {
                    throw new InvalidDataException("Measured edit-bone parenting differs from the source action.");
                }
            }
            foreach (var action in rig.Actions)
            {
                token.ThrowIfCancellationRequested();
                foreach (var channel in action.Channels)
                {
                    var bezier = channel.SegmentInterpolations.Contains("BEZIER", StringComparer.Ordinal);
                    scalarKeys += (long)channel.Times.Count * channel.Width;
                    streamBytes += (long)channel.Times.Count * (channel.Width + 1) * sizeof(float) * (bezier ? 3 : 1);
                    if (scalarKeys > BlendDirectRigChannelCurves.MaximumKeys || streamBytes > BlendDirectRigChannels.MaximumBytes)
                    {
                        return null;
                    }
                }
            }
            rigs[skin] = rig;
        }

        // A single source track can drive more than one original skin. The union must still
        // account for every original track before the object-animation table can be omitted.
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            token.ThrowIfCancellationRequested();
            var covered = new HashSet<int>();
            foreach (var rig in rigs)
            {
                covered.UnionWith(rig.Actions[clip].SourceMatrixTracks);
            }
            if (covered.Count != source.Animations[clip].MatrixTracks.Count)
            {
                return null;
            }
        }
        return new BlendDirectRigSet(source, optionScale, measured, rigs) { NativeEnvironment = environment };
    }

    /// <summary>Checks the exact immutable source and option scale before using prepared control data.</summary>
    internal void RequireSource(ModelDocument source, double optionScale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(source, Source) || BitConverter.DoubleToInt64Bits(OptionScale) != BitConverter.DoubleToInt64Bits(optionScale))
        {
            throw new ArgumentException("The direct rig candidate belongs to a different document or output scale.", nameof(source));
        }
    }
}
