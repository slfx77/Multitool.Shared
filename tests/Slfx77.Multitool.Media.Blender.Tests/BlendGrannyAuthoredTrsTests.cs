// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks source-preserving direct-matrix rest for authored TRS in a certified native hierarchy.</summary>
public sealed class BlendGrannyAuthoredTrsTests
{
    /// <summary>
    ///     The AWE Y-up ancestor and typed child's nonidentity rest retain exact matrices and original authored
    ///     components.
    /// </summary>
    /// <param name="reflected">Whether the static ancestor includes nonuniform reflected scale.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaticAuthoredTrsRetainsSourceAndUsesCertifiedMatrixLayout(bool reflected)
    {
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(reflected, token);
        var nodes = source.Nodes.ToArray();
        var track = source.Animations[0].MatrixTracks[0];
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var manifest =
            BlenderPackageWriter.BuildManifest(new BlenderPackageRequest(source, plan.Options, plan.Fidelity, []),
                token);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion, manifest.PackageVersion);
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion, manifest.EvaluationVersion);
        Assert.Equal(2, manifest.Animations!.Count);
        Assert.Equal("LocalMatrix", Assert.Single(manifest.Animations[0].Channels).Property);
        Assert.Equal("NodeVisibility", Assert.Single(manifest.Animations[1].Channels).Property);
        Assert.Equal(0, manifest.Nodes[1].Parent);
        for (var index = 0; index < nodes.Length; index++)
        {
            var original = Assert.IsType<SceneTrs>(nodes[index].LocalTrs);
            var stored = Assert.IsType<BlenderPackageTrsManifest>(manifest.Nodes[index].Trs);
            Assert.Equal(new[] { original.Translation.X, original.Translation.Y, original.Translation.Z },
                stored.Translation);
            Assert.Equal(new[] { original.Rotation.X, original.Rotation.Y, original.Rotation.Z, original.Rotation.W },
                stored.Rotation);
            Assert.Equal(new[] { original.Scale.X, original.Scale.Y, original.Scale.Z }, stored.Scale);
            Assert.Equal(Values(nodes[index].LocalTransform), manifest.Nodes[index].LocalMatrix);
            var local = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Node(index)),
                static row => row.FeatureId == "transform");
            Assert.Equal(BlendReasonCodes.NodeMatrix, local.ReasonCode);
            Assert.Contains("parent-inverse", local.Description, StringComparison.Ordinal);
            var world = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(index), "transform/world-composition");
            Assert.Equal(BlendReasonCodes.NodeWorldCompositionBounded, world.ReasonCode);
            Assert.True(world.Bounds!.IsWithinLimit);
            Assert.Same(nodes[index], source.Nodes[index]);
        }

        Assert.Same(track, source.Animations[0].MatrixTracks[0]);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>Adding a component clip cannot reinterpret the retained TRS as an unproved matrix layout or drop the clip.</summary>
    [Fact]
    public async Task FutureComponentClipStillRefusesTheNativeHierarchy()
    {
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var original = Fixture(false, token);
        var component = new SceneAnimation("component", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3])],
            durationSeconds: 1);
        var source = new ModelDocument(original.SourceFormat, original.Name, original.Scenes, original.Nodes, [],
            animations: original.Animations.Append(component), units: original.Units,
            sourceBasis: original.SourceBasis);
        var result = BlendWorldComposition.Analyze(source, 1, token);
        Assert.Null(result.Proof);
        Assert.Contains("component", Assert.Single(result.Limitations).Value, StringComparison.Ordinal);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(source, plan.Options, plan.Fidelity, []), token));
        Assert.Same(component, source.Animations[2]);
        Assert.Equal(original.Nodes[0].LocalTrs, source.Nodes[0].LocalTrs);
    }

    /// <summary>
    ///     Cancellation escapes the native proof without publishing partial admission or rewriting original source
    ///     components.
    /// </summary>
    [Fact]
    public void CanceledAuthoredTrsAdmissionRetainsTheCallerToken()
    {
        var source = Fixture(false, TestContext.Current.CancellationToken);
        var original = source.Nodes[0];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() =>
            BlendWorldComposition.Analyze(source, 1, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Same(original, source.Nodes[0]);
    }

    /// <summary>Creates an AWE-shaped coordinate ancestor and one native child with a later property-only rest phase.</summary>
    private static ModelDocument Fixture(bool reflected, CancellationToken token)
    {
        var yup = new SceneTrs(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2),
            reflected ? new Vector3(-1, 2, .5f) : Vector3.One);
        var rest = new SceneTrs(new Vector3(.25f, -.5f, .125f), Quaternion.Identity, Vector3.One);
        var curve = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, .25f, .125f, -.0625f]), null, cancellationToken: token);
        var visibility = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 1),
            new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step));
        return new ModelDocument("granny1", "authored yup", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("yup", yup, [1]),
                new SceneNode("bone", rest) { WorldComposition = SceneWorldComposition.Granny1Pc53 }
            ], [],
            animations:
            [
                new SceneAnimation("idle", [], matrixTracks: [new SceneMatrixTrack(1, curve)], durationSeconds: 1),
                new SceneAnimation("rest", [], propertyTracks: [visibility], durationSeconds: 1)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Reads exact retained row-major Float32 matrix values without a transform decomposition.</summary>
    private static float[] Values(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
