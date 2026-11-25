// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using static Slfx77.Multitool.Media.Blender.Package.BlenderPackageValues;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Maps a complete source-associated direct rig candidate without evaluating or resampling its controls.</summary>
internal static class BlenderPackageDirectRigMapper
{
    /// <summary>Requires the separate direct representation and refuses any legacy hierarchy certificate beside it.</summary>
    /// <param name="request">The exact document, options, direct candidate and feature report.</param>
    /// <param name="token">Cancellation before retained-source checks.</param>
    /// <exception cref="ArgumentException">
    ///     The report is not the direct preparation's own pre-sampling report (<see cref="BlendSavedPoseRows" />).
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     A legacy bind, hierarchy, geometry or sampled matrix-controller route is mixed in.
    /// </exception>
    /// <remarks>
    ///     A writer package carries its direct preparation, and its geometry and world rows must be exactly the rows
    ///     pending the saved-file sample that the preparation resolves; no proof evidence is expected or accepted. A
    ///     bare candidate without a preparation (an inspection or test package) may carry no geometry row at all.
    /// </remarks>
    internal static void Require(BlenderPackageRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (request.DirectRigs is not { } direct)
        {
            return;
        }

        direct.RequireSource(request.Document, request.Options.Scale, token);
        if (request.DirectPreparation is { } preparation)
        {
            preparation.RequireSource(request.Document, request.Options.Scale, direct, token);
            BlendDirectRigFidelity.Require(preparation, request.Fidelity, token);
        }

        if (request.NativeHierarchyLayout is not null || request.StaticArmatureBounds is not null ||
            request.SampledNative is not null ||
            request.BindProjections.Any(static item => item is not null) ||
            request.Fidelity.Rows.Any(row =>
                (request.DirectPreparation is null &&
                 row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal)) ||
                row.ReasonCode is "bind-native-measured" or "node-world-composition-bounded"
                    or "native-geometry-raw-weights"))
        {
            throw new NotSupportedException(
                "Direct armature actions cannot use legacy bind, hierarchy or native geometry evidence.");
        }
    }

    /// <summary>Retains original palettes and clip order, and plans bounded little-endian numeric spans.</summary>
    /// <param name="direct">Complete immutable preparation associated with the original scene.</param>
    /// <param name="entries">Existing deterministic package stream plan.</param>
    /// <param name="token">Cancels between skins, clips and channels.</param>
    /// <returns>Complete ordered armature declarations; no legacy animation channels are emitted.</returns>
    internal static IReadOnlyList<BlenderPackageDirectRigManifest> Map(BlendDirectRigSet direct,
        List<BlenderPackageEntry> entries, CancellationToken token)
    {
        var result = new List<BlenderPackageDirectRigManifest>(direct.Rigs.Count);
        for (var skinIndex = 0; skinIndex < direct.Rigs.Count; skinIndex++)
        {
            token.ThrowIfCancellationRequested();
            var rig = direct.Rigs[skinIndex];
            var rest = direct.Rests[skinIndex];
            var actions = new List<BlenderPackageDirectActionManifest>(rig.Actions.Count);
            foreach (var action in rig.Actions)
            {
                token.ThrowIfCancellationRequested();
                var channels = new List<BlenderPackageDirectChannelManifest>(action.Channels.Count);
                foreach (var channel in action.Channels)
                {
                    token.ThrowIfCancellationRequested();
                    var prefix = "streams/direct_rig_" + skinIndex.ToString("D4", CultureInfo.InvariantCulture) +
                                 "_animation_" + action.SourceClip.ToString("D4", CultureInfo.InvariantCulture) +
                                 "_channel_" + channels.Count.ToString("D4", CultureInfo.InvariantCulture);
                    var bezier = channel.SegmentInterpolations.Contains("BEZIER", StringComparer.Ordinal);
                    channels.Add(new BlenderPackageDirectChannelManifest(channel.Joint, channel.Property,
                        Add(entries, prefix + ".times.bin", channel.Times, 1),
                        Add(entries, prefix + ".values.bin", channel.Values, channel.Width),
                        channel.SegmentInterpolations,
                        bezier ? Add(entries, prefix + ".left.times.bin", channel.HandleLeftTimes, 1) : null,
                        bezier ? Add(entries, prefix + ".right.times.bin", channel.HandleRightTimes, 1) : null,
                        bezier ? Add(entries, prefix + ".left.values.bin", channel.HandleLeftValues, channel.Width) : null,
                        bezier ? Add(entries, prefix + ".right.values.bin", channel.HandleRightValues, channel.Width) : null));
                }
                actions.Add(new BlenderPackageDirectActionManifest(action.SourceClip, action.Name,
                    action.DurationSeconds, channels.AsReadOnly()));
            }
            result.Add(new BlenderPackageDirectRigManifest(skinIndex, direct.Source.Skins[skinIndex].JointNodeIndices,
                rest.Parents, rest.Requested.Select(static matrix => (IReadOnlyList<float>)ToArray(matrix)).ToArray(),
                rest.Stored.Select(static matrix => (IReadOnlyList<float>)ToArray(matrix)).ToArray(), rest.Lengths,
                rig.RestLocal.Select(static pose => new BlenderPackageDirectPoseManifest(pose.Location,
                    pose.RotationQuaternion, pose.Scale)).ToArray(), actions.AsReadOnly())
            {
                EvaluatedRoot = ToArray(rest.EvaluatedRoot),
                NativeParenting = rest.NativeParenting is { } native
                    ? new BlenderPackageDirectParentingManifest(1, "FULL_LOCAL_UNCONNECTED",
                        native.LocalMatrices.Select(static matrix => (IReadOnlyList<float>)ToArray(matrix)).ToArray(), native.Lengths)
                    : null,
                Granny1Binds = Granny1Binds(direct.Source, skinIndex, token)
            });
        }
        token.ThrowIfCancellationRequested();
        return result.AsReadOnly();
    }

    /// <summary>The Granny 1 bind metadata of each palette joint, or null when no joint has a Granny 1 bind.</summary>
    private static IReadOnlyList<string?>? Granny1Binds(ModelDocument source, int skin, CancellationToken token)
    {
        string?[]? result = null;
        var joints = source.Skins[skin].JointNodeIndices;
        for (var joint = 0; joint < joints.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            if (BlendDirectRigJointFrame.Create(source, joints[joint], token)?.Granny1Bind is { } bind)
            {
                result ??= new string?[joints.Count];
                result[joint] = BlendDirectRigJointFrame.Metadata(bind, token);
            }
        }

        return result is null ? null : Array.AsReadOnly(result);
    }

    /// <summary>Writes the prepared immutable scalar sequence exactly while describing its real vector width.</summary>
    private static BlenderPackageStreamManifest Add(List<BlenderPackageEntry> entries, string path,
        IReadOnlyList<float> values, int width)
    {
        entries.Add(new BlenderPackageEntry(path,
            (stream, token) => BlenderPackageStreams.WriteSingleAsync(stream, values, token), false));
        return new BlenderPackageStreamManifest(path, "Float32", width, values.Count / width,
            checked(width * sizeof(float)), (long)values.Count * sizeof(float));
    }
}
