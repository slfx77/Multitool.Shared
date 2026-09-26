// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Prevents Blender admission and direct package requests from silently dropping source Squad rotations.</summary>
public sealed class BlendGamebryoSquadAdmissionTests
{
    /// <summary>An explicit unsupported Squad policy prevents planning even when ordinary channels could otherwise be exported.</summary>
    /// <param name="policy">The original source arithmetic policy.</param>
    /// <param name="mixed">Includes an earlier legacy clip and translation beside the Squad rotation.</param>
    [Theory]
    [InlineData(SceneGamebryoSquadPolicy.PcFloat32, false)]
    [InlineData(SceneGamebryoSquadPolicy.PcFloat32, true)]
    [InlineData(SceneGamebryoSquadPolicy.Xbox360Estimate, false)]
    [InlineData(SceneGamebryoSquadPolicy.Xbox360Estimate, true)]
    public void BlenderAdmissionRefusesSquad(SceneGamebryoSquadPolicy policy, bool mixed)
    {
        var source = Source(policy, mixed);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);

        var error = Assert.Throws<NotSupportedException>(() => BlendAdmission.Plan(source,
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token));

        Assert.Contains("Squad", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(policy, source.Animations[^1].TransformTracks[^1].GamebryoSquadPolicy);
        Assert.Equal(mixed ? 2 : 1, source.Animations[^1].TransformTracks.Count);
        SceneValidation.ValidateStructure(source, token);
    }

    /// <summary>A caller-created package request cannot bypass Squad admission or leave an incomplete archive.</summary>
    /// <param name="policy">The explicit arithmetic policy on a valid mixed clip.</param>
    [Theory]
    [InlineData(SceneGamebryoSquadPolicy.PcFloat32)]
    [InlineData(SceneGamebryoSquadPolicy.Xbox360Estimate)]
    public async Task DirectPackageRequestRefusesSquadBeforeOutput(SceneGamebryoSquadPolicy policy)
    {
        using var tree = new BlendTestTree();
        var source = Source(policy, mixed: true);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var request = new BlenderPackageRequest(source, BlendTestDocuments.Options(), new ModelFidelityReport([], token), []);
        var path = Path.Combine(tree.OutputDirectory, "unsupported-squad.zip");

        var manifestError = Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token));

        Assert.Contains("Squad", manifestError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(manifestError.Message, writeError.Message);
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Creates a triangle with identity Squad inner/key triples under an explicit source policy.</summary>
    /// <param name="policy">The unchanged original arithmetic policy.</param>
    /// <param name="mixed">Whether an ordinary channel precedes and accompanies the Squad rotation.</param>
    /// <returns>A structurally valid source independent of Blender animation capabilities.</returns>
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
        return BlendTestDocuments.Single(animations: clips,
            nodes: [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)]);
    }
}
