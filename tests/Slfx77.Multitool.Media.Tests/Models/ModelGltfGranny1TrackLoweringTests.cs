// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that a GLB plan never refuses a Granny 1 track whose interval the certificate cannot meet, and that a
///     sampled track whose knot spans are polynomials is written as exact CUBICSPLINE segments.
/// </summary>
public sealed class ModelGltfGranny1TrackLoweringTests
{
    /// <summary>
    ///     The defect in miniature: the Core fast rotation (0, 90 and 180 degrees about z) on knots 1, 2 and 3 of a 3 s
    ///     clip. Its rotation lanes' runtime charge alone reaches the 1e-6 budget just after a knot (9.98e-7 at
    ///     [1.0000001, 1.03125] in the unshifted curve), and its measured lowering needs about 1,831 keys (binary64 model,
    ///     python/s10_shifted.out.txt), more than the certificate may keep. The plan used to refuse such a document; now
    ///     the track is sampled and no limitation is recorded. Some intervals stay above the 1e-6 target at lattice
    ///     resolution, which is a stated measurement, not a degradation: the row is Metadata without bounds, and only
    ///     the saved-pose row may degrade the file. The curve starts at 1 s, so the exact spans cannot take it and the
    ///     row says so.
    /// </summary>
    [Fact]
    public void TrackTheCertificateCannotMeetIsSampledNotRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = new SceneGrannyCurve(2, 4, [1, 2, 3],
        [
            0, 0, 0, 1,
            0, 0, MathF.Sin(MathF.PI / 4), MathF.Cos(MathF.PI / 4),
            0, 0, 1, MathF.Cos(MathF.PI / 2)
        ], 2);
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, rotation, cancellationToken: token);
        var source = Document(raw, 3);
        var limitations = new List<string>();
        var plan = ModelGltfGrannySrtAnimation.Plan(source, new Dictionary<int, ModelGltfAffineNode>(),
            ModelGltfGranny2SpanFixture.Limit(), limitations, token);
        Assert.Empty(limitations);
        var track = Assert.Single(plan.Tracks);
        Assert.Equal(ModelGltfAnimatedAffineOrigin.Granny1Sampled, track.Factors.Input.Origin);
        Assert.False(track.HasSourceEvidence);
        Assert.Throws<NotSupportedException>(() => track.Destination);
        Assert.Null(track.Spans);
        var times = track.Factors.Times;
        Assert.Equal([0f, 1f], times.Take(2));
        Assert.Equal(3f, times[^1]);
        Assert.InRange(times.Count, SceneGranny1SrtComponentConversion.MaximumCertifiedKeys,
            3 + SceneGranny1SrtSampledLowering.LatticeSteps);
        var row = Assert.Single(plan.Fidelity, static row => row.FeatureId == ModelGltfGranny1SampledRow.FeatureId);
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
        Assert.Equal(ModelGltfGranny1SampledRow.MeasuredReason, row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Contains("stayed above the target at lattice resolution", row.Description, StringComparison.Ordinal);
        Assert.Contains("does not cover the clip", row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(plan.Fidelity, static row => row.ReasonCode == "animation.granny-srt-unsupported");
    }

    /// <summary>
    ///     An eighth turn between controls (Z45 at knots 2 and 3) and a quadratic translation become CUBICSPLINE keys at
    ///     the knots: the rotation key at 1 s holds (0, 0, 0, 1) with out-tangent (0, 0, 0, 0.0195912), the key at 2 s
    ///     holds (0, 0, 0.195090, 0.980785) with in-tangent (0, 0, 0.393929, -0.0587662), and the written pose follows
    ///     the runtime at 33 times per span. At 1.5 s the source turns 5.529898 degrees where a chord would give 11.25.
    ///     A quarter turn between controls would fail the self-check: the runtime's fast normalization then leaves a
    ///     1.25e-4 residual in its local matrix (python/s8_fastnorm.py), above the 4e-6 self-check allowance.
    /// </summary>
    [Fact]
    public void PolynomialKnotSpansAreWrittenExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var sine = MathF.Sin(MathF.PI / 8);
        var cosine = MathF.Cos(MathF.PI / 8);
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(2, 3, [0, 1, 2, 3], [0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0], 3),
            new SceneGrannyCurve(2, 4, [0, 1, 2, 3],
                [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, sine, cosine, 0, 0, sine, cosine], 3),
            cancellationToken: token);
        var (clip, track, spans) = Lower(raw, 3, token, out var refusal);
        Assert.Null(refusal);
        var channels = Assert.IsType<ModelGltfGranny2SpanChannels>(spans);
        Assert.Equal(SceneInterpolation.CubicSpline, channels.Rotation.Interpolation);
        Assert.Equal(SceneInterpolation.CubicSpline, channels.Translation.Interpolation);
        Assert.Equal([0f, 1f, 2f, 3f], channels.Rotation.Times);
        Assert.Equal([0f, 1f, 2f, 3f], channels.Translation.Times);
        // Key k stores in-tangent, value and out-tangent, four lanes each.
        AssertLanes(channels.Rotation.Values, 1 * 12 + 4, [0, 0, 0, 1]);
        AssertLanes(channels.Rotation.Values, 1 * 12 + 8, [0, 0, 0, .0195912]);
        AssertLanes(channels.Rotation.Values, 2 * 12, [0, 0, .393929, -.0587662]);
        AssertLanes(channels.Rotation.Values, 2 * 12 + 4, [0, 0, .195090, .980785]);
        Span<double> middle = stackalloc double[4];
        Assert.True(channels.Rotation.Sample(1.5, middle));
        Assert.InRange(Math.Abs(2 * Math.Atan2(middle[2], middle[3]) * 180 / Math.PI - 5.529898), 0, 1e-4);
        Assert.Equal([0f, 0f, .5f, 1f], Enumerable.Range(0, 4).Select(key => channels.Translation.Values[key * 9 + 3]));
        var child = new SceneTrs(Vector3.Zero, channels.ChildRotation, Vector3.One).ToMatrix();
        Span<double> translation = stackalloc double[3];
        Span<double> rotation = stackalloc double[4];
        Span<double> scale = stackalloc double[3];
        for (var sample = 0; sample <= 99; sample++)
        {
            var seconds = sample / 33f;
            Assert.True(channels.Translation.Sample(seconds, translation));
            Assert.True(channels.Rotation.Sample(seconds, rotation));
            Assert.True(channels.Scale.Sample(seconds, scale));
            var helper = new SceneTrs(new Vector3((float)translation[0], (float)translation[1], (float)translation[2]),
                new Quaternion((float)rotation[0], (float)rotation[1], (float)rotation[2], (float)rotation[3]),
                new Vector3((float)scale[0], (float)scale[1], (float)scale[2]));
            var written = child * helper.ToMatrix();
            var expected = raw.Sample(seconds, token);
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    Assert.InRange(Math.Abs(written[row, column] - expected[row, column]), 0, 1e-5f);
                }
            }
        }

        Assert.Same(track, clip.MatrixTracks[0]);
    }

    /// <summary>A degree-0 curve holds its controls, which no cubic segment reproduces; the sampled keys stay.</summary>
    [Fact]
    public void HeldCurveKeepsItsSampledKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0, 1, 2], [0, 0, 0, 1, 0, 0, 2, 0, 0]), null, cancellationToken: token);
        var (_, _, spans) = Lower(raw, 2, token, out var refusal);
        Assert.Null(spans);
        Assert.Contains("degree 0", refusal, StringComparison.Ordinal);
    }

    /// <summary>Animated scale/shear beyond the stored-factor allowance has no exact TRS form; the sampled keys stay.</summary>
    [Fact]
    public void AnimatedShearKeepsItsSampledKeys()
    {
        var token = TestContext.Current.CancellationToken;
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 1], [1, 0, 0, 1, .01f, 0]),
            new(1, 3, [0, 1], [0, 1, 0, 0, 1, 0]),
            new(1, 3, [0, 1], [0, 0, 1, 0, 0, 1])
        ];
        var raw = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]), null, rows, token);
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("motion", [], matrixTracks: [track], durationSeconds: 1);
        var refusal = ModelGltfGranny1SpanLowering.Refusal(clip, track, 1, token);
        Assert.Contains("animated scale or shear", refusal, StringComparison.Ordinal);
        Assert.Null(ModelGltfGranny1SpanLowering.Refusal(clip, track, 0, token));
    }

    /// <summary>Samples one track through the writer's own path and offers it to the exact span lowering.</summary>
    private static (SceneAnimation Clip, SceneMatrixTrack Track, ModelGltfGranny2SpanChannels? Spans) Lower(
        SceneGranny1SrtCurve raw, float duration, CancellationToken token, out string? refusal)
    {
        var track = new SceneMatrixTrack(0, raw);
        var clip = new SceneAnimation("motion", [], matrixTracks: [track], durationSeconds: duration);
        // The knots alone, as the plan factors a track the spans will replace.
        var input = ModelGltfGrannySrtInput.PrepareSampled(clip, track, "test", 0, token);
        var factors = ModelGltfAnimatedAffineConversion.LowerNativeCandidate(input, 0, null, token);
        var spans = ModelGltfGranny1SpanLowering.TryLower(clip, track, factors, duration, null, token, out refusal);
        return (clip, track, spans);
    }

    /// <summary>Compares four stored lanes with hand values at the precision the design quotes.</summary>
    private static void AssertLanes(IReadOnlyList<float> values, int offset, double[] expected)
    {
        for (var lane = 0; lane < expected.Length; lane++)
        {
            Assert.InRange(Math.Abs(values[offset + lane] - expected[lane]), 0, 2e-6);
        }
    }

    /// <summary>One animated node under a static ancestor, with one drawn triangle, and one clip of the track.</summary>
    private static ModelDocument Document(SceneGranny1SrtCurve raw, float duration)
    {
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ], [0, 1, 2]);
        return new ModelDocument("fixture", "Granny writer", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("original", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
                new SceneNode("ancestor", Matrix4x4.Identity, [0])
            ],
            [new SceneMesh("mesh", [primitive])], animations:
            [
                new SceneAnimation("motion", [], matrixTracks: [new SceneMatrixTrack(0, raw)],
                    durationSeconds: duration)
            ]);
    }
}
