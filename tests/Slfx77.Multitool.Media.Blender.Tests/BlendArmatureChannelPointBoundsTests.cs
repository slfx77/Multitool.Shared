// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks destination-only contraction against independent stored points and unchanged native source execution.</summary>
public sealed class BlendArmatureChannelPointBoundsTests
{
    private const float Center = 262144;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly SceneAffineMatrixEnvelope AffineIdentity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly byte[] ZeroBytes = [0, 0, 0, 0];
    private static readonly BlendNativeSkinGroup[] Active = [new(0, 1)];
    private static readonly BlendNativeSkinGroup[] Zero = [new(0, 0)];
    private static readonly BlendNativeSkinGroup[] Negative = [new(0, -1)];
    private static readonly BlendNativeSkinGroup[] InvalidZero = [new(1, 0)];

    /// <summary>The completed destination tightens while an independently different native palette remains authoritative.</summary>
    /// <param name="sourceShift">An exact raw source offset absent from the destination factors.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.25f)]
    public void BindContractionContainsStoredDestinationWithoutReplacingNativeSource(float sourceShift)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var charged = 0;
        var refined = fixture.Palette.WithPointBounds([fixture.Proof], count => charged += count, token);
        var point = new Vector3(Center + .5f, 2, 3);
        var original = new B[3];
        var completed = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, fixture.Palette, original, token);
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, refined, completed, token);

        Assert.Equal(1, charged);
        Assert.True(Width(completed) < Width(original),
            $"Completed width {Width(completed):R} must be below original width {Width(original):R}.");
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, Bytes);
        var weights = BlendNativeSkinWeights.Prepare(raw, raw, 1, 1, token);
        var sourceMatrix = Matrix4x4.CreateTranslation(-Center + sourceShift, 0, 0);
        SceneAffineMatrixEnvelope[] sourcePalette = [SceneAffineMatrixEnvelope.FromMatrix(sourceMatrix)];
        var differences = new B[3];
        var bound = BlendNativeSkinPositionBounds.Enclose(weights, 0, point, point, sourcePalette, refined,
            AffineIdentity, Identity, differences, token);
        var source = SceneGranny2SkinMath.TransformPosition(point, Slots, Bytes, [sourceMatrix], token);
        Assert.Equal(.5f + sourceShift, source.X);
        for (var sample = 0; sample <= 32; sample++)
        {
            var destination = StoredDestination(fixture, point, sample);
            Contains(completed, destination);
            Assert.InRange(Vector3.Distance(source, destination), 0, bound);
        }

        Assert.Same(raw, weights.Source);
        Assert.Equal(Bytes, raw.Granny2FourWeightBytes);
    }

    /// <summary>A nonaffine inverse's fourth coordinate scales later translation and must survive every factored dot.</summary>
    [Fact]
    public void FourthCoordinateSurvivesBindContraction()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(true, token);
        var refined = fixture.Palette.WithPointBounds([fixture.Proof], null, token);
        var point = new Vector3(Center + .5f, 2, 3);
        var original = new B[3];
        var completed = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, fixture.Palette, original, token);
        BlendArmatureDestinationBounds.EnclosePosition(point, Active, refined, completed, token);

        Assert.True(Width(completed) < Width(original));
        Assert.True(completed[0].Low > 120); // Resetting intermediate w to one would put x near 64.5.
        for (var sample = 0; sample <= 32; sample++)
        {
            Contains(completed, StoredDestination(fixture, point, sample));
        }
    }

    /// <summary>
    ///     Foreign channels cannot share evidence; optional queries still propagate persistent work and cancellation
    ///     failures.
    /// </summary>
    [Fact]
    public void ExactChannelIdentityAndPersistentFailuresRemainMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var foreign =
            BlendArmatureDestinationPalette.FromRuntimeMatrices(fixture.Palette.Channels, Identity, Identity, token);
        var copiedChannel =
            BlendMatrixEnvelope.FromAffine(new SceneAffineMatrixEnvelope(fixture.Palette.Channels[0].Components));
        var copied = BlendArmatureDestinationPalette.FromRuntimeMatrices([copiedChannel], Identity, Identity, token);
        Assert.Throws<ArgumentException>(() => copied.WithPointBounds([fixture.Proof], null, token));
        // Sharing the exact immutable channel is allowed; modifier spaces remain independently consumed.
        Assert.Same(foreign.Channels[0], foreign.WithPointBounds([fixture.Proof], null, token).Channels[0]);
        Assert.Null(BlendArmatureChannelPointBounds.TryCreate(Identity, Identity, Identity, Identity,
            fixture.Palette.Channels[0], token));
        Assert.Throws<OperationCanceledException>(() => fixture.Palette.WithPointBounds([fixture.Proof], null,
            new CancellationToken(true)));

        var failure = new NotSupportedException("persistent witness work allowance");
        var failing = fixture.Palette.WithPointBounds([fixture.Proof], _ => throw failure, token);
        B[] output = [B.Exact(17), B.Exact(17), B.Exact(17)];
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() => BlendArmatureDestinationBounds.EnclosePosition(
            Vector3.One, Active, failing, output, token)));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        var canceling = fixture.Palette.WithPointBounds([fixture.Proof], count =>
        {
            charged += count;
            canceled.Cancel();
        }, token);
        Assert.Throws<OperationCanceledException>(() => BlendArmatureDestinationBounds.EnclosePosition(
            Vector3.One, Active, canceling, output, canceled.Token));
        Assert.Equal(1, charged);
        Assert.All(output, value => Assert.Equal(17, value.Low));
        Assert.All(output, value => Assert.Equal(17, value.High));
    }

    /// <summary>
    ///     Zero groups skip optional work, but original group identities and native zero-slot finite checks still
    ///     execute.
    /// </summary>
    [Fact]
    public void OriginalZeroSlotAndWeightAdmissionPrecedeOptionalWork()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var refined = fixture.Palette.WithPointBounds([fixture.Proof],
            _ => throw new InvalidOperationException("unexpected optional work"), token);
        var output = new B[3];
        BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, Zero, refined, output, token);
        Contains(output, Vector3.One);
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, Negative, refined, output, token));
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Vector3.One, InvalidZero, refined, output, token));
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, ZeroBytes);
        var weights = BlendNativeSkinWeights.Prepare(raw, raw, 1, 1, token);
        SceneAffineMatrixEnvelope[] huge =
            [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue))];
        Assert.Throws<ArithmeticException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0, new Vector3(2),
            Vector3.One, huge, refined, AffineIdentity, Identity, output, token));
    }

    /// <summary>Builds the original stored graph first and prepares optional evidence against its exact channel.</summary>
    private static Fixture Prepare(bool nonaffine, CancellationToken token)
    {
        var inverseRest = Matrix4x4.CreateTranslation(-Center, 0, 0);
        if (nonaffine)
        {
            inverseRest.M44 = 2;
        }

        var helper = Matrix4x4.CreateTranslation(nonaffine ? 64 : 0, 0, 0);
        var inverse = BlendMatrixEnvelope.FromMatrix(inverseRest);
        var parentInverse = BlendMatrixEnvelope.FromMatrix(helper);
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.FromBounds(1, 1 + 1d / 1024);
        var joint = new BlendMatrixEnvelope(lanes);
        var world = A.Product(Identity, A.Product(parentInverse, joint, token), token);
        var palette =
            BlendArmatureDestinationPalette.FromConstraintTargets([world], [inverse], Identity, Identity, Identity,
                token);
        var proof = BlendArmatureChannelPointBounds.TryCreate(inverse, parentInverse, joint, Identity,
            palette.Channels[0], token);
        Assert.NotNull(proof);
        return new Fixture(palette, proof, inverseRest, helper);
    }

    /// <summary>Sparse dyadic factors permit independent stored evaluation without an ambiguous reduction order.</summary>
    private static Vector3 StoredDestination(Fixture fixture, Vector3 point, int sample)
    {
        var joint = Matrix4x4.CreateScale(1 + sample / 32768f, 1, 1);
        var channel = fixture.InverseRest * (fixture.Helper * joint);
        return Vector3.Transform(point, channel);
    }

    /// <summary>Measures the total interval width without assuming a specific improvement ratio.</summary>
    private static double Width(IReadOnlyList<B> values)
    {
        return values.Sum(static value => value.High - value.Low);
    }

    /// <summary>Checks independently executed destination coordinates against every completed lane.</summary>
    private static void Contains(B[] values, Vector3 point)
    {
        Assert.InRange(point.X, values[0].Low, values[0].High);
        Assert.InRange(point.Y, values[1].Low, values[1].High);
        Assert.InRange(point.Z, values[2].Low, values[2].High);
    }

    /// <summary>Retains the conditional proof plus independent matrices used only for scalar destination checks.</summary>
    private sealed record Fixture(
        BlendArmatureDestinationPalette Palette,
        BlendArmatureChannelPointBounds Proof,
        Matrix4x4 InverseRest,
        Matrix4x4 Helper);
}
