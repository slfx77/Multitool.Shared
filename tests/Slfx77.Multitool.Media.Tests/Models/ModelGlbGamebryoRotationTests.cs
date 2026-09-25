// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Prevents engine-specific rotation curves from silently becoming glTF Slerp or STEP channels.</summary>
public sealed class ModelGlbGamebryoRotationTests
{
    /// <summary>The writer identifies the unsupported source track and refuses publication without rewriting its keys.</summary>
    [Fact]
    public async Task ModelWriterReportsExactTrackAndLeavesOutputAbsent()
    {
        var source = Document(SceneInterpolation.GamebryoCounterWarpedNlerp);
        var channel = source.Animations[0].TransformTracks[0];
        var original = channel.Values.ToArray();
        var writer = new ModelGlbWriter();
        var preflight = await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, preflight, new(), TestContext.Current.CancellationToken));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-rotation-unrepresentable");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Equal("animation/transform-tracks/0/interpolation", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Unsupported, row.Outcome);
        var directory = Directory.CreateTempSubdirectory("multitool-gamebryo-admission-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(new(plan, Path.Combine(directory, "rotation.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFileSystemEntries(directory));
        }
        finally { Directory.Delete(directory, recursive: true); }
        Assert.Equal(original, channel.Values);
        Assert.Equal(SceneInterpolation.GamebryoCounterWarpedNlerp, channel.Interpolation);
    }

    /// <summary>Every direct graph-builder intent refuses the source declaration before emitting misleading animation.</summary>
    /// <param name="intent">The existing graph-builder output policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void DirectBuilderCannotUseStepFallback(GltfExportIntent intent)
    {
        var source = Document(SceneInterpolation.GamebryoCounterWarpedNlerp);
        var legacy = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            animations: source.Animations);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(legacy, intent, TestContext.Current.CancellationToken));
    }

    /// <summary>Ordinary Slerp remains an admitted glTF rotation policy.</summary>
    [Fact]
    public async Task OrdinaryLinearRotationRemainsSupported()
    {
        var writer = new ModelGlbWriter();
        var preflight = await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(Document(SceneInterpolation.Linear), preflight, new(), TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-rotation-unrepresentable");
    }

    /// <summary>Provides drawable geometry, explicit units/basis and an authored two-key rotation over one node.</summary>
    /// <param name="interpolation">The policy under writer admission.</param>
    /// <returns>An immutable source whose half-turn distinguishes Slerp from the engine curve.</returns>
    private static ModelDocument Document(SceneInterpolation interpolation) =>
        new("synthetic", "engine rotation", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle",
                [new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                 new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                 new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)], [0, 1, 2])])],
            animations: [new SceneAnimation("clip", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0], interpolation)])],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
}
