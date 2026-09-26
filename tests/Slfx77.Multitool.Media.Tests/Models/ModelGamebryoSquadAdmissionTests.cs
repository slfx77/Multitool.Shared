// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Requires certified PC Float32 Squad conversion in planned GLB output, whole-clip refusal of the Xbox 360 policy, and direct-builder refusal of any unlowered Squad track.</summary>
public sealed class ModelGamebryoSquadAdmissionTests
{
    /// <summary>A PC Float32 Squad track converts with its own bounded row while the direct builder still refuses the unlowered source.</summary>
    /// <param name="mixed">Includes a preceding legacy clip and translation beside the Squad channel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlannedGlbConvertsPcSquadAndDirectBuilderRefuses(bool mixed)
    {
        var source = Source(SceneGamebryoSquadPolicy.PcFloat32, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var rotation = source.Animations[^1].TransformTracks[^1];
        var values = rotation.Values.ToArray();
        const long imageBudget = 1024 * 1024;
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget), new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, mixed ? 1 : 0), row.Target);
        Assert.Equal(mixed ? "animation/transform-tracks/1/interpolation" : "animation/transform-tracks/0/interpolation", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.NotNull(row.Bounds);
        Assert.True(row.Bounds.IsWithinLimit);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-unsupported");
        foreach (var intent in Enum.GetValues<GltfExportIntent>())
        {
            var error = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, intent, token));
            Assert.Contains("Squad", error.Message, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(SceneGamebryoSquadPolicy.PcFloat32, rotation.GamebryoSquadPolicy);
        Assert.Equal(values, rotation.Values);
        Assert.Equal(mixed ? 2 : 1, source.Animations[^1].TransformTracks.Count);
        SceneValidation.ValidateStructure(source, token);
    }

    /// <summary>The Xbox 360 policy refuses the whole clip, including a mixed clip, and nothing is written.</summary>
    /// <param name="mixed">Includes a preceding legacy clip and translation beside the Squad channel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task XboxPolicyRefusesWholeClipsAndWritesNothing(bool mixed)
    {
        var source = Source(SceneGamebryoSquadPolicy.Xbox360Estimate, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var rotation = source.Animations[^1].TransformTracks[^1];
        var values = rotation.Values.ToArray();
        const long imageBudget = 1024 * 1024;
        var writer = new ModelGlbWriter(imageBudget);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(writer, imageBudget), new ModelConvertOptions(), token);

        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, reason => reason.Contains("Squad", StringComparison.OrdinalIgnoreCase));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-unsupported");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, mixed ? 1 : 0), row.Target);
        Assert.Equal(mixed ? "animation/transform-tracks/1/interpolation" : "animation/transform-tracks/0/interpolation", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Null(row.Bounds);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        var directory = Directory.CreateTempSubdirectory("multitool-squad-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(new(plan, Path.Combine(directory, "squad.glb")), token));
            Assert.Empty(Directory.GetFileSystemEntries(directory));
        }
        finally { Directory.Delete(directory, recursive: true); }
        foreach (var intent in Enum.GetValues<GltfExportIntent>())
        {
            var error = Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(source, intent, token));
            Assert.Contains("Squad", error.Message, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(SceneGamebryoSquadPolicy.Xbox360Estimate, rotation.GamebryoSquadPolicy);
        Assert.Equal(values, rotation.Values);
        Assert.Equal(mixed ? 2 : 1, source.Animations[^1].TransformTracks.Count);
        SceneValidation.ValidateStructure(source, token);
    }

    /// <summary>Creates a valid rigid triangle with two identity b/q/a triples and optional ordinary translation.</summary>
    /// <param name="policy">The exact source Squad arithmetic policy.</param>
    /// <param name="mixed">Whether supported channels precede and accompany the Squad rotation.</param>
    /// <returns>A source with no other feature requiring writer refusal.</returns>
    private static ModelDocument Source(SceneGamebryoSquadPolicy policy, bool mixed)
    {
        float[] triples =
        [
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1
        ];
        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], triples,
            SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: policy);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clip = new SceneAnimation("same", [], transformTracks: mixed ? [translation, rotation] : [rotation]);
        SceneAnimation[] clips = mixed
            ? [new("same", [], transformTracks: [translation]), clip] : [clip];
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("fixture", "Squad admission", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("triangle", [new ScenePrimitive("part", vertices, [0, 1, 2])])], animations: clips);
    }
}
