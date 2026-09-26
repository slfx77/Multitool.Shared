// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Requires explicit refusal throughout GLB planning, direct builders and backend sample preparation.</summary>
public sealed class ModelCurveTrackAdmissionTests
{
    /// <summary>No export intent or sampled-preview seam can drop valid new channels, even in a partly supported clip.</summary>
    /// <param name="collection">One new collection, or all three independent drivers together.</param>
    /// <param name="mixed">Includes old translation channels and a preceding old-only clip.</param>
    [Theory]
    [InlineData("euler", false)]
    [InlineData("euler", true)]
    [InlineData("property", false)]
    [InlineData("property", true)]
    [InlineData("morph", false)]
    [InlineData("morph", true)]
    [InlineData("all", true)]
    public void ExportAndPreviewAdmissionRefuseEveryNewCollection(string collection, bool mixed)
    {
        var source = Source(collection, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        const long imageBudget = 1024 * 1024;
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget), new ModelConvertOptions(), token);

        Assert.False(plan.IsSupported);
        Assert.NotEmpty(plan.Limitations);
        string[] features = collection switch
        {
            "euler" => ["animation/euler-rotation-tracks"],
            "property" => ["animation/property-tracks"],
            "morph" => ["animation/morph-target-tracks"],
            _ => ["animation/euler-rotation-tracks", "animation/property-tracks", "animation/morph-target-tracks"]
        };
        foreach (var feature in features)
        {
            var row = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == feature);
            Assert.Equal(new SceneElementRef(SceneElementKind.Animation, mixed ? 1 : 0), row.Target);
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Equal("animation.curve-tracks-unsupported", row.ReasonCode);
            Assert.Null(row.Bounds);
        }
        foreach (var intent in Enum.GetValues<GltfExportIntent>())
        {
            var error = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, intent, token));
            Assert.Contains("Euler rotation, property or per-target morph", error.Message, StringComparison.Ordinal);
        }
        if (collection is "property" or "all")
        {
            var sampling = Assert.Throws<NotSupportedException>(() => new SceneSampleEvaluator(source, cancellationToken: token));
            Assert.Contains("property", sampling.Message, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            _ = new SceneSampleEvaluator(source, cancellationToken: token);
        }
        Assert.Equal(mixed ? 1 : 0, source.Animations[^1].TransformTracks.Count);
        SceneValidation.ValidateStructure(source, token);
    }

    /// <summary>Creates a triangle without textures and with independently valid old and new channel targets.</summary>
    /// <param name="collection">The new collection or all three collections.</param>
    /// <param name="mixed">Whether old translation channels precede and accompany the new tracks.</param>
    /// <returns>A document with no unsupported geometry or material feature masking animation admission.</returns>
    private static ModelDocument Source(string collection, bool mixed)
    {
        var scalar = new SceneCurve(1, [0, 1], [0, 1]);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clip = new SceneAnimation("new channels", [], transformTracks: mixed ? [translation] : [],
            eulerRotationTracks: collection is "euler" or "all" ? [new(0, SceneEulerOrder.Xyz, scalar, scalar, scalar)] : [],
            propertyTracks: collection is "property" or "all"
                ? [new(new(ScenePropertyKind.NodeVisibility, 0), new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))] : [],
            morphTargetTracks: collection is "morph" or "all" ? [new(0, 0, scalar)] : []);
        SceneAnimation[] clips = mixed
            ? [new("ordinary", [], transformTracks: [translation]), clip] : [clip];
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var mesh = new SceneMesh("triangle", [new ScenePrimitive("part", vertices, [0, 1, 2],
            morphTargets: [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])])]);
        return new ModelDocument("fixture", "curve admission", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [mesh], animations: clips);
    }
}
