// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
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
    ///     A track the exact conversion cannot take is written as LINEAR factor keys, refined by sampled error, and the
    ///     clip's row names why the track has no exact form. These four converge: the clocked and held translations
    ///     are already right between their keys, and the blend and the animated scale need two passes or fewer.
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

        var row = Assert.Single(fixture.Plan.Fidelity,
            static candidate => candidate.FeatureId == ModelGltfGranny2SampledRow.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(ModelGltfGranny2SampledRow.RefinedReason, row.ReasonCode);
        Assert.Contains(reason, row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     An animated shear has no exact TRS form. AWE's quadratic shear in miniature (L = I + k D, k = (t + 1/2)^2 on
    ///     [0, 1/2], then linear) gets no span channels; its interval [0, 1/2] misses the source by 0.0216 source
    ///     units at the middle (dk = 1/16 times |D| = 0.3455, reach 1), so one pass cuts it into 11 pieces, after which
    ///     the largest sampled deviation is 1.785e-4 against the allowance of 2.5e-4, and the written channels stay
    ///     within the allowance at every probe of the native sample intervals.
    /// </summary>
    [Fact]
    public void AnimatedShearIsRefinedWithinItsAllowance()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = new ModelGltfGranny2SpanFixture(Shear(), 3, token);
        var seeds = Seeds(fixture, token);
        Assert.Null(Assert.Single(fixture.Plan.Tracks).Spans);
        Assert.Equal(seeds.Input.Times.Count + 10, fixture.Factors.Input.Times.Count);
        Assert.Subset(fixture.Factors.Times.ToHashSet(), fixture.Factors.Input.Times.ToHashSet());
        Assert.Equal(fixture.Factors.Times, fixture.Helper(SceneTransformProperty.Rotation).Times);
        Assert.All(fixture.Factors.Input.Times.Except(seeds.Input.Times),
            static seconds => Assert.InRange(seconds, float.Epsilon, .5f));

        var allowance = ModelGlbSavedPoseAcceptance.LimitMetres / 2;
        var row = Assert.Single(fixture.Plan.Fidelity,
            static candidate => candidate.FeatureId == ModelGltfGranny2SampledRow.FeatureId);
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(ModelGltfGranny2SampledRow.RefinedReason, row.ReasonCode);
        Assert.Equal(allowance, row.Bounds!.MaximumError);
        Assert.InRange(row.Bounds.ObservedError!.Value, 1.7e-4, 1.9e-4);
        Assert.Contains("1 Granny 2 matrix track(s)", row.Description, StringComparison.Ordinal);
        Assert.Contains("animated scale or shear", row.Description, StringComparison.Ordinal);
        Assert.Contains("a reach of one source unit is used", row.Description, StringComparison.Ordinal);

        var times = fixture.Factors.Input.Times;
        for (var key = 1; key < times.Count; key++)
        {
            if (!(MathF.BitIncrement(times[key - 1]) < times[key]))
            {
                continue;
            }

            foreach (var amount in new[] { .25, .5, .75 })
            {
                var seconds = (float)(times[key - 1] + ((double)times[key] - times[key - 1]) * amount);
                Assert.InRange(Deviation(fixture.Native(seconds, token), fixture.Written(seconds, token)), 0,
                    allowance + 2e-6);
            }
        }
    }

    /// <summary>
    ///     The instant bound stops the refinement: with no room the clip keeps its native-key factors, with room for
    ///     five instants the widest miss gets five of them, and either way the row is Degraded with the largest
    ///     deviation that remains above the allowance.
    /// </summary>
    /// <param name="room">The instants allowed beyond those the clip already has.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void InstantBoundStopsTheRefinementAsDegraded(int room)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = new ModelGltfGranny2SpanFixture(Shear(), 3, token);
        var seeds = Seeds(fixture, token);
        var instants = new SortedSet<float>(seeds.Input.Times) { 0, 3 };
        foreach (var keys in ModelGlbSavedPoseSelection.KeyTimes(fixture.Clip))
        {
            instants.UnionWith(keys.Where(static seconds => seconds is >= 0 and <= 3));
        }

        var bound = instants.Count + room;
        var (factors, row) = ModelGltfGranny2SampledRefinement.Refine(0, [seeds],
            ["The track has animated scale or shear, which has no exact TRS form."], [null],
            ModelGlbSavedPoseAcceptance.LimitMetres / 2, 0, null, bound, token);

        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(ModelGltfGranny2SampledRow.BudgetReason, row.ReasonCode);
        Assert.Equal(ModelGltfGranny2SampledRow.FeatureId, row.FeatureId);
        Assert.True(row.Bounds!.ObservedError > row.Bounds.MaximumError);
        Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"its bound of {bound} distinct key instants"),
            row.Description, StringComparison.Ordinal);
        var refined = Assert.Single(factors);
        Assert.Equal(seeds.Input.Times.Count + room, refined.Input.Times.Count);
        if (room == 0)
        {
            Assert.Same(seeds, refined);
        }
    }

    /// <summary>
    ///     AWE's quadratic shear clip on one node: scale/shear rows of degree 2 with knots -1/2, 1/2, 1/2 and 3 whose
    ///     controls are I + j D for j = 0 to 3, so the local matrix is I + k D with k = (t + 1/2)^2 up to 1/2 s and
    ///     1 + 4 (t - 1/2) / 5 after it (Gr2NativeAnimationOracle).
    /// </summary>
    internal static SceneGranny2SrtCurve Shear()
    {
        float[] knots = [-.5f, .5f, .5f, 3];
        SceneGrannyCurve[] rows =
        [
            new(2, 3, knots, [1, 0, 0, 1.25f, .0625f, -.0625f, 1.5f, .125f, -.125f, 1.75f, .1875f, -.1875f], 3),
            new(2, 3, knots, [0, 1, 0, .125f, .875f, .015625f, .25f, .75f, .03125f, .375f, .625f, .046875f], 3),
            new(2, 3, knots,
                [0, 0, 1, -.03125f, .03125f, 1.125f, -.0625f, .0625f, 1.25f, -.09375f, .09375f, 1.375f], 3)
        ];
        return ModelGltfGranny2KnotSpanTests.Raw(null, null, rows, SceneGranny2Precision.Pc24);
    }

    /// <summary>Factors the fixture's track at its native keys only, as the first planning pass does.</summary>
    private static ModelGltfAnimatedAffineResult Seeds(ModelGltfGranny2SpanFixture fixture, CancellationToken token)
    {
        return ModelGltfAnimatedAffineConversion.LowerNativeCandidate(
            ModelGltfGranny2AnimationInput.Prepare(fixture.Clip, fixture.Track, null, token), token);
    }

    /// <summary>The refinement's deviation at reach 1: the 3x3 difference's Frobenius norm plus the shift.</summary>
    private static double Deviation(Matrix4x4 native, Matrix4x4 written)
    {
        double squared = 0, moved = 0;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var difference = (double)native[row, column] - written[row, column];
                squared += difference * difference;
            }

            var shift = (double)native[3, row] - written[3, row];
            moved += shift * shift;
        }

        return Math.Sqrt(squared) + Math.Sqrt(moved);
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
