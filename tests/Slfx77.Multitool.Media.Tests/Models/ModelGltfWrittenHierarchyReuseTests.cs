// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks exact-window local reuse without sharing candidate identity, motion mode or incomplete results.</summary>
public sealed class ModelGltfWrittenHierarchyReuseTests
{
    private static readonly int[] Selected = [0];
    private static readonly float[] Times = [0, 1];

    /// <summary>Repeated endpoints share completed local images while every call rebuilds its requested motion owner.</summary>
    [Fact]
    public void ExactWindowReusesImagesAndRebuildsRequestedMotion()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written(1);
        var output = Output();
        var prepared = ModelGltfWrittenHierarchyBounds.Prepare(written, Selected, 0, output, token);
        var first = prepared.Enclose(.25f, .375f, token);
        var motion = prepared.Enclose(.25f, .375f, token, true);
        var ordinaryAgain = prepared.Enclose(.25f, .375f, token);
        var fresh = ModelGltfWrittenHierarchyBounds.Prepare(written, Selected, 0, output, token)
            .Enclose(.25f, .375f, token, true);
        Assert.NotSame(first, motion);
        Assert.NotSame(first[0], motion[0]);
        Assert.NotSame(motion[0], ordinaryAgain[0]);
        Assert.Equal(2, first[0].DestinationFactors.Count);
        for (var factor = 0; factor < first[0].DestinationFactors.Count; factor++)
        {
            Assert.Same(first[0].DestinationFactors[factor], motion[0].DestinationFactors[factor]);
            Assert.Same(first[0].DestinationFactors[factor], ordinaryAgain[0].DestinationFactors[factor]);
            Assert.Equal(fresh[0].DestinationFactors[factor].Components,
                motion[0].DestinationFactors[factor].Components);
        }

