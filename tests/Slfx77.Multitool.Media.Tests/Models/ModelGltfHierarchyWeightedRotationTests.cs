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

/// <summary>Checks correlated weighted rotation evidence against actual source and saved destination samples.</summary>
public sealed class ModelGltfHierarchyWeightedRotationTests
{
    private static readonly float[] InteriorTimes = [.25f, .5f];

    /// <summary>Broad moving references bound real playback without charging motion between unrelated samples as error.</summary>
    /// <param name="antipodal">Retains the opposite authored sign on the last key.</param>
    /// <param name="nonunit">Uses admitted but unequal endpoint amplitudes instead of approximately unit keys.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void BroadReferenceBoundsActualSourceAndSavedDestination(bool antipodal, bool nonunit)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = Vector3.Normalize(new Vector3(1, -2, 3));
        var first = Quaternion.CreateFromAxisAngle(axis, .3f) * (nonunit ? 1.00004f : 1);
        var last = Quaternion.CreateFromAxisAngle(axis, .3001f) * (nonunit ? .99997f : 1);
        if (antipodal) last = -last;
        (float First, float Last) keys = (0, .9f);
        (float First, float Last) window = (.1f, .8f);
        Assert.True(MathF.Abs(Quaternion.Dot(first, last)) > 1f - 1e-6f);
        Assert.True(ModelGltfHierarchyWeightedRotation.TryEnclose(keys, window, first, last,
            out var reference, out var sourceError, out var destinationError));
        Assert.True(double.IsFinite(sourceError) && sourceError >= 0);
        Assert.True(double.IsFinite(destinationError) && destinationError >= 0);
        var document = Document(keys.Last, first, last);
        var track = Assert.Single(Assert.Single(document.Animations).TransformTracks);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var animation = Assert.Single(graph.LogicalAnimations);
        var saved = Assert.Single(animation.Channels).GetRotationSampler().GetLinearKeys().ToArray();
        Assert.Equal(track.Times, saved.Select(static key => key.Key));
        Assert.Equal(track.Values, saved.SelectMany(static key => new[] { key.Value.X, key.Value.Y, key.Value.Z, key.Value.W }));
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var local = ModelGltfHierarchyTrsLocals.Enclose(document.Nodes[0], [track], [track], null,
            window.First, window.Last, token);
        var normalizationDifferenceSeen = false;
        foreach (var seconds in SampleTimes(window))
        {
            var point = ReferenceAt(first, last, seconds / keys.Last);
            CheckReference(point, reference);
            var source = SourceAt(first, last, (float)((double)seconds / keys.Last));
            var destination = graph.LogicalNodes[0].GetLocalTransform(animation, seconds);
            CheckError(source, point, sourceError);
            CheckError(destination.Rotation, point, destinationError);
            evaluator.EvaluateClip(pose, 0, seconds, token);
            Assert.Equal(new SceneTrs(Vector3.Zero, source, Vector3.One).ToMatrix(), pose.LocalMatrices.Span[0]);
            normalizationDifferenceSeen |= !source.Equals(destination.Rotation);
            for (var lane = 0; lane < 16; lane++)
            {
                var original = pose.LocalMatrices.Span[0][lane / 4, lane % 4];
                var written = destination.Matrix[lane / 4, lane % 4];
                Assert.InRange((double)original, local.SourceLocal.Components[lane].Low, local.SourceLocal.Components[lane].High);
                Assert.InRange((double)written, local.DestinationFactors[0].Components[lane].Low, local.DestinationFactors[0].Components[lane].High);
                Assert.True(Math.Abs((double)written - original) <= local.MaximumLocalComponentErrors[lane]);
            }
        }
        if (nonunit) Assert.True(normalizationDifferenceSeen);
    }

    /// <summary>Numeric helper inputs around the sanitation threshold retain the actual pinned runtime's two outcomes.</summary>
    /// <param name="firstMagnitude">First raw quaternion amplitude, outside normal document admission.</param>
    /// <param name="lastMagnitude">Last raw quaternion amplitude, outside normal document admission.</param>
    /// <param name="expectRaw">Whether destination samples must include skipped normalization.</param>
    /// <param name="expectNormalized">Whether destination samples must include applied normalization.</param>
    [Theory]
    [InlineData(1.00768f, 1.007685f, true, false)]
    [InlineData(1.00770f, 1.007705f, false, true)]
    [InlineData(1.00768f, 1.00770f, true, true)]
    public void ThresholdReferenceBoundsBothSanitationOutcomes(float firstMagnitude, float lastMagnitude,
        bool expectRaw, bool expectNormalized)
    {
        var axis = Vector3.Normalize(new Vector3(1, 2, -3));
        var first = Quaternion.CreateFromAxisAngle(axis, .8f) * firstMagnitude;
        var last = Quaternion.CreateFromAxisAngle(axis, .8001f) * lastMagnitude;
        (float First, float Last) keys = (0, 1);
        (float First, float Last) window = (.1f, .9f);
        Assert.True(ModelGltfHierarchyWeightedRotation.TryEnclose(keys, window, first, last,
            out var reference, out var sourceError, out var destinationError));
        var rawSeen = false;
        var normalizedSeen = false;
        foreach (var seconds in SampleTimes(window))
        {
            var point = ReferenceAt(first, last, seconds);
            CheckReference(point, reference);
            // Core's structural validator rejects these amplitudes. This exercises only the helper's
            // stated numeric profile, not a claim that a source document with these keys is publishable.
            CheckError(SourceAt(first, last, seconds), point, sourceError);
            var raw = Quaternion.Slerp(first, last, seconds);
            var destination = new AffineTransform(Vector3.One, raw, Vector3.Zero).Rotation;
            rawSeen |= raw.Equals(destination);
            normalizedSeen |= !raw.Equals(destination);
            CheckError(destination, point, destinationError);
        }
        Assert.Equal(expectRaw, rawSeen);
        Assert.Equal(expectNormalized, normalizedSeen);
    }

    /// <summary>Unqualified clocks, branches and malformed values leave optional evidence empty.</summary>
    [Fact]
    public void UnqualifiedInputsPreserveFallbackWithoutPartialEvidence()
    {
        var identity = Quaternion.Identity;
        ((float First, float Last) Keys, (float First, float Last) Window, Quaternion First, Quaternion Last)[] invalid =
        [
            ((.1f, 1), (.25f, .75f), identity, identity),
            ((0, 0), (0, 0), identity, identity),
            ((0, 1), (.5f, .5f), identity, identity),
            ((0, 1), (0, .75f), identity, identity),
            ((0, 1), (.75f, .25f), identity, identity),
            ((0, 1), (-.1f, .5f), identity, identity),
            ((0, 1), (.5f, 1), identity, -identity),
            ((0, float.PositiveInfinity), (.25f, .75f), identity, identity),
            ((0, 1), (float.NaN, .75f), identity, identity),
            ((0, 1), (.25f, .75f), identity, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1.2f)),
            ((0, 1), (.25f, .75f), default, default),
            ((0, 1), (.25f, .75f), identity * 2.5f, identity * 2.5f),
            ((0, 1), (.25f, .75f), new Quaternion(float.NaN, 0, 0, 1), identity),
            ((0, 1), (.25f, .75f), identity * float.MaxValue, identity * float.MaxValue)
        ];
        foreach (var item in invalid)
        {
            Assert.False(ModelGltfHierarchyWeightedRotation.TryEnclose(item.Keys, item.Window, item.First, item.Last,
                out var reference, out _, out _));
            Assert.Empty(reference);
        }
    }

    /// <summary>Creates a structurally admitted ordinary rotation source without changing the two raw key amplitudes or signs.</summary>
    private static ModelDocument Document(float duration, Quaternion first, Quaternion last)
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, duration],
            [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W]);
        return new ModelDocument("fixture", "correlated weighted rotation", [new SceneDefinition("scene", [0])],
            [new SceneNode("rotation", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations: [new SceneAnimation("rotation", [], transformTracks: [track], durationSeconds: duration)]);
    }

    /// <summary>Samples a broad interval and adjacent representable times around two interior points.</summary>
    private static IEnumerable<float> SampleTimes((float First, float Last) window)
    {
        for (var sample = 0; sample <= 64; sample++)
            yield return (float)(window.First + ((double)window.Last - window.First) * sample / 64);
        foreach (var center in InteriorTimes)
        {
            var seconds = MathF.BitDecrement(MathF.BitDecrement(center));
            for (var sample = 0; sample < 5; sample++, seconds = MathF.BitIncrement(seconds)) yield return seconds;
        }
    }

    /// <summary>Evaluates the pointwise real weighted expression from retained keys and stored weights before normalization.</summary>
    private static double[] ReferenceAt(Quaternion first, Quaternion last, float amount)
    {
        if (Quaternion.Dot(first, last) < 0) last = -last;
        var complement = 1f - amount;
        double[] value = [(double)complement * first.X + (double)amount * last.X,
            (double)complement * first.Y + (double)amount * last.Y,
            (double)complement * first.Z + (double)amount * last.Z,
            (double)complement * first.W + (double)amount * last.W];
        var length = Math.Sqrt(value.Sum(static lane => lane * lane));
        for (var lane = 0; lane < value.Length; lane++) value[lane] /= length;
        return value;
    }

    /// <summary>Executes ordinary runtime SLERP followed by the source's binary64 normalization and Float32 store.</summary>
    private static Quaternion SourceAt(Quaternion first, Quaternion last, float amount)
    {
        var raw = Quaternion.Slerp(first, last, amount);
        var length = Math.Sqrt((double)raw.X * raw.X + (double)raw.Y * raw.Y +
            (double)raw.Z * raw.Z + (double)raw.W * raw.W);
        return new Quaternion((float)(raw.X / length), (float)(raw.Y / length),
            (float)(raw.Z / length), (float)(raw.W / length));
    }

    /// <summary>Checks the same-time normalized real reference against its four component envelopes.</summary>
    private static void CheckReference(double[] point, B[] reference)
    {
        Assert.Equal(4, reference.Length);
        for (var lane = 0; lane < point.Length; lane++) Assert.InRange(point[lane], reference[lane].Low, reference[lane].High);
    }

    /// <summary>Measures actual quaternion-vector displacement from the moving reference at the same sample time.</summary>
    private static void CheckError(Quaternion actual, double[] point, double bound)
    {
        var x = actual.X - point[0];
        var y = actual.Y - point[1];
        var z = actual.Z - point[2];
        var w = actual.W - point[3];
        var distance = Math.Sqrt(x * x + y * y + z * z + w * w);
        Assert.True(distance <= bound, $"Actual quaternion displacement {distance:R} exceeds {bound:R}.");
    }
}
