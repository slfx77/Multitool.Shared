// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Prevents the Blender writer and directly requested packages from silently omitting new curve tracks.</summary>
public sealed class BlendCurveTrackAdmissionTests
{
    /// <summary>Numeric Euler and morph drivers are admitted while unsupported properties still reject the complete request.</summary>
    /// <param name="collection">The independently evaluated source collection.</param>
    /// <param name="mixed">Includes translation channels in this clip and a preceding translation-only clip.</param>
    [Theory]
    [InlineData("euler", false)]
    [InlineData("euler", true)]
    [InlineData("property", false)]
    [InlineData("property", true)]
    [InlineData("morph", false)]
    [InlineData("morph", true)]
    public void AdmissionDistinguishesSupportedNumericTracksFromProperties(string collection, bool mixed)
    {
        var source = Source(collection, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);

        if (collection == "property")
        {
            var error = Assert.Throws<NotSupportedException>(() => BlendAdmission.Plan(source,
                BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token));
            Assert.Contains("Euler rotation, property or per-target morph", error.Message, StringComparison.Ordinal);
        }
        else
        {
            var plan = BlendAdmission.Plan(source, BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token);
            var row = Assert.Single(plan.Fidelity.Rows, row => row.Target.Kind == SceneElementKind.Animation &&
                row.Target.Index == (mixed ? 1 : 0) && row.FeatureId == "clip");
            BlendFidelityRows.Expect(row, ModelFidelityOutcome.Converted, "animation-native-curves");
        }
        Assert.Equal(mixed ? 2 : 1, source.Animations.Count);
        SceneValidation.ValidateStructure(source, token);
    }

    /// <summary>A caller-created package request cannot bypass animation admission or create an incomplete output file.</summary>
    [Fact]
    public async Task DirectPackageRequestRefusesBeforeCreatingOutput()
    {
        using var tree = new BlendTestTree();
        var source = Source("property", mixed: true);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var request = new BlenderPackageRequest(source, BlendTestDocuments.Options(), new ModelFidelityReport([], token), []);
        var path = Path.Combine(tree.OutputDirectory, "unsupported-curves.zip");

        var manifestError = Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token));

        Assert.Contains("Euler rotation, property or per-target morph", manifestError.Message, StringComparison.Ordinal);
        Assert.Equal(manifestError.Message, writeError.Message);
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Creates an ordinary triangle with one relative morph target and distinct animation property domains.</summary>
    /// <param name="collection">Euler rotation, node visibility without a declared clock window, or one target's weight.</param>
    /// <param name="mixed">Whether to retain old translation channels beside and before the new tracks.</param>
    /// <returns>A valid source document that needs only the new animation implementation.</returns>
    private static ModelDocument Source(string collection, bool mixed)
    {
        var scalar = new SceneCurve(1, [0, 1], [0, 1]);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var clip = new SceneAnimation("new channels", [], transformTracks: mixed ? [translation] : [],
            eulerRotationTracks: collection == "euler" ? [new(0, SceneEulerOrder.Xyz, scalar, scalar, scalar)] : [],
            propertyTracks: collection == "property"
                ? [new(new(ScenePropertyKind.NodeVisibility, 0), new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step), new(1, 0, 0, 1, SceneAnimationCycle.Clamp))] : [],
            morphTargetTracks: collection == "morph" ? [new(0, 0, scalar)] : []);
        SceneAnimation[] clips = mixed
            ? [new("ordinary", [], transformTracks: [translation]), clip] : [clip];
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            morphTargets: [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]);
        return BlendTestDocuments.Single(primitive, animations: clips,
            nodes: [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)]);
    }
}
