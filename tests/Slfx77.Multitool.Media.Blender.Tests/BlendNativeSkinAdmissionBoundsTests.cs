// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Admission may omit optional point work only after the complete coarse world comparison succeeds.</summary>
public sealed class BlendNativeSkinAdmissionBoundsTests
{
    private const float Center = 262144;
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly SceneAffineMatrixEnvelope AffineIdentity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly int[] Slots = [0, 0, 0, 0];

    /// <summary>An inclusive coarse allowance preserves every result lane and skips either optional work owner.</summary>
    /// <param name="modifier">Uses the modifier-input contraction instead of the channel point proof.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdmittedCoarseComparisonSkipsOptionalWork(bool modifier)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(modifier, token);
        var weights = Weights(false, token);
        var expected = Sentinels();
        var coarse = BlendNativeSkinPositionBounds.Enclose(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], fixture.Palette, AffineIdentity, Identity, expected, out var expectedDiagnostic, token);
        var charged = 0;
        var refined = Attach(fixture, _ =>
        {
            charged++;
            throw new InvalidOperationException("An admitted coarse comparison must not request optional proof work.");
        }, token);
        var actual = Sentinels();

        var admitted = BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], refined, AffineIdentity, Identity, actual, coarse, out var diagnostic, token);

        Assert.Equal(0, charged);
        Assert.True(double.IsFinite(admitted));
        Assert.Equal(BitConverter.DoubleToInt64Bits(coarse), BitConverter.DoubleToInt64Bits(admitted));
        Assert.Equal(expected, actual);
        Assert.Equal(expectedDiagnostic, diagnostic);
        var armature = Assert.IsType<BlendArmaturePointDiagnostic>(diagnostic.Armature);
        Assert.False(armature.PointProof);
        Assert.Null(armature.InputContraction);
        Assert.Equal(B.Exact(101), actual[3]);
    }

    /// <summary>A failed coarse allowance reproduces the full result and diagnostics without reevaluating the native source.</summary>
    /// <param name="modifier">Uses the modifier-input contraction instead of the channel point proof.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowAllowanceRunsTheOriginalContractionExactlyOnce(bool modifier)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(modifier, token);
        var weights = Weights(false, token);
        var charged = 0;
        var refined = Attach(fixture, count => charged += count, token);
        var fullSource = new CountingPalette(fixture.Source);
        var expected = Sentinels();
        var full = BlendNativeSkinPositionBounds.Enclose(weights, 0, fixture.Point, fixture.Point,
            fullSource, refined, AffineIdentity, Identity, expected, out var expectedDiagnostic, token);
        Assert.Equal(1, charged);
        var coarse = BlendNativeSkinPositionBounds.Enclose(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], fixture.Palette, AffineIdentity, Identity, new B[3], token);
        Assert.True(full < coarse, $"The fixture must tighten: full {full:R}, coarse {coarse:R}.");
        var limit = full + (coarse - full) / 2;
        var admissionSource = new CountingPalette(fixture.Source);
        var actual = Sentinels();
        charged = 0;

        var admitted = BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, fixture.Point, fixture.Point,
            admissionSource, refined, AffineIdentity, Identity, actual, limit, out var diagnostic, token);

        Assert.Equal(1, charged);
        Assert.InRange(admitted, 0, limit);
        Assert.Equal(BitConverter.DoubleToInt64Bits(full), BitConverter.DoubleToInt64Bits(admitted));
        Assert.Equal(expected, actual);
        Assert.Equal(expectedDiagnostic, diagnostic);
        Assert.True(fullSource.Reads > 0);
        Assert.Equal(fullSource.Reads, admissionSource.Reads);
        var armature = Assert.IsType<BlendArmaturePointDiagnostic>(diagnostic.Armature);
        if (modifier)
        {
            Assert.True(Assert.IsType<BlendArmatureInputPointDiagnostic>(armature.InputContraction).Completed);
        }
        else
        {
            Assert.True(armature.Completed);
        }
    }

    /// <summary>A permissive local comparison cannot hide displacement introduced by the destination mesh world.</summary>
    [Fact]
    public void WorldDisplacementMustMeetTheAllowanceBeforeOptionalWorkIsSkipped()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var weights = Weights(false, token);
        var local = BlendNativeSkinPositionBounds.Enclose(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], fixture.Palette, AffineIdentity, Identity, new B[3], token);
        const double limit = 1024;
        Assert.InRange(local, 0, limit);
        var world = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(4096, 0, 0));
        var charged = 0;
        var refined = Attach(fixture, count => charged += count, token);
        var expected = Sentinels();
        var full = BlendNativeSkinPositionBounds.Enclose(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], refined, AffineIdentity, world, expected, out var expectedDiagnostic, token);
        charged = 0;
        var actual = Sentinels();

        var admitted = BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], refined, AffineIdentity, world, actual, limit, out var diagnostic, token);

        Assert.Equal(1, charged);
        Assert.True(admitted > limit);
        Assert.Equal(BitConverter.DoubleToInt64Bits(full), BitConverter.DoubleToInt64Bits(admitted));
        Assert.Equal(expected, actual);
        Assert.Equal(expectedDiagnostic, diagnostic);
    }

    /// <summary>Cancellation after the modifier fallback charge preserves both caller outputs.</summary>
    [Fact]
    public void CancellationKeepsDifferencesAndDiagnosticAtomic()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(true, token);
        var weights = Weights(false, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        var refined = Attach(fixture, count =>
        {
            charged += count;
            cancellation.Cancel();
        }, token);
        var actual = Sentinels();
        var diagnostic = DiagnosticSentinel();
        var previous = diagnostic;
        var failure = Assert.Throws<OperationCanceledException>(() =>
            BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, fixture.Point, fixture.Point,
                [fixture.Source], refined, AffineIdentity, Identity, actual, 0, out diagnostic, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(1, charged);
        Assert.Equal(Sentinels(), actual);
        Assert.Equal(previous, diagnostic);
    }

    /// <summary>An untagged full-path work refusal must not be mistaken for a numerical coarse refusal.</summary>
    [Fact]
    public void FallbackWorkRefusalCannotPublishTheCoarseResult()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var weights = Weights(false, token);
        var refusal = new NotSupportedException("Optional point work allowance exhausted.");
        var charged = 0;
        var refined = Attach(fixture, count =>
        {
            charged += count;
            throw refusal;
        }, token);
        var actual = Sentinels();
        var diagnostic = DiagnosticSentinel();
        var previous = diagnostic;

        var failure = Assert.Throws<NotSupportedException>(() =>
            BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, fixture.Point, fixture.Point,
                [fixture.Source], refined, AffineIdentity, Identity, actual, 0, out diagnostic, token));

        Assert.Same(refusal, failure);
        Assert.Equal(1, charged);
        Assert.Equal(Sentinels(), actual);
        Assert.Equal(previous, diagnostic);
    }

    /// <summary>A nonfinite coarse world transform still gets the original finite contracted comparison.</summary>
    [Fact]
    public void NumericCoarseRefusalFallsBackToTheFullComparison()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var weights = Weights(false, token);
        var world = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue / 64));
        Assert.Throws<NotSupportedException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0,
            fixture.Point, fixture.Point, [fixture.Source], fixture.Palette, AffineIdentity, world, new B[3], token));
        var charged = 0;
        var refined = Attach(fixture, count => charged += count, token);
        var expected = Sentinels();
        var full = BlendNativeSkinPositionBounds.Enclose(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], refined, AffineIdentity, world, expected, out var expectedDiagnostic, token);
        Assert.True(double.IsFinite(full));
        charged = 0;
        var actual = Sentinels();

        var admitted = BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0, fixture.Point, fixture.Point,
            [fixture.Source], refined, AffineIdentity, world, actual, double.MaxValue, out var diagnostic, token);

        Assert.Equal(1, charged);
        Assert.Equal(BitConverter.DoubleToInt64Bits(full), BitConverter.DoubleToInt64Bits(admitted));
        Assert.Equal(expected, actual);
        Assert.Equal(expectedDiagnostic, diagnostic);
    }

    /// <summary>A loose allowance still executes native intermediates in original zero-weight slots.</summary>
    [Fact]
    public void SourceExecutionFailurePrecedesAnyOptionalWork()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Prepare(false, token);
        var weights = Weights(true, token);
        var charged = 0;
        var refined = Attach(fixture, count => charged += count, token);
        var huge = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue));
        var actual = Sentinels();
        var diagnostic = DiagnosticSentinel();
        var previous = diagnostic;

        Assert.Throws<ArithmeticException>(() => BlendNativeSkinPositionBounds.EncloseForAdmission(weights, 0,
            new Vector3(2), fixture.Point, [huge], refined, AffineIdentity, Identity, actual, double.MaxValue,
            out diagnostic, token));

        Assert.Equal(0, charged);
        Assert.Equal(Sentinels(), actual);
        Assert.Equal(previous, diagnostic);
    }

    /// <summary>
    ///     Uses the established channel cancellation or widened modifier-input fixture with an independent native
    ///     palette.
    /// </summary>
    private static Fixture Prepare(bool modifier, CancellationToken token)
    {
        if (modifier)
        {
            var channel = Matrix4x4.CreateRotationZ(.375f) * Matrix4x4.CreateTranslation(17, -11, 9);
            var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([BlendMatrixEnvelope.FromMatrix(channel)],
                WidenInput(), Identity, token);
            return new Fixture(new Vector3(261.25f, -26.75f, 40.5f), SceneAffineMatrixEnvelope.FromMatrix(channel),
                palette, null);
        }

        var inverseMatrix = Matrix4x4.CreateTranslation(-Center, 0, 0);
        var inverse = BlendMatrixEnvelope.FromMatrix(inverseMatrix);
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.FromBounds(1, 1 + 1d / 1024);
        var joint = new BlendMatrixEnvelope(lanes);
        var world = A.Product(Identity, A.Product(Identity, joint, token), token);
        var destination =
            BlendArmatureDestinationPalette.FromConstraintTargets([world], [inverse], Identity, Identity, Identity,
                token);
        var proof = BlendArmatureChannelPointBounds.TryCreate(inverse, Identity, joint, Identity,
            destination.Channels[0], token);
        Assert.NotNull(proof);
        return new Fixture(new Vector3(Center + .5f, 2, 3), SceneAffineMatrixEnvelope.FromMatrix(inverseMatrix),
            destination, proof);
    }

    /// <summary>Attaches exactly one optional contraction and its observable persistent work owner.</summary>
    private static BlendArmatureDestinationPalette Attach(Fixture fixture, Action<int> charge, CancellationToken token)
    {
        return fixture.Proof is { } proof
            ? fixture.Palette.WithPointBounds([proof], charge, token)
            : fixture.Palette.WithModifierContraction(charge, token);
    }

    /// <summary>Retains the modifier test's independent linear and translation uncertainty.</summary>
    private static BlendMatrixEnvelope WidenInput()
    {
        var lanes = Identity.Components.ToArray();
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                lanes[row * 4 + column] = row == column ? B.FromBounds(1 - 1e-6, 1 + 1e-6) : B.FromBounds(-1e-6, 1e-6);
            }

            lanes[12 + row] = B.FromBounds(-1e-4, 1e-4);
        }

        return new BlendMatrixEnvelope(lanes);
    }

    /// <summary>Preserves the native four-slot bytes and their corresponding emitted groups.</summary>
    private static BlendNativeSkinWeights Weights(bool zero, CancellationToken token)
    {
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Slots, zero ? [0, 0, 0, 0] : [255, 0, 0, 0]);
        return BlendNativeSkinWeights.Prepare(raw, raw, 1, 1, token);
    }

    /// <summary>Includes a trailing lane to check the successful and failing publication boundaries.</summary>
    private static B[] Sentinels()
    {
        return [B.Exact(17), B.Exact(19), B.Exact(23), B.Exact(101)];
    }

    /// <summary>Distinguishes an unpublished diagnostic from a valid comparison or a default struct.</summary>
    private static BlendNativePositionDiagnostic DiagnosticSentinel()
    {
        return new BlendNativePositionDiagnostic(71, 2, B.Exact(29), B.Exact(31), 37, true);
    }

    /// <summary>Retains the runtime operands and optional channel evidence without preparing any query work.</summary>
    private sealed record Fixture(
        Vector3 Point,
        SceneAffineMatrixEnvelope Source,
        BlendArmatureDestinationPalette Palette,
        BlendArmatureChannelPointBounds? Proof);

    /// <summary>Observes native palette reads without changing any matrix or declared source domain.</summary>
    private sealed class CountingPalette(SceneAffineMatrixEnvelope matrix) : IReadOnlyList<SceneAffineMatrixEnvelope>
    {
        internal int Reads { get; private set; }

        /// <summary>Reports the single matrix exposed by the palette.</summary>
        public int Count => 1;

        /// <summary>Returns the sole matrix and increments the read counter; every index other than zero is rejected.</summary>
        public SceneAffineMatrixEnvelope this[int index]
        {
            get
            {
                ArgumentOutOfRangeException.ThrowIfNotEqual(index, 0);
                Reads++;
                return matrix;
            }
        }

        /// <summary>Yields the sole matrix without incrementing the indexer read counter.</summary>
        public IEnumerator<SceneAffineMatrixEnvelope> GetEnumerator()
        {
            yield return matrix;
        }

        /// <summary>Returns the generic enumerator, which does not charge indexer reads.</summary>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
