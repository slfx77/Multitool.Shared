// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Plans bounded animation streams directly from the document, without a GLB dependency or intermediate export.</summary>
internal static class BlenderPackageAnimationMapper
{
    /// <summary>Maps only complete admitted clips and appends their deferred immutable numeric streams.</summary>
    /// <param name="document">The structurally validated source with complete animation metadata.</param>
    /// <param name="entries">Receives the deferred, immutable numeric streams in source order.</param>
    /// <param name="token">Cancels traversal and preparation before publishing a complete layout.</param>
    /// <param name="preparation">Optional bounded reuse of the SRT buffers validated by admission.</param>
    /// <param name="nativeGeometryResult">
    ///     Exact completed native geometry, layout and emitted lanes; null retains ordinary
    ///     clip admission.
    /// </param>
    /// <param name="unverifiedLayout">
    ///     The explicit layout of a package without completed evidence, used in place of completed geometry's layout:
    ///     a matrix-controller write that is sampled after saving, or the UNVERIFIED diagnostic test seam; null
    ///     otherwise.
    /// </param>
    /// <returns>Independent clip manifests retaining their original identities and metadata.</returns>
    /// <remarks>
    ///     Completed native geometry uses its exact layout and measured emitted lanes and refuses every unsupported
    ///     clip; a layout without completed evidence classifies and refuses clips the same way without claiming any
    ///     evidence.
    ///     Otherwise the skin and camera-facing presentation qualifications are built once here and passed to
    ///     <see cref="BlendAnimationAdmission.Unsupported" />, exactly as <see cref="BlendAnimationAdmission.Validate" /> and
    ///     the
    ///     fidelity rows do, so the manifest carries exactly the clips admission accepted; a complete-matrix track on a
    ///     camera-facing node is written with its rest basis lanes pinned exactly as admission validated them
    ///     (<see cref="BlendAnimationPresentationAdmission.Pin" />).
    /// </remarks>
    internal static IReadOnlyList<BlenderPackageAnimationManifest> Map(ModelDocument document,
        List<BlenderPackageEntry> entries, CancellationToken token, BlendGrannySrtPreparation? preparation = null,
        BlendNativeSceneGeometryResult? nativeGeometryResult = null,
        BlendNativeHierarchyLayout? unverifiedLayout = null)
    {
        token.ThrowIfCancellationRequested();
        if (nativeGeometryResult is not null)
        {
            ArgumentNullException.ThrowIfNull(preparation);
            nativeGeometryResult.RequireSource(document, nativeGeometryResult.Hierarchy, preparation);
        }

        if (unverifiedLayout is not null)
        {
            if (nativeGeometryResult is not null)
            {
                throw new ArgumentException(
                    "An unverified diagnostic layout cannot accompany completed native geometry.",
                    nameof(unverifiedLayout));
            }

            ArgumentNullException.ThrowIfNull(preparation);
        }

        var layout = nativeGeometryResult?.Hierarchy.Layout ?? unverifiedLayout;
        var result = new List<BlenderPackageAnimationManifest>();
        var skins = layout is null ? BlendAnimationSkinAdmission.Create(document, token) : null;
        var presentation = BlendAnimationPresentationAdmission.Create(document, token);
        for (var index = 0; index < document.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = document.Animations[index];
            var reason = layout is not null
                ? BlendAnimationAdmission.UnsupportedForNative(document, clip, layout, presentation, token)
                : BlendAnimationAdmission.Unsupported(document, clip, skins!, presentation, token);
            if (reason is not null)
            {
                if (layout is not null)
                {
                    throw new NotSupportedException($"Original native animation {index} cannot be packaged: {reason}");
                }

                continue;
            }

            var channels = new List<BlenderPackageAnimationChannelManifest>();
            foreach (var curve in BlendAnimationCurves.Enumerate(clip))
            {
                token.ThrowIfCancellationRequested();
                if (curve.State == SceneAnimationChannelState.NotDriven)
                {
                    continue;
                }

                var (times, values, interpolation, segments) = BlendAnimationCurves.Lower(curve, token, preparation);
                values = presentation.Pin(curve, values, interpolation, token);
                var prefix = "streams/animation_" + index.ToString("D4", CultureInfo.InvariantCulture) +
                             "_channel_" + channels.Count.ToString("D4", CultureInfo.InvariantCulture);
                channels.Add(new BlenderPackageAnimationChannelManifest(curve.SourceDomain, curve.SourceTrack,
                    curve.Node, curve.Property,
                    curve.ComponentOffset, curve.Width, interpolation.ToString(),
                    Add(entries, prefix + ".times.bin", times), Add(entries, prefix + ".values.bin", values),
                    segments?.Select(static value => value.ToString()).ToArray(),
                    BlendAnimationQuaternionCurves.IsComponentPolynomial(curve) ? "ComponentPolynomial" : null,
                    curve.Target is { } target
                        ? new BlenderPackagePropertyTargetManifest(target.Kind.ToString(), target.Index,
                            target.LayerIndex)
                        : null));
            }

            result.Add(new BlenderPackageAnimationManifest(index, clip.Name,
                BlendAnimationAdmission.Duration(clip, token), channels.AsReadOnly(),
                BlendAnimationMetadata.Create(clip, token), clip.ExtrasJson));
        }

        token.ThrowIfCancellationRequested();
        if (nativeGeometryResult is not null)
        {
            nativeGeometryResult.RequireSource(document, nativeGeometryResult.Hierarchy, preparation!);
        }

        return result.AsReadOnly();
    }

    /// <summary>Borrows an immutable buffer and writes it in bounded chunks when its ZIP entry is opened.</summary>
    private static BlenderPackageStreamManifest Add(List<BlenderPackageEntry> entries, string path,
        IReadOnlyList<float> values)
    {
        entries.Add(new BlenderPackageEntry(path,
            (stream, token) => BlenderPackageStreams.WriteSingleAsync(stream, values, token), false));
        return new BlenderPackageStreamManifest(path, "Float32", 1, values.Count, sizeof(float),
            (long)values.Count * sizeof(float));
    }
}
