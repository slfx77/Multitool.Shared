// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks inward restriction only at completed native Float32 component and SSE basis stores.</summary>
public sealed class SceneGranny2StoredImageContractionTests
{
    /// <summary>
    ///     Public world composition uses only stored values inside optional nonstored endpoints, including a singleton
    ///     image.
    /// </summary>
    /// <param name="extraValues">The additional adjacent stored values retained in the first basis lane.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ComposeWorldRestrictsOptionalBasisToContainedStoredValues(int extraValues)
    {
        var token = TestContext.Current.CancellationToken;
        var frame = WideFrame();
        var actual = CenterWorld();
        var basis = Basis(actual);
        var image = basis.Select(value => InteriorAroundStored(value, value)).ToArray();
        var last = basis[0];
        for (var index = 0; index < extraValues; index++)
        {
            last = MathF.BitIncrement(last);
        }

        image[0] = InteriorAroundStored(basis[0], last);
        Assert.NotEqual(image[0].Low, (float)image[0].Low);
        Assert.NotEqual(image[0].High, (float)image[0].High);

        var world = SceneGranny2TransformBounds.ComposeWorld(Tag(frame, image),
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);

        var indices = new[] { 0, 1, 2, 4, 5, 6, 8, 9, 10 };
        for (var lane = 0; lane < indices.Length; lane++)
        {
            var output = world.Components[indices[lane]];
            Assert.Equal(basis[lane], output.Low);
            Assert.Equal(lane == 0 ? last : basis[lane], output.High);
            AssertStoredEndpoints(output);
        }

        AssertMatrixContained(actual, world);
    }

    /// <summary>A continuously overlapping ninth lane with no stored value retains all original world bounds atomically.</summary>
    [Fact]
    public void LateEmptyStoredBasisLaneRetainsWholeOriginalWorld()
    {
        var token = TestContext.Current.CancellationToken;
        var frame = WideFrame();
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var original = SceneGranny2TransformBounds.ComposeWorld(frame, identity, token);
        var image = Basis(CenterWorld()).Select(value => InteriorAroundStored(value, value)).ToArray();
        image[8] = EmptyBetweenStored(.98f);
        // The old continuous intersection is nonempty; only the mandatory stored-value premise rejects it.
        Assert.InRange(image[8].Low, original.Components[10].Low, original.Components[10].High);
        Assert.InRange(image[8].High, original.Components[10].Low, original.Components[10].High);

        var result = SceneGranny2TransformBounds.ComposeWorld(Tag(frame, image), identity, token);

        AssertIntervals(original.Components, result.Components);
    }

    /// <summary>
    ///     Final quaternion intervals have stored endpoints, preserve exact zero signs and contain independent native
    ///     samples.
    /// </summary>
    /// <param name="precision">The original native finalization precision.</param>
    /// <param name="negate">The fixed contribution sign.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, false)]
    [InlineData(SceneGranny2Precision.Pc53, false)]
    [InlineData(SceneGranny2Precision.Pc24, true)]
    [InlineData(SceneGranny2Precision.Pc53, true)]
    public void FinalizedComponentsRetainStoredEndpointsNativeValuesAndSignedZero(SceneGranny2Precision precision,
        bool negate)
    {
        var token = TestContext.Current.CancellationToken;
        var raw = RootBox();
        var retainedRaw = raw.ToArray();
        var center = new Quaternion(-0f, 0, -.6787619f, .7343584f);
        var expectedZero =
            SceneGranny2PoseMath.NormalizeAccumulatedRotation(negate ? -center : center, precision, token);
        Bound[] result =
        [
            Bound.Exact(expectedZero.X), Bound.Exact(expectedZero.Y),
            Bound.FromBounds(-2, 2), Bound.FromBounds(-2, 2)
        ];

        SceneGranny2NormalizedComponentImages.TryContract(raw, precision,
            negate ? SceneGranny2FrameBounds.NegateRotationSign : SceneGranny2FrameBounds.KeepRotationSign,
            result, token);

        foreach (var lane in result)
        {
            AssertStoredEndpoints(lane);
        }

        AssertZeroBits(expectedZero.X, result[0]);
        AssertZeroBits(expectedZero.Y, result[1]);
        Assert.True(result[2].Low < result[2].High || result[3].Low < result[3].High);
        foreach (var z in ThreeValues(raw[2]))
        foreach (var w in ThreeValues(raw[3]))
        {
            var quaternion = new Quaternion(-0f, 0, z, w);
            var actual =
                SceneGranny2PoseMath.NormalizeAccumulatedRotation(negate ? -quaternion : quaternion, precision, token);
            float[] values = [actual.X, actual.Y, actual.Z, actual.W];
            for (var lane = 0; lane < values.Length; lane++)
            {
                Assert.InRange(values[lane], result[lane].Low, result[lane].High);
            }
        }

        AssertIntervals(retainedRaw, raw);
    }

