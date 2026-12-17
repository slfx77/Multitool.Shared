// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks ordinary rotation images against actual source poses and destination playback.</summary>
public sealed class ModelGltfHierarchyRotationImageTests
{
    /// <summary>A complete near-zero interval retains reciprocal rounding without an independent constant-sine floor.</summary>
    [Fact]
    public void IdenticalStoredSineArgumentsRetainSamplesWithinTheCorrelatedWeightImage()
    {
        var token = TestContext.Current.CancellationToken;
        var first = Quaternion.Identity;
        var last = new Quaternion(MathF.Sqrt(1 - .75f * .75f), 0, 0, .75f);
        const float end = 2.507722E-39f;
        Assert.True(end > 8 * float.Epsilon);
        Assert.Equal(1f, 1f - end);
        foreach (var binary32Time in new[] { false, true })
        {
            Assert.True(SceneTrsRotationImages.TrySample((0, 1), (0, end), first, last, binary32Time, out var raw));
            // Reciprocal and final-product stores remain present. Four unit roundoffs cover this
            // component's image; the previous independent four-ULP sine image is distinctly wider.
            Assert.True(raw[3].High - raw[3].Low <= 4 * SceneTrsBoundArithmetic.UnitRoundoff);
            foreach (var seconds in new[] { 0f, float.Epsilon, end * .25f, end * .5f, end })
            {
                Check(Quaternion.Slerp(first, last, seconds), raw);
            }
        }

        var source = Document((0, 1), first, last);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var animation = Assert.Single(graph.LogicalAnimations);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        Assert.True(ModelGltfHierarchyRotationImages.TryEnclose((0, 1), (0, end), first, last,
            out var originals, out var targets));
        Assert.True(
            ModelGltfHierarchyTrsImages.TryEnclose(originals, ZeroVector(), UnitVector(), out var sourceMatrices));
        foreach (var seconds in new[] { 0f, float.Epsilon, end * .25f, end * .5f, end })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            Check(pose.LocalMatrices.Span[0], sourceMatrices);
            Check(graph.LogicalNodes[0].GetLocalTransform(animation, seconds).Rotation, targets);
        }
    }

    /// <summary>An argument interval touching omega cannot borrow the exact shared-argument relation for its interior.</summary>
    [Fact]
    public void ArgumentRangeTouchingOmegaRetainsNonconstantSineWeights()
    {
        var first = Quaternion.Identity;
        var last = new Quaternion(MathF.Sqrt(1 - .75f * .75f), 0, 0, .75f);
        Assert.True(SceneTrsRotationImages.TrySample((0, 1), (0, .5f), first, last, true, out var raw));
        for (var sample = 0; sample <= 32; sample++)
        {
            Check(Quaternion.Slerp(first, last, sample / 64f), raw);
        }

        Assert.True(raw[3].Low < .99);
        Assert.True(raw[3].High >= 1);
    }

    /// <summary>
    ///     Every stored time in small genuine intervals remains enclosed without replacing changing, antipodal, or equal
    ///     keys.
    /// </summary>
    /// <param name="antipodal">Stores the final equivalent orientation with the opposite quaternion sign.</param>
    /// <param name="lastAngle">Selects equal keys, the near-collinear weighted branch, or the genuine sine branch.</param>
    [Theory]
    [InlineData(false, .3001f)]
    [InlineData(true, .3001f)]
    [InlineData(false, .3f)]
    [InlineData(true, .3f)]
    [InlineData(false, 1.2f)]
    [InlineData(true, 1.2f)]
    public void ContiguousStoredTimesEncloseActualSourceAndEncodedDestination(bool antipodal, float lastAngle)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = Vector3.Normalize(new Vector3(1, -2, 3));
        var first = Quaternion.CreateFromAxisAngle(axis, .3f) * 1.000001f;
        var last = Quaternion.CreateFromAxisAngle(axis, lastAngle) * 1.000001f;
        if (antipodal)
        {
            last = -last;
        }

        (float First, float Last) keys = (.1f, .9f);
        var source = Document(keys, first, last);
        var track = Assert.Single(Assert.Single(source.Animations).TransformTracks);
        var originalValues = track.Values.ToArray();
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var animation = Assert.Single(graph.LogicalAnimations);
        var savedKeys = Assert.Single(animation.Channels).GetRotationSampler().GetLinearKeys().ToArray();
        Assert.Equal(new[] { keys.First, keys.Last }, savedKeys.Select(static key => key.Key));
        Assert.Equal(originalValues,
            savedKeys.SelectMany(static key => new[] { key.Value.X, key.Value.Y, key.Value.Z, key.Value.W }));
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var normalizationDifferenceSeen = false;
        foreach (var start in new[] { MathF.BitIncrement(keys.First), .5f, Advance(keys.Last, -33) })
        {
            var end = Advance(start, 32);
            Assert.True(end > start && end < keys.Last);
            Assert.True(ModelGltfHierarchyRotationImages.TryEnclose(keys, (start, end), first, last, out var originals,
                out var targets));
            Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(originals, ZeroVector(), UnitVector(),
                out var sourceMatrices));
            var local = ModelGltfHierarchyTrsLocals.Enclose(source.Nodes[0], [track], [track], null, start, end, token);
            for (var offset = 0; offset <= 32; offset++)
            {
                var seconds = Advance(start, offset);
                evaluator.EvaluateClip(pose, 0, seconds, token);
                var destination = graph.LogicalNodes[0].GetLocalTransform(animation, seconds);
                normalizationDifferenceSeen |= !pose.LocalMatrices.Span[0].Equals(destination.Matrix);
                Check(destination.Rotation, targets);
                Check(pose.LocalMatrices.Span[0], sourceMatrices);
                Check(pose.LocalMatrices.Span[0], local.SourceLocal.Components);
                Check(destination.Matrix, local.DestinationFactors[0].Components);
            }
        }

        Assert.True(ModelGltfHierarchyRotationImages.TryEnclose(keys, (.25f, .75f), first, last, out var broadSource,
            out var broadTarget));
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(broadSource, ZeroVector(), UnitVector(),
            out var broadMatrices));
        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds = .25f + sample / 32f;
            evaluator.EvaluateClip(pose, 0, seconds, token);
            Check(pose.LocalMatrices.Span[0], broadMatrices);
            Check(graph.LogicalNodes[0].GetLocalTransform(animation, seconds).Rotation, broadTarget);
        }

        Assert.True(ModelGltfHierarchyRotationImages.TryEnclose(keys, (.5f, .5f), first, last, out var heldSource,
            out var heldTarget));
        Assert.True(
            ModelGltfHierarchyTrsImages.TryEnclose(heldSource, ZeroVector(), UnitVector(), out var heldMatrices));
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Check(pose.LocalMatrices.Span[0], heldMatrices);
        Check(graph.LogicalNodes[0].GetLocalTransform(animation, .5f).Rotation, heldTarget);
        // Broad weighted windows now retain fraction correlation too. Requiring a fixed narrowing ratio
        // would reject tighter broad evidence; the singleton must still be no wider than the full window.
        Assert.True(heldSource[3].High - heldSource[3].Low <= broadSource[3].High - broadSource[3].Low);
        Assert.True(normalizationDifferenceSeen,
            "The admitted near-unit keys must retain the consumers' actual normalization difference.");
        Assert.Equal(originalValues, track.Values);
    }

    /// <summary>
    ///     Raw destination amplitudes outside source admission retain both sanitation outcomes across the helper's
    ///     threshold.
    /// </summary>
    /// <param name="firstMagnitude">First authored quaternion amplitude.</param>
    /// <param name="lastMagnitude">Last authored quaternion amplitude.</param>
    /// <param name="expectRaw">Whether sampled destination playback must include a skipped normalization.</param>
    /// <param name="expectNormalized">Whether sampled destination playback must include applied normalization.</param>
    [Theory]
    [InlineData(1.00768f, 1.007685f, true, false)]
    [InlineData(1.00770f, 1.007705f, false, true)]
    [InlineData(1.00768f, 1.00770f, true, true)]
    public void ThresholdWindowsRetainBothDestinationNormalizationOutcomes(float firstMagnitude, float lastMagnitude,
        bool expectRaw, bool expectNormalized)
    {
        var axis = Vector3.Normalize(new Vector3(1, 2, -3));
        var first = Quaternion.CreateFromAxisAngle(axis, .8f) * firstMagnitude;
        var last = Quaternion.CreateFromAxisAngle(axis, .8001f) * lastMagnitude;
        (float First, float Last) keys = (.1f, .9f);
        Assert.True(ModelGltfHierarchyRotationImages.TryEnclose(keys, (.2f, .8f), first, last, out _, out var targets));
        var rawSeen = false;
        var normalizedSeen = false;
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = .2f + .6f * (sample / 32f);
            var raw = Quaternion.Slerp(first, last, (seconds - keys.First) / (keys.Last - keys.First));
            var destination = new AffineTransform(Vector3.One, raw, Vector3.Zero);
            rawSeen |= raw.Equals(destination.Rotation);
            normalizedSeen |= !raw.Equals(destination.Rotation);
            Check(destination.Rotation, targets);
        }

        Assert.Equal(expectRaw, rawSeen);
        Assert.Equal(expectNormalized, normalizedSeen);
    }

    /// <summary>
    ///     Sine images enclose runtime samples while invalid domains return no partial output and original profile
    ///     refusals remain intact.
    /// </summary>
    [Fact]
    public void UnsupportedAndMalformedInputsReturnEmptyImagesWithoutReplacingTheOriginalProof()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = Quaternion.Identity;
        var rotated = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1.2f);
        Assert.True(ModelGltfHierarchyRotationImages.TryEnclose((0, 1), (.25f, .75f), identity, rotated,
            out var sourceImage, out var targetImage));
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(sourceImage, ZeroVector(), UnitVector(),
            out var sourceMatrices));
        var source = Document((0, 1), identity, rotated);
        var track = Assert.Single(Assert.Single(source.Animations).TransformTracks);
        var local = ModelGltfHierarchyTrsLocals.Enclose(source.Nodes[0], [track], [track], null, .25f, .75f, token);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        foreach (var seconds in new[] { .25f, .5f, .75f })
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            Check(pose.LocalMatrices.Span[0], local.SourceLocal.Components);
            Check(pose.LocalMatrices.Span[0], sourceMatrices);
            var destination =
                new AffineTransform(Vector3.One, Quaternion.Slerp(identity, rotated, seconds), Vector3.Zero);
            Check(destination.Rotation, targetImage);
            Check(destination.Matrix, local.DestinationFactors[0].Components);
        }

        ((float First, float Last) Keys, (float First, float Last) Window, Quaternion First, Quaternion Last)[]
            invalid =
            [
                ((0, 0), (0, 0), identity, identity), ((1, 0), (0, 1), identity, identity),
                ((float.NaN, 1), (.25f, .75f), identity, identity),
                ((0, float.PositiveInfinity), (.25f, .75f), identity, identity),
                ((0, 1), (.75f, .25f), identity, identity), ((0, 1), (float.NaN, .75f), identity, identity),
                ((0, 1), (-.1f, .5f), identity, identity), ((0, 1), (.5f, 1.1f), identity, identity),
                ((0, 1), (.5f, 1), identity, -identity), ((0, 1), (1, 1), identity, -identity),
                ((0, 1), (.25f, .75f), default, default),
                ((0, 1), (.25f, .75f), new Quaternion(float.NaN, 0, 0, 1), identity),
                ((0, 1), (.25f, .75f), new Quaternion(float.MaxValue, 0, 0, 1), new Quaternion(float.MaxValue, 0, 0, 1))
            ];
        foreach (var item in invalid)
        {
            Assert.False(ModelGltfHierarchyRotationImages.TryEnclose(item.Keys, item.Window, item.First, item.Last,
                out sourceImage, out targetImage));
            Assert.Empty(sourceImage);
            Assert.Empty(targetImage);
        }

        foreach (var amplitude in new[] { .25f, 2.5f })
        {
            var outsideProfile = Document((0, 1), identity * amplitude, rotated * amplitude);
            var invalidTrack = Assert.Single(Assert.Single(outsideProfile.Animations).TransformTracks);
            Assert.Throws<NotSupportedException>(() => ModelGltfHierarchyTrsLocals.Enclose(outsideProfile.Nodes[0],
                [invalidTrack], [invalidTrack], null, .25f, .75f, token));
        }
    }

    /// <summary>Builds a public source evaluator fixture with unchanged ordinary XYZW keys.</summary>
    /// <param name="keys">Ordered source key times.</param>
    /// <param name="first">First stored quaternion.</param>
    /// <param name="last">Last stored quaternion, retaining its authored sign and amplitude.</param>
    /// <returns>A single-node document with one ordinary rotation clip.</returns>
    private static ModelDocument Document((float First, float Last) keys, Quaternion first, Quaternion last)
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [keys.First, keys.Last],
            [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W]);
        return new ModelDocument("fixture", "ordinary rotation images", [new SceneDefinition("scene", [0])],
            [new SceneNode("rotation", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations: [new SceneAnimation("rotation", [], transformTracks: [track], durationSeconds: 1)]);
    }

    /// <summary>Moves a bounded number of adjacent Float32 values without assuming a uniform real-valued spacing.</summary>
    /// <param name="value">The starting stored time.</param>
    /// <param name="count">Signed number of representable steps.</param>
    /// <returns>The exactly selected stored time.</returns>
    private static float Advance(float value, int count)
    {
        for (var step = 0; step < Math.Abs(count); step++)
        {
            value = count < 0 ? MathF.BitDecrement(value) : MathF.BitIncrement(value);
        }

        return value;
    }

    /// <summary>Creates the exact untranslated point used by a rotation-only pose.</summary>
    /// <returns>Three zero singleton components.</returns>
    private static B[] ZeroVector()
    {
        return [B.Exact(0), B.Exact(0), B.Exact(0)];
    }

    /// <summary>Creates exact unit scale without changing the quaternion image.</summary>
    /// <returns>Three one singleton components.</returns>
    private static B[] UnitVector()
    {
        return [B.Exact(1), B.Exact(1), B.Exact(1)];
    }

    /// <summary>Checks all post-sanitation quaternion components against the corresponding destination runtime image.</summary>
    /// <param name="actual">The actual pinned-library rotation.</param>
    /// <param name="images">Four XYZW component intervals.</param>
    private static void Check(Quaternion actual, B[] images)
    {
        Assert.Equal(4, images.Length);
        float[] values = [actual.X, actual.Y, actual.Z, actual.W];
        for (var lane = 0; lane < values.Length; lane++)
        {
            Assert.InRange(values[lane], images[lane].Low, images[lane].High);
        }
    }

    /// <summary>Checks a complete independently evaluated pose against a retained same-runtime matrix image.</summary>
    /// <param name="actual">The actual source or destination local matrix.</param>
    /// <param name="images">Sixteen row-major bounds.</param>
    private static void Check(Matrix4x4 actual, IReadOnlyList<B> images)
    {
        Assert.Equal(16, images.Count);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(actual[lane / 4, lane % 4], images[lane].Low, images[lane].High);
        }
    }
}
