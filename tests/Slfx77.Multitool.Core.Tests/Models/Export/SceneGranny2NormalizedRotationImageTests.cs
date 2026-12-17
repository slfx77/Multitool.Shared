// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks source-normalization correlation through the actual SSE world basis without changing public or x87
///     frames.
/// </summary>
public sealed class SceneGranny2NormalizedRotationImageTests
{
    /// <summary>
    ///     The captured root shape contracts both off-diagonal signs and contains every stored quaternion in a complete
    ///     box.
    /// </summary>
    /// <param name="precision">The native pose finalizer precision.</param>
    /// <param name="negate">The fixed contribution sign.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void RootShapeContractsOffDiagonalBasisAndContainsEveryStoredInput(SceneGranny2Precision precision,
        bool negate)
    {
        var token = TestContext.Current.CancellationToken;
        var signs = Sign(negate);
        var raw = RootBox();
        var retainedRaw = raw.ToArray();
        var components = IndependentComponents(raw, precision, negate);
        var legacyComponents = components.ToArray();
        SceneGranny2NormalizedComponentImages.TryContract(raw, precision, signs, legacyComponents, token);
        var independentBasis = CopyBasis(PublicFrame(legacyComponents, precision));
        var basis = SentinelBasis();

        Assert.True(SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(
            raw, precision, signs, components, basis, token));

        AssertIntervals(retainedRaw, raw);
        AssertIntervals(legacyComponents, components);
        foreach (var lane in new[] { 1, 3 })
        {
            Assert.True(Width(basis[lane]) < .8 * Width(independentBasis[lane]),
                $"Off-diagonal lane {lane} did not substantially improve its independent component image.");
        }

        Assert.True(basis[1].High < 0);
        Assert.True(basis[3].Low > 0);
        var zValues = StoredValues(raw[2]);
        var wValues = StoredValues(raw[3]);
        Assert.Equal(1089, zValues.Count * wValues.Count);
        Assert.True(zValues.Count * wValues.Count > SceneStoredQuaternionDomain.MaximumTuples);
        foreach (var z in zValues)
        foreach (var w in wValues)
        {
            AssertNativeSample(new Quaternion(0, 0, z, w), precision, negate, components, basis);
        }
    }

    /// <summary>
    ///     The native polynomial's residual amplitude remains visible instead of projecting an almost-unit quaternion
    ///     onto the sphere.
    /// </summary>
    /// <param name="precision">The source finalizer policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NonunitPolynomialAmplitudeIsRetainedInSseBasis(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var rawQuaternion = new Quaternion(0, 0, .95f, 0);
        Bound[] raw = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(.95f), Bound.Exact(0)];
        foreach (var negate in new[] { false, true })
        {
            var components = IndependentComponents(raw, precision, negate);
            var basis = SentinelBasis();
            Assert.True(SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(
                raw, precision, Sign(negate), components, basis, token));
            AssertNativeSample(rawQuaternion, precision, negate, components, basis);
            var finalized = SceneGranny2PoseMath.NormalizeAccumulatedRotation(negate ? -rawQuaternion : rawQuaternion,
                precision, token);
            Assert.True(Math.Abs(finalized.LengthSquared() - 1) > 1e-6);
            Assert.True(basis[0].Low > -1 && basis[4].Low > -1,
                "Exact unit normalization would replace both retained diagonal values with minus one.");
        }
    }

    /// <summary>
    ///     Only the admitted source owner transports the basis image; public lane copies and x87 dispatch keep their
    ///     original behavior.
    /// </summary>
    /// <param name="precision">The source sampling and x87 policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void DefinedSourceOwnsSseEvidenceWhilePublicAndX87FramesRemainUnchanged(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var raw = RootBox();
        var rotation = new SceneGrannyCurve(1, 4, [0, 1],
            [0, 0, (float)raw[2].Low, (float)raw[3].Low, 0, 0, (float)raw[2].High, (float)raw[3].High]);
        var controls = rotation.ControlPoints.ToArray();
        var source =
            new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, rotation, null, precision, precision, token);
        var frame = SceneGranny2SrtBounds.EncloseDefined(source, .25f, .75f, token);
        Assert.NotNull(frame.SseRotationImage);
        var publicCopy = new SceneGranny2FrameBounds(frame.Lanes, frame.Components, frame.Precision);
        Assert.Null(publicCopy.SseRotationImage);
        AssertIntervals(frame.Lanes, publicCopy.Lanes);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var sourceWorld = SceneGranny2TransformBounds.ComposeWorld(frame, identity, token);
        var publicWorld = SceneGranny2TransformBounds.ComposeWorld(publicCopy, identity, token);
        Assert.True(Width(sourceWorld.Components[1]) < Width(publicWorld.Components[1]));
        Assert.True(Width(sourceWorld.Components[4]) < Width(publicWorld.Components[4]));
        AssertIntervals(SceneGranny2TransformBounds.BuildLocalComposite(publicCopy, token).Components,
            SceneGranny2TransformBounds.BuildLocalComposite(frame, token).Components);

        var flags = frame.Components | SceneGranny2TransformComponents.ScaleShear;
        var taggedX87 = new SceneGranny2FrameBounds(frame.Lanes, flags, precision, frame.RotationSigns, [],
            frame.SseRotationImage.ToArray());
        var plainX87 = new SceneGranny2FrameBounds(frame.Lanes, flags, precision);
        AssertIntervals(SceneGranny2TransformBounds.ComposeWorld(plainX87, identity, token).Components,
            SceneGranny2TransformBounds.ComposeWorld(taggedX87, identity, token).Components);
        AssertIntervals(SceneGranny2TransformBounds.BuildLocalComposite(plainX87, token).Components,
            SceneGranny2TransformBounds.BuildLocalComposite(taggedX87, token).Components);
        for (var index = 0; index <= 8; index++)
        {
            var sample = source.SampleFrame(.25 + index / 16d, token);
            AssertMatrix(sample.ComposeWorld(Matrix4x4.Identity, token), sourceWorld);
            AssertMatrix(sample.ToLocalMatrix(token), SceneGranny2TransformBounds.BuildLocalComposite(frame, token));
            AssertRotation(sample.Transform.Rotation, frame.Rotation);
        }

        Assert.Same(rotation, source.Rotation);
        Assert.Equal(controls, rotation.ControlPoints);
    }

    /// <summary>Optional evidence is owned, and a disjoint ninth lane cannot publish eight earlier matrix contractions.</summary>
    [Fact]
    [SuppressMessage("Sonar", "S4143", Justification =
        "Mutating the caller-owned basis after construction verifies that frame evidence was defensively copied.")]
    public void OptionalBasisMetadataIsOwnedAndItsIntersectionIsAtomic()
    {
        var precision = SceneGranny2Precision.Pc24;
        var frame = PublicFrame(IndependentComponents(RootBox(), precision, false), precision);
        var original = CopyBasis(frame);
        var candidate = original.ToArray();
        candidate[0] = Bound.Exact(original[0].Center());
        candidate[8] = Bound.Exact(-5);
        var tagged = new SceneGranny2FrameBounds(frame.Lanes, frame.Components, precision,
            SceneGranny2FrameBounds.KeepRotationSign, [], candidate);
        candidate[0] = Bound.Exact(100);
        candidate[8] = original[8];

        Assert.NotNull(tagged.SseRotationImage);
        Assert.Equal(-5, tagged.SseRotationImage[8].Low);
        AssertIntervals(original, CopyBasis(tagged));
        Assert.Null(frame.SseRotationImage);
    }

    /// <summary>
    ///     Reciprocal or mixed branches, unstable signs, invalid precision and inconsistent final ranges publish no
    ///     optional image.
    /// </summary>
    /// <param name="precision">The source finalizer policy.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void UnavailableSourceEvidenceLeavesBothOutputsUnchanged(SceneGranny2Precision precision)
    {
        for (var failure = 0; failure < 7; failure++)
        {
            var raw = RootBox();
            var components = Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
            var basis = SentinelBasis();
            var signs = SceneGranny2FrameBounds.KeepRotationSign;
            var selectedPrecision = precision;
            switch (failure)
            {
                case 0: raw = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.FromBounds(1.2f, 1.3f)]; break;
                case 1: raw = ThresholdBox(.9f); break;
                case 2: raw = ThresholdBox(1.1f); break;
                case 3: signs |= SceneGranny2FrameBounds.NegateRotationSign; break;
                case 4: selectedPrecision = (SceneGranny2Precision)(-1); break;
                case 5: raw[2] = Bound.Exact(double.NaN); break;
                case 6: components[3] = Bound.FromBounds(10, 11); break;
            }

            var retainedComponents = components.ToArray();
            var retainedBasis = basis.ToArray();

            Assert.False(SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(
                raw, selectedPrecision, signs, components, basis, TestContext.Current.CancellationToken));

            AssertIntervals(retainedComponents, components);
            AssertIntervals(retainedBasis, basis);
        }
    }

    /// <summary>Cancellation and invalid buffer shapes leave both caller-owned output buffers untouched.</summary>
    [Fact]
    public void CancellationAndInvalidShapesPublishNeitherOutput()
    {
        var raw = RootBox();
        var components = IndependentComponents(raw, SceneGranny2Precision.Pc24, false);
        var basis = SentinelBasis();
        var retainedComponents = components.ToArray();
        var retainedBasis = basis.ToArray();
        var canceled = new CancellationToken(true);
        var error = Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(raw, SceneGranny2Precision.Pc24,
                SceneGranny2FrameBounds.KeepRotationSign, components, basis, canceled));
        Assert.Equal(canceled, error.CancellationToken);
        AssertIntervals(retainedComponents, components);
        AssertIntervals(retainedBasis, basis);
        foreach (var (rawCount, componentCount, basisCount) in new[] { (3, 4, 9), (4, 3, 9), (4, 4, 8), (4, 4, 10) })
        {
            var invalidRaw = Enumerable.Repeat(Bound.Exact(.5), rawCount).ToArray();
            var output = Enumerable.Repeat(Bound.FromBounds(-2, 2), componentCount).ToArray();
            var rotation = Enumerable.Repeat(Bound.Exact(123), basisCount).ToArray();
            var retainedOutput = output.ToArray();
            var retainedRotation = rotation.ToArray();
            Assert.Throws<ArgumentException>(() => SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(
                invalidRaw, SceneGranny2Precision.Pc24, SceneGranny2FrameBounds.KeepRotationSign,
                output, rotation, TestContext.Current.CancellationToken));
            AssertIntervals(retainedOutput, output);
            AssertIntervals(retainedRotation, rotation);
        }
    }

    /// <summary>
    ///     Retains the observed root orientation shape in a complete 33-by-33 stored domain, without claiming it is the
    ///     whole asset.
    /// </summary>
    /// <returns>Four raw stored quaternion ranges before source normalization.</returns>
    private static Bound[] RootBox()
    {
        return [Bound.Exact(0), Bound.Exact(0), Expand(-.6787619f, 16), Expand(.7343584f, 16)];
    }

    /// <summary>Constructs a complete stored box crossing one original squared-norm branch threshold.</summary>
    /// <param name="threshold">The exact original Float32 threshold.</param>
    /// <returns>A scalar-axis raw quaternion box.</returns>
    private static Bound[] ThresholdBox(float threshold)
    {
        return [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Expand(MathF.Sqrt(threshold), 1)];
    }

    /// <summary>Expands a finite stored value by a fixed number of adjacent Float32 values in each direction.</summary>
    /// <param name="value">The retained center.</param>
    /// <param name="steps">The bounded predecessor/successor count.</param>
    /// <returns>The exact inclusive stored endpoints.</returns>
    private static Bound Expand(float value, int steps)
    {
        var low = value;
        var high = value;
        for (var index = 0; index < steps; index++)
        {
            low = MathF.BitDecrement(low);
            high = MathF.BitIncrement(high);
        }

        return Bound.FromBounds(low, high);
    }

    /// <summary>Admits the independent original normalization graph before either optional component or basis correlation.</summary>
    /// <param name="raw">Stored raw quaternion ranges.</param>
    /// <param name="precision">The original policy.</param>
    /// <param name="negate">The fixed contribution sign.</param>
    /// <returns>Four conservative finalized component images.</returns>
    private static Bound[] IndependentComponents(Bound[] raw, SceneGranny2Precision precision, bool negate)
    {
        var arithmetic = new SceneGranny2DomainArithmetic(precision, true);
        var q = raw.Select(Domain.FromStoredRange).ToArray();
        var norm = arithmetic.Add(arithmetic.Square(q[2]), arithmetic.Square(q[1]));
        norm = arithmetic.Add(norm, arithmetic.Square(q[0]));
        norm = arithmetic.Add(norm, arithmetic.Square(q[3]));
        var stored = SceneGranny2DomainArithmetic.Store(norm);
        Assert.InRange(stored.Low, .9f, 1.1f);
        Assert.InRange(stored.High, .9f, 1.1f);
        var residual = arithmetic.Subtract(Domain.Exact(3), stored);
        var weighted = arithmetic.Multiply(arithmetic.Square(residual), stored);
        var factor = arithmetic.Multiply(arithmetic.Multiply(arithmetic.Subtract(Domain.Exact(12), weighted), residual),
            Domain.Exact(.0625));
        return q.Select(component => SceneGranny2DomainArithmetic.Store(arithmetic.Multiply(factor,
            negate ? SceneGranny2DomainArithmetic.Negate(component) : component)).Range).ToArray();
    }

    /// <summary>Builds an independent public frame, which must never infer hidden normalization evidence.</summary>
    /// <param name="rotation">Four finalized component ranges.</param>
    /// <param name="precision">Original precision.</param>
    /// <returns>A public frame with rotation dispatch and identity scale.</returns>
    private static SceneGranny2FrameBounds PublicFrame(Bound[] rotation, SceneGranny2Precision precision)
    {
        var lanes = new Bound[16];
        for (var lane = 0; lane < rotation.Length; lane++)
        {
            lanes[3 + lane] = rotation[lane];
        }

        lanes[7] = lanes[11] = lanes[15] = Bound.Exact(1);
        return new SceneGranny2FrameBounds(lanes, SceneGranny2TransformComponents.Rotation, precision);
    }

    /// <summary>Reads the maintained original SSE basis rather than substituting the x87 composite path.</summary>
    /// <param name="frame">The source or independent public frame.</param>
    /// <returns>Nine completed row-major intervals.</returns>
    private static Bound[] CopyBasis(SceneGranny2FrameBounds frame)
    {
        var result = new Bound[9];
        SceneGranny2TransformBounds.CopySseRotationBounds(frame, result, TestContext.Current.CancellationToken);
        return result;
    }

    /// <summary>Executes the actual native finalizer and SSE world branch for one raw source quaternion.</summary>
    /// <param name="raw">One stored source tuple.</param>
    /// <param name="precision">The source arithmetic policy.</param>
    /// <param name="negate">The fixed contribution sign.</param>
    /// <param name="components">The final component image.</param>
    /// <param name="basis">The independent correlated SSE basis image.</param>
    private static void AssertNativeSample(Quaternion raw, SceneGranny2Precision precision, bool negate,
        IReadOnlyList<Bound> components, Bound[] basis)
    {
        var token = TestContext.Current.CancellationToken;
        var finalized = SceneGranny2PoseMath.NormalizeAccumulatedRotation(negate ? -raw : raw, precision, token);
        AssertRotation(finalized, components);
        var transform = new SceneGrannySrt(Vector3.Zero, finalized, Matrix4x4.Identity);
        var world = SceneGranny2TransformMath.ComposeWorld(transform, Matrix4x4.Identity,
            SceneGranny2TransformComponents.Rotation, precision, token);
        float[] values =
        [
            world.M11, world.M12, world.M13, world.M21, world.M22, world.M23,
            world.M31, world.M32, world.M33
        ];
        for (var lane = 0; lane < values.Length; lane++)
        {
            Assert.InRange(values[lane], basis[lane].Low, basis[lane].High);
        }
    }

    /// <summary>Checks all four native stored quaternion values against their retained component image.</summary>
    /// <param name="actual">The native finalized quaternion.</param>
    /// <param name="bounds">The component bounds.</param>
    private static void AssertRotation(Quaternion actual, IReadOnlyList<Bound> bounds)
    {
        float[] values = [actual.X, actual.Y, actual.Z, actual.W];
        for (var lane = 0; lane < values.Length; lane++)
        {
            Assert.InRange(values[lane], bounds[lane].Low, bounds[lane].High);
        }
    }

    /// <summary>Checks all sixteen independently executed source matrix components.</summary>
    /// <param name="actual">The actual native matrix.</param>
    /// <param name="bounds">Its complete envelope.</param>
    private static void AssertMatrix(Matrix4x4 actual, SceneAffineMatrixEnvelope bounds)
    {
        var point = SceneAffineMatrixEnvelope.FromMatrix(actual);
        for (var lane = 0; lane < point.Components.Count; lane++)
        {
            Assert.InRange(point.Components[lane].Low, bounds.Components[lane].Low, bounds.Components[lane].High);
        }
    }

    /// <summary>Enumerates a complete small component domain without sharing the production tuple enumerator.</summary>
    /// <param name="range">Exactly stored finite endpoints.</param>
    /// <returns>Every included Float32 value.</returns>
    private static List<float> StoredValues(Bound range)
    {
        var result = new List<float>();
        for (var value = (float)range.Low; value <= range.High; value = MathF.BitIncrement(value))
        {
            result.Add(value);
            Assert.True(result.Count <= 33);
        }

        return result;
    }

    /// <summary>Uses distinct sentinels to detect partial basis publication.</summary>
    /// <returns>Nine caller-owned output lanes.</returns>
    private static Bound[] SentinelBasis()
    {
        return Enumerable.Range(0, 9).Select(index => Bound.Exact(123 + index)).ToArray();
    }

    /// <summary>Maps one stable source contribution sign to its existing evidence slot.</summary>
    /// <param name="negate">Whether the entire quaternion is negated.</param>
    /// <returns>The original sign flag.</returns>
    private static int Sign(bool negate)
    {
        return negate ? SceneGranny2FrameBounds.NegateRotationSign : SceneGranny2FrameBounds.KeepRotationSign;
    }

    /// <summary>Measures a completed finite interval without inventing a tolerance.</summary>
    /// <param name="value">The source image.</param>
    /// <returns>Its width.</returns>
    private static double Width(Bound value)
    {
        return value.High - value.Low;
    }

    /// <summary>Checks exact retained endpoint bits, including signed zero and late atomic fallback.</summary>
    /// <param name="expected">The retained evidence.</param>
    /// <param name="actual">The observed evidence.</param>
    private static void AssertIntervals(IReadOnlyList<Bound> expected, IReadOnlyList<Bound> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var lane = 0; lane < expected.Count; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Low),
                BitConverter.DoubleToInt64Bits(actual[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].High),
                BitConverter.DoubleToInt64Bits(actual[lane].High));
        }
    }
}
