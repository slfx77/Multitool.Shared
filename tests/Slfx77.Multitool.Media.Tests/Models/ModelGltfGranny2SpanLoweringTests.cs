// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks which Granny 2 tracks the exact span lowering takes, and what the others keep.</summary>
public sealed class ModelGltfGranny2SpanLoweringTests
{
    private static readonly SceneTransformProperty[] HelperProperties =
        [SceneTransformProperty.Rotation, SceneTransformProperty.Scale, SceneTransformProperty.Translation];

    /// <summary>A track whose curves each hold one control gets no span channels and keeps two factor keys.</summary>
    [Fact]
    public void ConstantTrackKeepsItsFactorKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = ModelGltfGranny2KnotSpanTests.Raw(new SceneGrannyCurve(0, 3, [0], [1, 2, 3]),
            new SceneGrannyCurve(0, 4, [0], [0, 0, .6f, .8f]));
        var fixture = new ModelGltfGranny2SpanFixture(raw, 1, token);
        Assert.Null(Assert.Single(fixture.Plan.Tracks).Spans);
        Assert.Null(ModelGltfGranny2SpanLowering.TryLower(fixture.Clip, fixture.Track, fixture.Factors, 1, null, token,
            out var refusal));
        Assert.Null(refusal);
        Assert.Equal(new float[] { 0, 1 }, fixture.Factors.Times);
        foreach (var property in HelperProperties)
        {
            var channel = fixture.Helper(property);
            Assert.Equal(SceneInterpolation.Linear, channel.Interpolation);
            Assert.Equal(fixture.Factors.Times, channel.Times);
            Assert.Equal(Components(property, fixture.Factors.Parents).Select(BitConverter.SingleToInt32Bits),
                channel.Values.Select(BitConverter.SingleToInt32Bits));
        }
    }

    /// <summary>
    ///     A constant shear with an animated rotation stays exact: the shear is carried by one constant child
    ///     rotation and helper scale, and the written matrices agree with the native ones within the self-check
    ///     allowance. A constant mirror is not covered here: with an animated rotation the existing affine factor
    ///     seeding refuses it at planning ("factor continuity cannot be certified"), before any span is lowered.
    /// </summary>
    [Fact]
    public void ConstantShearKeepsAnAnimatedRotationExact()
    {
        var token = TestContext.Current.CancellationToken;
        SceneGrannyCurve[] rows =
            [new(0, 3, [0], [1, .25f, 0]), new(0, 3, [0], [0, 1, 0]), new(0, 3, [0], [0, 0, 1])];
        var translation = new SceneGrannyCurve(1, 3, [0, 3], [0, 0, 0, .3f, .2f, .1f]);
        var raw = ModelGltfGranny2KnotSpanTests.Raw(translation, ModelGltfGranny2KnotSpanTests.Miniature(), rows,
            SceneGranny2Precision.Pc24);
        var fixture = new ModelGltfGranny2SpanFixture(raw, 3, token);
        var spans = Assert.Single(fixture.Plan.Tracks).Spans;
        Assert.NotNull(spans);
        Assert.Equal(new float[] { 0, 1, 2, 3 }, spans.Rotation.Times);
        Assert.Equal(new float[] { 0, 3 }, spans.Translation.Times);
        var allowance = 4 * ModelGltfAnimatedAffineConversion.MaximumNormalizedFactorError *
                        fixture.Factors.Input.Magnitude;
        for (var knot = 0; knot < 3; knot++)
        {
            for (var step = 0; step <= 32; step++)
            {
                var seconds = knot + step / 32f;
                var native = fixture.Native(seconds, token);
                var written = fixture.Written(seconds, token);
                for (var row = 0; row < 4; row++)
                {
                    for (var column = 0; column < 3; column++)
                    {
                        Assert.InRange(Math.Abs((double)native[row, column] - written[row, column]), 0, allowance);
                    }
                }
            }
        }

        Assert.NotEqual(Quaternion.Identity, spans.ChildRotation);
    }

    /// <summary>
    ///     A track the exact conversion cannot take keeps its native-key factors as LINEAR channels, and the conversion
    ///     names why.
    /// </summary>
    /// <param name="kind">The property that makes the track unsuitable.</param>
    /// <param name="reason">A phrase of the expected refusal.</param>
    [Theory]
    [InlineData("clock", "clock")]
    [InlineData("scale", "scale or shear")]
    [InlineData("blend", "closer to zero")]
    [InlineData("held", "degree 0")]
    public void TrackTheSpansCannotTakeKeepsItsFactorKeys(string kind, string reason)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Unsuitable(kind, token);
        Assert.Null(Assert.Single(fixture.Plan.Tracks).Spans);
        Assert.Null(ModelGltfGranny2SpanLowering.TryLower(fixture.Clip, fixture.Track, fixture.Factors,
            fixture.Factors.Times[^1], null, token, out var refusal));
        Assert.NotNull(refusal);
        Assert.Contains(reason, refusal, StringComparison.Ordinal);
        foreach (var property in HelperProperties)
        {
            var channel = fixture.Helper(property);
            Assert.Equal(SceneInterpolation.Linear, channel.Interpolation);
            Assert.Equal(fixture.Factors.Times, channel.Times);
        }
    }

    /// <summary>Seed factors of another track are a programming error, not a refusal.</summary>
    [Fact]
    public void SeedsOfAnotherTrackAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var first = new ModelGltfGranny2SpanFixture(
            ModelGltfGranny2KnotSpanTests.Raw(null, ModelGltfGranny2KnotSpanTests.Miniature()), 3, token);
        var second = new ModelGltfGranny2SpanFixture(
            ModelGltfGranny2KnotSpanTests.Raw(null, ModelGltfGranny2KnotSpanTests.Miniature()), 3, token);
        Assert.Throws<ArgumentException>(() => ModelGltfGranny2SpanLowering.TryLower(first.Clip, first.Track,
            second.Factors, 3, null, token, out _));
    }

    /// <summary>Builds a planned track of one kind the exact conversion does not take.</summary>
    private static ModelGltfGranny2SpanFixture Unsuitable(string kind, CancellationToken token)
    {
        var s = MathF.Sqrt(.5f);
        return kind switch
        {
            "clock" => new ModelGltfGranny2SpanFixture(
                ModelGltfGranny2KnotSpanTests.Raw(new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 0, 0, 1, .5f, 0, 2, 0, 0]),
                    null), null, token, new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp)),
            "scale" => new ModelGltfGranny2SpanFixture(ModelGltfGranny2KnotSpanTests.Raw(null,
                new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, s, s]),
                [
                    new SceneGrannyCurve(1, 3, [0, 1], [1, 0, 0, 2, 0, 0]),
                    new SceneGrannyCurve(1, 3, [0, 1], [0, 1, 0, 0, 1, 0]),
                    new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 1, 0, 0, 1])
                ]), 1, token),
            "blend" => new ModelGltfGranny2SpanFixture(ModelGltfGranny2KnotSpanTests.Raw(null,
                new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, .5f, -.8660254f])), 1, token),
            "held" => new ModelGltfGranny2SpanFixture(ModelGltfGranny2KnotSpanTests.Raw(
                new SceneGrannyCurve(0, 3, [0, 1, 2], [0, 0, 0, 1, 0, 0, 2, 0, 0]), null), 2, token),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    /// <summary>The key-major components of one property of stored factors.</summary>
    private static float[] Components(SceneTransformProperty property, IReadOnlyList<SceneTrs> factors)
    {
        return property switch
        {
            SceneTransformProperty.Rotation => factors.SelectMany(static factor => new[]
                { factor.Rotation.X, factor.Rotation.Y, factor.Rotation.Z, factor.Rotation.W }).ToArray(),
            SceneTransformProperty.Scale => factors.SelectMany(static factor => new[]
                { factor.Scale.X, factor.Scale.Y, factor.Scale.Z }).ToArray(),
            _ => factors.SelectMany(static factor => new[]
                { factor.Translation.X, factor.Translation.Y, factor.Translation.Z }).ToArray()
        };
    }
}