    /// <summary>
    ///     A late finalized component intersection with no Float32 value cannot publish earlier component or basis
    ///     updates.
    /// </summary>
    [Fact]
    public void LateEmptyStoredComponentLaneRetainsBothOutputs()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = RootBox();
        var completed = BroadComponents();
        SceneGranny2NormalizedComponentImages.TryContract(raw, SceneGranny2Precision.Pc24,
            SceneGranny2FrameBounds.KeepRotationSign, completed, token);
        AssertStoredEndpoints(completed[3]);
        var first = (float)completed[3].Low;
        var next = MathF.BitIncrement(first);
        Assert.True(next <= completed[3].High, "The fixture must contain adjacent stored component values.");
        var result = BroadComponents();
        result[3] = EmptyBetweenStored(first);
        var basis = Enumerable.Range(0, 9).Select(index => Bound.Exact(123 + index)).ToArray();
        var retainedComponents = result.ToArray();
        var retainedBasis = basis.ToArray();

        Assert.False(SceneGranny2NormalizedComponentImages.TryContractWithSseRotation(raw,
            SceneGranny2Precision.Pc24, SceneGranny2FrameBounds.KeepRotationSign, result, basis, token));

        AssertIntervals(retainedComponents, result);
        AssertIntervals(retainedBasis, basis);
    }

    /// <summary>Provides an independent public frame whose original basis spans the deliberately narrow optional evidence.</summary>
    /// <returns>Rotation-only native dispatch with identity scale and a finite component box.</returns>
    private static SceneGranny2FrameBounds WideFrame()
    {
        var lanes = new Bound[16];
        lanes[3] = lanes[4] = Bound.FromBounds(-.125f, .125f);
        lanes[5] = lanes[6] = Bound.FromBounds(.49f, .51f);
        lanes[7] = lanes[11] = lanes[15] = Bound.Exact(1);
        return new SceneGranny2FrameBounds(lanes, SceneGranny2TransformComponents.Rotation, SceneGranny2Precision.Pc24);
    }

    /// <summary>Attaches test-owned optional evidence without changing any original public component or dispatch field.</summary>
    /// <param name="frame">The unchanged public frame.</param>
    /// <param name="image">Nine independent completed-basis intervals.</param>
    /// <returns>The immutable internally tagged frame.</returns>
    private static SceneGranny2FrameBounds Tag(SceneGranny2FrameBounds frame, Bound[] image)
    {
        return new SceneGranny2FrameBounds(frame.Lanes, frame.Components, frame.Precision,
            SceneGranny2FrameBounds.KeepRotationSign, [], image);
    }

    /// <summary>Executes the actual SSE world branch for the center tuple retained by the public frame fixture.</summary>
    /// <returns>The native stored matrix, including its raw quaternion amplitude.</returns>
    private static Matrix4x4 CenterWorld()
    {
        return SceneGranny2TransformMath.ComposeWorld(
            new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, .5f, .5f), Matrix4x4.Identity), Matrix4x4.Identity,
            SceneGranny2TransformComponents.Rotation, SceneGranny2Precision.Pc24,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Reads nine actual row-major basis values without recreating the quaternion arithmetic.</summary>
    /// <param name="matrix">An actual native matrix.</param>
    /// <returns>The nine stored coefficients.</returns>
    private static float[] Basis(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23, matrix.M31, matrix.M32, matrix.M33
        ];
    }

    /// <summary>Chooses nonstored endpoints just inside the adjacent excluded Float32 values.</summary>
    /// <param name="first">The first retained stored value.</param>
    /// <param name="last">The final retained stored value.</param>
    /// <returns>A continuous interval whose inward stored restriction is exactly the supplied endpoints.</returns>
    private static Bound InteriorAroundStored(float first, float last)
    {
        return Bound.FromBounds(
            Math.BitIncrement(MathF.BitDecrement(first)), Math.BitDecrement(MathF.BitIncrement(last)));
    }

    /// <summary>Constructs a nonempty real interval lying strictly between two adjacent stored values.</summary>
    /// <param name="first">The excluded lower Float32 neighbor.</param>
    /// <returns>An empty Float32 lattice intersection.</returns>
    private static Bound EmptyBetweenStored(float first)
    {
        return Bound.FromBounds(
            Math.BitIncrement(first), Math.BitDecrement(MathF.BitIncrement(first)));
    }

    /// <summary>Provides nine small actual tuples and exact opposite signed-zero input lanes.</summary>
    /// <returns>A complete three-by-three raw norm box around the observed root shape.</returns>
    private static Bound[] RootBox()
    {
        return
        [
            Bound.Exact(-0d), Bound.Exact(0),
            Bound.FromBounds(MathF.BitDecrement(-.6787619f), MathF.BitIncrement(-.6787619f)),
            Bound.FromBounds(MathF.BitDecrement(.7343584f), MathF.BitIncrement(.7343584f))
        ];
    }

    /// <summary>Lists the three exact stored values in one fixture component interval.</summary>
    /// <param name="range">One adjacent three-value source range.</param>
    /// <returns>All contained values.</returns>
    private static float[] ThreeValues(Bound range)
    {
        return [(float)range.Low, MathF.BitIncrement((float)range.Low), (float)range.High];
    }

    /// <summary>Supplies conservative prior normalized-component images without any storage-grid premise.</summary>
    /// <returns>Four independent caller-owned ranges.</returns>
    private static Bound[] BroadComponents()
    {
        return Enumerable.Repeat(Bound.FromBounds(-2, 2), 4).ToArray();
    }

    /// <summary>Requires both finite endpoints to be exact Float32 values instead of outward rounded real bounds.</summary>
    /// <param name="range">A completed stored output range.</param>
    private static void AssertStoredEndpoints(Bound range)
    {
        Assert.True(float.IsFinite((float)range.Low) && float.IsFinite((float)range.High));
        Assert.Equal(range.Low, (float)range.Low);
        Assert.Equal(range.High, (float)range.High);
    }

    /// <summary>Checks that a retained exact signed-zero lane is not canonicalized during inward restriction.</summary>
    /// <param name="expected">The actual source zero.</param>
    /// <param name="range">Its unchanged exact output image.</param>
    private static void AssertZeroBits(float expected, Bound range)
    {
        Assert.Equal(0f, expected);
        var bits = BitConverter.DoubleToInt64Bits(expected);
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(range.Low));
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(range.High));
    }

    /// <summary>Checks all sixteen actual native matrix values against the public composition result.</summary>
    /// <param name="actual">An independently executed source matrix.</param>
    /// <param name="bounds">The result under test.</param>
    private static void AssertMatrixContained(Matrix4x4 actual, SceneAffineMatrixEnvelope bounds)
    {
        var point = SceneAffineMatrixEnvelope.FromMatrix(actual);
        for (var lane = 0; lane < point.Components.Count; lane++)
        {
            Assert.InRange(point.Components[lane].Low, bounds.Components[lane].Low, bounds.Components[lane].High);
        }
    }

    /// <summary>Checks whole-image atomic fallback using exact endpoint encodings.</summary>
    /// <param name="expected">The complete retained image.</param>
    /// <param name="actual">The observed output.</param>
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
