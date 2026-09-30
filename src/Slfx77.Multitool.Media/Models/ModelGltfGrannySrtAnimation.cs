// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Connects qualified raw SRT sources to the actual model writer's helper topology and standard channels.</summary>
internal static class ModelGltfGrannySrtAnimation
{
    /// <summary>Retains original rest matrices, source identities and bounded factors before output graph creation.</summary>
    internal static ModelGltfGrannySrtPlan Plan(ModelDocument source,
        IReadOnlyDictionary<int, ModelGltfAffineNode> staticRecipes, ICollection<string> limitations,
        CancellationToken token)
    {
        var targets = Targets(source, token);
        var recipes = new Dictionary<int, ModelGltfAffineNode>();
        var tracks = new List<ModelGltfGrannySrtTrack>();
        var rows = new List<ModelFidelityRow>();
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (!targets.Contains(node) && !staticRecipes.ContainsKey(node)) continue;
            if (source.Nodes.Count + recipes.Count >= 65_536)
                throw new NotSupportedException("Animated affine helpers exceed the 65,536-node domain.");
            var helper = source.Nodes.Count + recipes.Count;
            if (staticRecipes.TryGetValue(node, out var recipe))
                recipes.Add(node, recipe with { HelperNodeIndex = helper });
            else
            {
                var original = source.Nodes[node].LocalTransform;
                if (!ModelGltfAffineFactorization.TryFactorAnimated(original, out var child, out var parent, out var error))
                {
                    limitations.Add("An animated node's original rest matrix has no finite two-TRS representation.");
                    continue;
                }
                var magnitude = 1d;
                for (var row = 0; row < 4; row++)
                {
                    for (var column = 0; column < 4; column++) magnitude = Math.Max(magnitude, Math.Abs((double)original[row, column]));
                }
                if (error > ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError * magnitude)
                {
                    limitations.Add("An animated node's original rest matrix exceeds its stored-factor allowance.");
                    continue;
                }
                recipes.Add(node, new ModelGltfAffineNode(helper, child, parent, error, error / magnitude));
            }
        }
        long retainedBytes = 0;
        for (var clipIndex = 0; clipIndex < source.Animations.Count; clipIndex++)
        {
            var clip = source.Animations[clipIndex];
            for (var trackIndex = 0; trackIndex < clip.MatrixTracks.Count; trackIndex++)
            {
                token.ThrowIfCancellationRequested();
                var track = clip.MatrixTracks[trackIndex];
                var singleton = ModelGltfSingletonMatrix.IsSupported(track);
                if (track.GrannySrt is null && !singleton) continue;
                var kind = singleton ? "singleton-matrix" : "granny-srt";
                var feature = string.Create(CultureInfo.InvariantCulture, $"animation/matrix-tracks/{trackIndex}/{kind}");
                try
                {
                    var input = singleton ? ModelGltfSingletonMatrix.Prepare(clip, track, token) :
                        ModelGltfGrannySrtInput.Prepare(clip, track, token);
                    var factors = ModelGltfAnimatedAffineConversion.Lower(input, token);
                    var destination = ModelGltfTrsDestinationCertificate.Analyze(factors, token);
                    // Include the three retained destination/source matrix envelopes and their result owner.
                    retainedBytes = checked(retainedBytes + 5120 + factors.Times.Count * 2048L +
                        (input.GrannySource?.Times.Count ?? 1) * 512L);
                    if (retainedBytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
                        throw new NotSupportedException("The combined Granny GLB animation plan exceeds 128 MiB.");
                    tracks.Add(new ModelGltfGrannySrtTrack(clipIndex, trackIndex, track, destination));
                    rows.AddRange(ModelGltfGrannySrtFidelity.Rows(clipIndex, feature, destination, token));
                }
                catch (NotSupportedException exception)
                {
                    limitations.Add(exception.Message);
                    rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, clipIndex), feature,
                        ModelFidelityOutcome.Degraded, "animation." + kind + "-unsupported", exception.Message));
                }
            }
        }
        return new ModelGltfGrannySrtPlan(recipes, tracks, rows, targets);
    }

    /// <summary>Finds exact typed-source targets without resolving names or changing the source hierarchy.</summary>
    internal static HashSet<int> Targets(ModelDocument source, CancellationToken token)
    {
        var result = new HashSet<int>();
        foreach (var clip in source.Animations)
        {
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is not null || ModelGltfSingletonMatrix.IsSupported(track)) result.Add(track.NodeIndex);
            }
        }
        return result;
    }

    /// <summary>Emits the exact stored helper keys and preserves other clips' original component-rest semantics.</summary>
    internal static IEnumerable<SceneTransformTrack> Channels(ModelDocument source, int clipIndex,
        ModelGltfGrannySrtPlan plan, IReadOnlyList<SceneTransformTrack> ordinary, CancellationToken token)
    {
        foreach (var track in ordinary) yield return track;
        var active = new HashSet<int>();
        foreach (var track in plan.Tracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.AnimationIndex != clipIndex) continue;
            active.Add(track.Source.NodeIndex);
            var helper = plan.Recipes[track.Source.NodeIndex].HelperNodeIndex;
            var factors = track.Factors;
            var interpolation = factors.Input.Segments.All(static segment => segment.Interpolation == SceneInterpolation.Step)
                ? SceneInterpolation.Step : SceneInterpolation.Linear;
            yield return Channel(track.Source.NodeIndex, SceneTransformProperty.Rotation, factors.Times,
                factors.Children, interpolation, token);
            yield return Channel(helper, SceneTransformProperty.Rotation, factors.Times, factors.Parents, interpolation, token);
            yield return Channel(helper, SceneTransformProperty.Scale, factors.Times, factors.Parents, interpolation, token);
            yield return Channel(helper, SceneTransformProperty.Translation, factors.Times, factors.Parents, interpolation, token);
        }
        foreach (var node in plan.Targets)
        {
            token.ThrowIfCancellationRequested();
            if (active.Contains(node)) continue;
            var properties = ordinary.Where(track => track.NodeIndex == node).Select(static track => track.Property).ToHashSet();
            if (properties.Count == 0) continue;
            var rest = source.Nodes[node].LocalTrs ??
                       throw new NotSupportedException("A component clip targeting a factored matrix has no authored TRS rest values.");
            var duration = (float)ModelGltfGrannySrtInput.Window(source.Animations[clipIndex], token).Seconds;
            float[] times = duration > 0 ? [0, duration] : [0];
            SceneTrs[] values = duration > 0 ? [rest, rest] : [rest];
            var identityTrs = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
            SceneTrs[] identity = duration > 0 ? [identityTrs, identityTrs] : [identityTrs];
            foreach (var property in new[] { SceneTransformProperty.Translation, SceneTransformProperty.Rotation, SceneTransformProperty.Scale })
            {
                if (!properties.Contains(property)) yield return Channel(node, property, times, values, SceneInterpolation.Step, token);
                yield return Channel(plan.Recipes[node].HelperNodeIndex, property, times, identity, SceneInterpolation.Step, token);
            }
        }
    }

    /// <summary>Serializes one immutable factor lane without normalizing or replacing already certified stored values.</summary>
    private static SceneTransformTrack Channel(int node, SceneTransformProperty property, IReadOnlyList<float> times,
        IReadOnlyList<SceneTrs> values, SceneInterpolation interpolation, CancellationToken token)
    {
        var width = property == SceneTransformProperty.Rotation ? 4 : 3;
        var components = new float[checked(values.Count * width)];
        for (var index = 0; index < values.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var value = values[index];
            if (property == SceneTransformProperty.Rotation)
            {
                components[index * width] = value.Rotation.X; components[index * width + 1] = value.Rotation.Y;
                components[index * width + 2] = value.Rotation.Z; components[index * width + 3] = value.Rotation.W;
            }
            else
            {
                var vector = property == SceneTransformProperty.Scale ? value.Scale : value.Translation;
                components[index * width] = vector.X; components[index * width + 1] = vector.Y;
                components[index * width + 2] = vector.Z;
            }
        }
        return new SceneTransformTrack(node, property, times, components, interpolation);
    }
}
