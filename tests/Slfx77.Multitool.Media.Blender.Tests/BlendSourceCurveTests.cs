// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Reports converted source Hermite/TBC curves and preserved declarations at exact clip and track identities.</summary>
public sealed class BlendSourceCurveTests
{
    /// <summary>Separate morph and transform metadata rows retain the source interpolation beside native curve conversion.</summary>
    /// <param name="interpolation">The source normalized-segment curve policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public async Task SourceCurvesAreConvertedWithOriginalDeclarations(SceneInterpolation interpolation)
    {
        using var tree = new BlendTestTree();
        float[] times = [0, 2];
        float[] scalar = interpolation == SceneInterpolation.Hermite ? [0, 0, 2, 3, 4, 0] : [0, 4];
        var vector = new float[scalar.Length * 3];
        for (var index = 0; index < scalar.Length; index++)
        {
            vector[index * 3] = scalar[index];
        }

        SceneTbcParameters[]? parameters = interpolation == SceneInterpolation.Tbc
            ? [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(0.2f, -0.25f, 0.5f)]
            : null;
        var morph = new SceneMorphTrack(0, 1, times, scalar, interpolation, tbcParameters: parameters,
            tbcEndpoints: parameters is null ? null : new SceneTbcEndpointTangents([2], [3]));
        var transform = new SceneTransformTrack(0, SceneTransformProperty.Translation, times, vector, interpolation,
            tbcParameters: parameters,
            tbcEndpoints: parameters is null ? null : new SceneTbcEndpointTangents([2, 0, 0], [3, 0, 0]));
        var baseline = BlendTestScenes.Animated();
        var mesh = new SceneMesh("mesh", [
            BlendTestScenes.Quad(morphTargets:
            [
                new SceneMorphTarget("shape",
                    [Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero])
            ])
        ], morphWeights: [0]);
        var source = new ModelDocument("synthetic", "source curves", baseline.Scenes, baseline.Nodes, [mesh],
            animations: [baseline.Animations[0], new SceneAnimation("clip", [morph], transformTracks: [transform])],
            units: baseline.Units, sourceBasis: baseline.SourceBasis);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.Equal("clip", Assert.Single(BlendOrdinaryClipRows.Animation(plan)).FeatureId);
        BlendOrdinaryClipRows.ExpectPlanned(plan);
        var rows = BlendOrdinaryClipRows.Animation(plan, 1);
        Assert.Equal(3, rows.Count);
        BlendOrdinaryClipRows.ExpectPlanned(plan, 1);
        Assert.Contains(rows, row => row.FeatureId == "animation/morph-tracks/0/interpolation");
        Assert.Contains(rows, row => row.FeatureId == "animation/transform-tracks/0/interpolation");
        BlendFidelityRows.Expect(Assert.Single(rows, row => row.FeatureId == "clip"),
            ModelFidelityOutcome.Converted, "animation-native-curves");
        Assert.All(rows.Where(row => row.FeatureId != "clip"),
            row => BlendFidelityRows.Expect(row, ModelFidelityOutcome.Metadata, "animation-source-metadata"));
        Assert.Same(morph, source.Animations[1].MorphTracks[0]);
        Assert.Same(transform, source.Animations[1].TransformTracks[0]);
    }
}