        // A public consumer distinguishes fresh motion wrappers from a cached ordinary result.
        var source = new ModelDocument("fixture", "constant source", [new SceneDefinition("scene", Selected)],
            [new SceneNode("source", Matrix4x4.Identity)], []);
        var range = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(source, token), null,
            .25f, .375f, cancellationToken: token);
        _ = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices, motion, output, token);
        Assert.Null(SceneGranny2MotionComparison.TryCreate(range, Selected, first, output,
            SceneSourcePoseBounds.MaximumWorkItems, _ => { }, token));
        Assert.NotNull(SceneGranny2MotionComparison.TryCreate(range, Selected, motion, output,
            SceneSourcePoseBounds.MaximumWorkItems, _ => { }, token));
        Assert.Null(SceneGranny2MotionComparison.TryCreate(range, Selected, ordinaryAgain, output,
            SceneSourcePoseBounds.MaximumWorkItems, _ => { }, token));
    }

    /// <summary>One adjacent Float32 endpoint replaces the retained pair rather than reusing a nearby enclosure.</summary>
    [Fact]
    public void DistinctEndpointBitsReplaceOnlyTheLastCompletedWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written(1);
        var output = Output();
        var prepared = ModelGltfWrittenHierarchyBounds.Prepare(written, Selected, 0, output, token);
        var first = prepared.Enclose(.25f, .375f, token);
        var adjacentLast = MathF.BitIncrement(.375f);
        var next = prepared.Enclose(.25f, adjacentLast, token);
        var repeated = prepared.Enclose(.25f, adjacentLast, token, true);
        var returned = prepared.Enclose(.25f, .375f, token);
        var fresh = ModelGltfWrittenHierarchyBounds.Enclose(written, Selected, 0, .25f, adjacentLast, output, token);
        for (var factor = 0; factor < first[0].DestinationFactors.Count; factor++)
        {
            Assert.NotSame(first[0].DestinationFactors[factor], next[0].DestinationFactors[factor]);
            Assert.Same(next[0].DestinationFactors[factor], repeated[0].DestinationFactors[factor]);
            Assert.NotSame(first[0].DestinationFactors[factor], returned[0].DestinationFactors[factor]);
            Assert.Equal(first[0].DestinationFactors[factor].Components,
                returned[0].DestinationFactors[factor].Components);
            Assert.Equal(fresh[0].DestinationFactors[factor].Components, next[0].DestinationFactors[factor].Components);
        }
    }

    /// <summary>Equivalent times do not authorize reuse across a replacement document, prepared clip or output owner.</summary>
    [Fact]
    public void CandidateClipAndOutputOwnersKeepSeparateCompletedImages()
    {
        var token = TestContext.Current.CancellationToken;
        var written = Written(1);
        var changed = Written(2);
        var output = Output();
        var equivalentOutput = Output();
        var prepared = ModelGltfWrittenHierarchyBounds.Prepare(written, Selected, 0, output, token);
        var original = prepared.Enclose(.25f, .375f, token);
        Assert.False(prepared.Matches(changed, 0, output));
        Assert.False(prepared.Matches(written, 1, output));
        Assert.False(prepared.Matches(written, 0, equivalentOutput));
        var candidate = ModelGltfWrittenHierarchyBounds.Prepare(changed, Selected, 0, output, token)
            .Enclose(.25f, .375f, token);
        var clip = ModelGltfWrittenHierarchyBounds.Prepare(written, Selected, 1, output, token)
            .Enclose(.25f, .375f, token);
        var converted = ModelGltfWrittenHierarchyBounds.Prepare(written, Selected, 0, equivalentOutput, token)
            .Enclose(.25f, .375f, token);
        Assert.NotSame(original[0].DestinationFactors[0], candidate[0].DestinationFactors[0]);
        Assert.NotSame(original[0].DestinationFactors[0], clip[0].DestinationFactors[0]);
        Assert.NotSame(original[0].DestinationFactors[0], converted[0].DestinationFactors[0]);
        Assert.NotEqual(original[0].DestinationFactors[0].Components[12],
            candidate[0].DestinationFactors[0].Components[12]);
        Assert.NotEqual(original[0].DestinationFactors[0].Components[12], clip[0].DestinationFactors[0].Components[12]);
        Assert.Equal(original[0].DestinationFactors[0].Components, converted[0].DestinationFactors[0].Components);
    }

    /// <summary>Both cache hits and canceled replacement calls retain the original token and cannot publish a new result.</summary>
    /// <param name="replacement">Whether the canceled query requests another endpoint pair.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationCannotBypassLookupOrPublishReplacement(bool replacement)
    {
        var token = TestContext.Current.CancellationToken;
        var prepared = ModelGltfWrittenHierarchyBounds.Prepare(Written(1), Selected, 0, Output(), token);
        var original = prepared.Enclose(.25f, .375f, token);
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => prepared.Enclose(.25f,
            replacement ? .5f : .375f, canceled, true));
        Assert.Equal(canceled, failure.CancellationToken);
        var repeated = prepared.Enclose(.25f, .375f, token);
        Assert.Same(original[0].DestinationFactors[0], repeated[0].DestinationFactors[0]);
        Assert.Equal(original[0].DestinationFactors[0].Components, repeated[0].DestinationFactors[0].Components);
    }

    /// <summary>Provides two genuinely animated local factors and a separately admitted coordinate root.</summary>
    private static ModelDocument Written(float distance)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);

        // <summary>Creates one clip whose child translation distinguishes its immutable candidate.</summary>
        // <param name="move">The final X translation for the child; the helper scale is shared.</param>
        // <returns>Two ordinary keyed channels with privately owned values.</returns>
        SceneAnimation Clip(float move)
        {
            return new SceneAnimation("same", [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, Times, [0, 0, 0, move, 0, 0]),
                new SceneTransformTrack(1, SceneTransformProperty.Scale, Times, [1, 1, 1, 2, 1, 1])
            ]);
        }

        return new ModelDocument("fixture", "written reuse", [new SceneDefinition("scene", [2])],
        [
            new SceneNode("child", identity), new SceneNode("helper", identity, [0]),
            new SceneNode("coordinates", Matrix4x4.CreateScale(2), [1])
        ], [], animations: [Clip(distance), Clip(-distance)]);
    }

    /// <summary>Creates an independent output owner with the exact fixture's matrix coordinate root.</summary>
    private static SceneHierarchyOutputTransform Output()
    {
        var transform = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        return new SceneHierarchyOutputTransform(transform, transform, new double[16]);
    }
}
