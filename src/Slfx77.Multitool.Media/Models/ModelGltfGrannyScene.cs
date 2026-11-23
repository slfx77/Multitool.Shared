// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Shares certified numeric animation conversion with callers that retain the existing native-sidecar graph
///     profile.
/// </summary>
internal static class ModelGltfGrannyScene
{
    /// <summary>Replaces only admitted Granny tracks, keeping every other indexed scene object and existing builder policy.</summary>
    internal static GltfDocument Build(ModelDocument source, GltfExportIntent intent, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!Enum.IsDefined(intent))
        {
            throw new ArgumentOutOfRangeException(nameof(intent));
        }

        SceneValidation.Validate(source, token);
        var containsGranny = source.Animations.Any(static clip =>
            clip.TransformTracks.Any(static track => track.GrannyCurve is not null));
        if (!containsGranny)
        {
            return SceneGltfBuilder.Build(source, intent, token);
        }

        var limitations = new List<string>();
        var budget = new ModelGltfSplineBudget();
        var factor = source.Units?.MetersPerUnit ?? 1;
        var report = new ModelFidelityReport(Rows(source, factor, budget, limitations, token), token);
        if (limitations.Count != 0)
        {
            throw new NotSupportedException(string.Join(" ", limitations));
        }

        var carriers = ModelGltfCarriers.CreateAnimationCarriers(source, report, token);
        var clips = new SceneAnimation[source.Animations.Count];
        for (var index = 0; index < clips.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            clips[index] = LowerClip(source.Animations[index], factor, token);
        }

        var lowered = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            source.Materials, source.Images, source.Samplers, clips, source.DefaultSceneIndex, source.SourceIdentity,
            source.ExtrasJson, source.Skins, source.Diagnostics, source.Units, source.SourceBasis, source.NativeStates,
            source.LayerSets, source.Palettes, source.Cameras)
        {
            SourceProvenance = source.SourceProvenance,
            ReflectedFaces = source.ReflectedFaces
        };
        var graph = SceneGltfBuilder.Build(lowered, intent, token);
        var extras = graph.Model.Extras?.AsObject() ?? new JsonObject();
        if (extras.ContainsKey(ModelGltfAnimationMetadata.ExtrasName) ||
            extras.ContainsKey("multitoolAnimationFidelity"))
        {
            throw new InvalidDataException("Source metadata collides with reserved animation conversion carriers.");
        }

        token.ThrowIfCancellationRequested();
        if (carriers.Metadata is not null)
        {
            extras[ModelGltfAnimationMetadata.ExtrasName] = carriers.Metadata;
        }

        extras["multitoolAnimationFidelity"] = carriers.Fidelity;
        graph.Model.Extras = extras;
        token.ThrowIfCancellationRequested();
        return new GltfDocument(graph.Model, graph.SourceFormat, graph.SourceName, graph.Intent, report);
    }

    /// <summary>
    ///     Streams the same source-indexed Granny admission rows used by ModelGlbWriter under its existing aggregate
    ///     budgets.
    /// </summary>
    private static IEnumerable<ModelFidelityRow> Rows(ModelDocument source, double factor, ModelGltfSplineBudget budget,
        List<string> limitations, CancellationToken token)
    {
        yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
            "animation/granny-unit-convention",
            ModelFidelityOutcome.Metadata, "animation.granny-unit-convention",
            string.Create(CultureInfo.InvariantCulture,
                $"The animation-only builder leaves geometry and numeric coordinates unchanged. Translation certificates use the source meters-per-unit factor {factor:R} with provenance {source.Units?.Provenance ?? SceneValueProvenance.Unknown}. Unknown provenance is an arithmetic assumption, not verified physical units. This report covers Granny numeric lowering only; existing matrix and presentation sidecars retain their selected builder intent."));
        for (var clipIndex = 0; clipIndex < source.Animations.Count; clipIndex++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[clipIndex];
            for (var trackIndex = 0; trackIndex < clip.TransformTracks.Count; trackIndex++)
            {
                token.ThrowIfCancellationRequested();
                var track = clip.TransformTracks[trackIndex];
                if (track.GrannyCurve is null)
                {
                    continue;
                }

                foreach (var row in ModelGltfGrannyNumeric.Plan(clip, track, clipIndex, trackIndex, factor,
                             budget, limitations, token))
                {
                    yield return row;
                }
            }
        }
    }

    /// <summary>Lowers admitted Granny channels while retaining unchanged legacy channels and their exact sidecar indices.</summary>
    private static SceneAnimation LowerClip(SceneAnimation source, double factor, CancellationToken token)
    {
        if (!source.TransformTracks.Any(static track => track.GrannyCurve is not null))
        {
            return source;
        }

        if (source.Clock is not null && (source.TransformTracks.Any(static track => track.GrannyCurve is null) ||
                                         source.MorphTracks.Count != 0 || source.MatrixTracks.Count != 0 ||
                                         source.EulerRotationTracks.Count != 0 ||
                                         source.PropertyTracks.Count != 0 || source.MorphTargetTracks.Count != 0))
        {
            throw new NotSupportedException(
                "A Granny clip clock shared with non-Granny channels requires whole-clip lowering; native sidecar clocks are not changed by this builder.");
        }

        var tracks = new SceneTransformTrack[source.TransformTracks.Count];
        for (var index = 0; index < tracks.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = source.TransformTracks[index];
            tracks[index] = track.GrannyCurve is null
                ? track
                : ModelGltfGrannyNumeric.Prepare(source, track, factor, token).Track;
        }

        return new SceneAnimation(source.Name, source.MorphTracks, source.ExtrasJson, tracks, source.MatrixTracks,
            source.DurationSeconds, source.TransformBases, timing: source.Timing, events: source.Events,
            sourcePolicy: source.SourcePolicy, eulerRotationTracks: source.EulerRotationTracks,
            propertyTracks: source.PropertyTracks, morphTargetTracks: source.MorphTargetTracks);
    }
}
