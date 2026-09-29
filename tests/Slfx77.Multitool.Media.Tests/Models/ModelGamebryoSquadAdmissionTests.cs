// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Requires certified Squad conversion in planned GLB output under both normalization policies, and
///     direct-builder refusal of any unlowered Squad track.
/// </summary>
public sealed class ModelGamebryoSquadAdmissionTests
{
    /// <summary>
    ///     A PC Float32 Squad track converts with its own bounded row while the direct builder still refuses the
    ///     unlowered source.
    /// </summary>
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
        Assert.Equal(
            mixed ? "animation/transform-tracks/1/interpolation" : "animation/transform-tracks/0/interpolation",
            row.FeatureId);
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

    /// <summary>
    ///     The Xbox 360 policy, which used to refuse the whole clip, converts, including a mixed clip: its row is the
    ///     certificate's own bound and names the policy, the sampled unit-normalization center and the estimate's premise, and
    ///     the
    ///     GLB is written. The direct builder still refuses the unlowered source. Control: the identical values under the PC
    ///     policy convert with the PC wording, which names none of them.
    /// </summary>
    /// <param name="mixed">Includes a preceding legacy clip and translation beside the Squad channel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task XboxPolicyConvertsWithTheEstimateTermAndWrites(bool mixed)
    {
        var source = Source(SceneGamebryoSquadPolicy.Xbox360Estimate, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var rotation = source.Animations[^1].TransformTracks[^1];
        var values = rotation.Values.ToArray();
        const long imageBudget = 1024 * 1024;
        var writer = new ModelGlbWriter(imageBudget);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(writer, imageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-unsupported");
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, mixed ? 1 : 0), row.Target);
        Assert.Equal(
            mixed ? "animation/transform-tracks/1/interpolation" : "animation/transform-tracks/0/interpolation",
            row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.NotNull(row.Bounds);
        Assert.True(row.Bounds.IsWithinLimit);
        Assert.Equal(SceneGamebryoSquadCertificate.Analyze(rotation, token).MaximumErrorDegrees,
            row.Bounds.ObservedError);
        Assert.Contains("Xbox 360 estimate policy", row.Description, StringComparison.Ordinal);
        Assert.Contains("sampled unit-normalization center", row.Description, StringComparison.Ordinal);
        Assert.Contains(SceneGamebryoSquadCertificate.Xbox360EstimatePremise, row.Description,
            StringComparison.Ordinal);
        var directory = Directory.CreateTempSubdirectory("multitool-squad-x360-").FullName;
        try
        {
            var path = Path.Combine(directory, "squad.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.True(new FileInfo(path).Length > 0);
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        // Control: the PC policy's row states neither the Xbox 360 policy nor the estimate premise.
        var control = ModelGltfAdmission.Plan(Source(SceneGamebryoSquadPolicy.PcFloat32, mixed),
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget), new ModelConvertOptions(), token);
        var pcRow = Assert.Single(control.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-squad-converted");
        Assert.DoesNotContain("Xbox 360", pcRow.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("2^-12", pcRow.Description, StringComparison.Ordinal);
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
            ? [new SceneAnimation("same", [], transformTracks: [translation]), clip]
            : [clip];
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
