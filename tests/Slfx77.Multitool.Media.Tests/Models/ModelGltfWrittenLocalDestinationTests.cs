// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks destination-only local bounds against paired evidence and encoded GLB playback.</summary>
public sealed class ModelGltfWrittenLocalDestinationTests
{
    /// <summary>Removing unused source comparisons preserves every destination lane and actual keyed playback.</summary>
    /// <param name="interpolation">The emitted held or continuous interpolation policy.</param>
    /// <param name="angle">Rotation separation exercising weighted and sine interpolation branches.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear, .01f)]
    [InlineData(SceneInterpolation.Linear, .9f)]
    [InlineData(SceneInterpolation.Step, .9f)]
    public void DestinationMatchesPairedBoundsAndEncodedPlayback(SceneInterpolation interpolation, float angle)
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(new Vector3(4096.125f, -8192.5f, float.Epsilon),
            Quaternion.Identity, new Vector3(-1.25f, .75f, 1.5f));
        var node = new SceneNode("written", rest);
        var first = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .1f) * 1.000025f;
        var last = -Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle + .1f) * 1.000025f;
        SceneTransformTrack[] tracks =
        [
            new(0, SceneTransformProperty.Rotation, [.125f, .875f],
                [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W], interpolation),
            new(0, SceneTransformProperty.Translation, [.25f, .75f],
                [4096.125f, -8192.5f, float.Epsilon, 4097.5f, -8193.125f, -float.Epsilon], interpolation),
            new(0, SceneTransformProperty.Scale, [.125f, .5f, .875f],
                [-1.25f, .75f, 1.5f, -1.5f, .9f, 1.25f, -1.1f, .7f, 1.75f], interpolation)
        ];
        var clip = new SceneAnimation("written", [], transformTracks: tracks, durationSeconds: 1);
        var document = new ModelDocument("fixture", "destination local", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var encoded = ModelRoot.ReadGLB(stream);
        (float First, float Last)[] windows =
        [
            (0, 1), (.125f, .875f), (.5f, .5f), (.5f, MathF.BitIncrement(.5f)),
            (MathF.BitDecrement(.5f), .5f), (.25f, .75f), (0, .1f), (.9f, 1)
        ];
        foreach (var window in windows)
        {
            var paired = ModelGltfHierarchyTrsLocals.Enclose(node, tracks, tracks, null,
                window.First, window.Last, token).DestinationFactors[0];
            var destination = ModelGltfHierarchyTrsLocals.EncloseDestination(node, tracks,
                window.First, window.Last, token);
            Assert.Equal(paired.Components, destination.Components);
            for (var sample = 0; sample <= 16; sample++)
            {
                var time = (float)(window.First + ((double)window.Last - window.First) * sample / 16);
                var actual = encoded.LogicalNodes[0].GetLocalTransform(encoded.LogicalAnimations[0], time).Matrix;
                for (var lane = 0; lane < 16; lane++)
                    Assert.InRange((double)actual[lane / 4, lane % 4],
                        destination.Components[lane].Low, destination.Components[lane].High);
            }
        }
    }

    /// <summary>The omitted optional source work cannot bypass the original finite-domain or cancellation checks.</summary>
    [Fact]
    public void DestinationRetainsFiniteAdmissionAndCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var node = new SceneNode("overflow", new SceneTrs(Vector3.Zero, new Quaternion(0, 0, 1, 1),
            new Vector3(float.MaxValue, 1, 1)));
        Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyTrsLocals.Enclose(node, [], [], null, 0, 0, token));
        Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyTrsLocals.EncloseDestination(node, [], 0, 0, token));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfHierarchyTrsLocals.EncloseDestination(node, [], 0, 0, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
    }
}
