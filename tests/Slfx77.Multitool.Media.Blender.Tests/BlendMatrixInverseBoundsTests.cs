// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises stored inverse rounding, nonaffine output, singular policies and genuine matrix domains.</summary>
public sealed class BlendMatrixInverseBoundsTests
{
    /// <summary>Normal diagonal fixtures enclose independently executed division and hardware reciprocal-refinement paths.</summary>
    /// <param name="x">First diagonal.</param>
    /// <param name="y">Second diagonal.</param>
    /// <param name="z">Third diagonal.</param>
    /// <param name="w">Fourth diagonal, deliberately including nonaffine inputs.</param>
    [Theory]
    [InlineData(1f, 1f, 1f, 1f)]
    [InlineData(3f, 5f, 7f, 1f)]
    [InlineData(-2f, 4f, .5f, 2f)]
    public void StoredDiagonalInverseContainsBothPinnedReciprocalSchedules(float x, float y, float z, float w)
    {
        var matrix = new Matrix4x4(x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, w);
        var source = BlendMatrixEnvelope.FromMatrix(matrix);
        var result = BlendMatrixInverseBounds.Enclose(source, TestContext.Current.CancellationToken);

        Contains(result, NativeDiagonal(x, y, z, w, false));
        Contains(result, NativeDiagonal(x, y, z, w, true));
        Assert.True(result.Components[15].Low < 1d / w);
        Assert.True(result.Components[15].High > 1d / w);
        Assert.Equal(w, source.Components[15].Low);
    }

    /// <summary>Ordered off-diagonal blocks preserve inverse translation, shear and a nonunit homogeneous lane.</summary>
    [Fact]
    public void NoncommutingBlocksAndNonaffineBorderAreRetained()
    {
        var matrix = new Matrix4x4(2, 3, 0, 0, 0, 4, 5, 0, 0, 0, 8, 0, 7, 11, 13, 2);
        var result = BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromMatrix(matrix),
            TestContext.Current.CancellationToken);
        var expected = new Matrix4x4(.5f, -.375f, .234375f, 0, 0, .25f, -.15625f, 0,
            0, 0, .125f, 0, -1.75f, -.0625f, -.7734375f, .5f);

        Contains(result, expected);
        Assert.InRange(result.Components[12].High - result.Components[12].Low, 0, .00001);
        Assert.True(result.Components[15].High < .51);

        var projective = new Matrix4x4(2, 0, 0, 1, 0, 4, 0, 0, 0, 0, 8, 0, 1, 0, 0, 2);
        var projectiveResult = BlendMatrixInverseBounds.Enclose(BlendMatrixEnvelope.FromMatrix(projective),
            TestContext.Current.CancellationToken);
        Contains(projectiveResult, new Matrix4x4(2f / 3, 0, 0, -1f / 3, 0, .25f, 0, 0,
            0, 0, .125f, 0, -1f / 3, 0, 0, 2f / 3));
        Assert.True(projectiveResult.Components[3].High < -.3);
    }

    /// <summary>A true varying stored scale/translation domain encloses independent inverse samples throughout its interior.</summary>
    [Fact]
    public void VaryingMatrixDomainsContainInteriorInverseSamples()
    {
        var matrix = Matrix4x4.CreateScale(2, 4, 8) * Matrix4x4.CreateTranslation(10, -20, 30);
        var lanes = BlendMatrixEnvelope.FromMatrix(matrix).Components.ToArray();
        lanes[0] = B.FromBounds(1.99f, 2.01f);
        lanes[12] = B.FromBounds(9.99f, 10.01f);
        var result =
            BlendMatrixInverseBounds.Enclose(new BlendMatrixEnvelope(lanes), TestContext.Current.CancellationToken);

        for (var sample = 0; sample <= 32; sample++)
        {
            var x = 1.99f + sample / 32f * (2.01f - 1.99f);
            var translation = 9.99f + sample / 32f * (10.01f - 9.99f);
            var expected = new Matrix4x4(1 / x, 0, 0, 0, 0, .25f, 0, 0, 0, 0, .125f, 0,
                -translation / x, 5, -3.75f, 1);
            Contains(result, expected);
        }

        Assert.True(result.Components[0].High - result.Components[0].Low > .001);
    }

    /// <summary>Direct zero, object diagonal retry and object identity fallback remain three distinct native outcomes.</summary>
    [Fact]
    public void SingularFallbacksRetainTheActualNativeMatrices()
    {
        var token = TestContext.Current.CancellationToken;
        var collapsed = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(0, 1, 1));
        var direct = BlendMatrixInverseBounds.Enclose(collapsed, token);
        var safe = BlendMatrixInverseBounds.EncloseObjectWorld(collapsed, token);
        var twiceSingular = BlendMatrixInverseBounds.EncloseObjectWorld(BlendMatrixEnvelope.FromMatrix(default), token);

        Exact(direct, default);
        Contains(safe, NativeDiagonal(1e-8f, 1, 1, 1, false));
        Contains(safe, NativeDiagonal(1e-8f, 1, 1, 1, true));
        Assert.True(safe.Components[0].Low > 99_000_000);
        Exact(twiceSingular, Matrix4x4.Identity);
    }

    /// <summary>Ambiguous predicates, subnormal reciprocal domains and pre-cancellation cannot invent an inverse or fallback.</summary>
    [Fact]
    public void UnsupportedCompleteDomainsRefuseWithoutChangingInput()
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        lanes[0] = B.FromBounds(-.125f, .125f);
        var crossing = new BlendMatrixEnvelope(lanes);
        var tiny = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.Epsilon, 1, 1));

        Assert.Throws<NotSupportedException>(() => BlendMatrixInverseBounds.Enclose(crossing, token));
        Assert.Throws<NotSupportedException>(() => BlendMatrixInverseBounds.EncloseObjectWorld(crossing, token));
        Assert.Throws<NotSupportedException>(() => BlendMatrixInverseBounds.Enclose(tiny, token));
        Assert.Throws<OperationCanceledException>(() =>
            BlendMatrixInverseBounds.Enclose(crossing, new CancellationToken(true)));
        Assert.Throws<OperationCanceledException>(() =>
            BlendMatrixInverseBounds.EncloseObjectWorld(crossing, new CancellationToken(true)));
        Assert.Equal(-.125, crossing.Components[0].Low);
        Assert.Equal(.125, crossing.Components[0].High);
    }

    /// <summary>The full matrix owner copies all sixteen finite lanes and preserves original signed-zero storage.</summary>
    [Fact]
    public void MatrixOwnerRetainsNonaffineAndSignedZeroLanesWithBoundedValidation()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M14 = -.25f;
        matrix.M24 = BitConverter.Int32BitsToSingle(int.MinValue);
        matrix.M44 = 2;
        var lanes = BlendMatrixEnvelope.FromMatrix(matrix).Components.ToArray();
        var owned = new BlendMatrixEnvelope(lanes);
        lanes[3] = B.Exact(99);
        Assert.Equal(-.25, owned.Components[3].Low);
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(owned.Components[7].Low));
        Assert.Equal(2, owned.Components[15].Low);
        var invalid = owned.Components.ToArray();
        invalid[0] = B.Exact(double.NaN);
        Assert.Throws<ArgumentException>(() => new BlendMatrixEnvelope(invalid));
        invalid[0] = B.Exact((double)float.MaxValue * 2);
        Assert.Throws<ArgumentException>(() => new BlendMatrixEnvelope(invalid));
        Assert.Throws<ArgumentException>(() => new BlendMatrixEnvelope(new B[15]));
        var affine = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Exact(BlendMatrixEnvelope.FromAffine(affine), Matrix4x4.Identity);
    }

    /// <summary>Division reproduces every lane of inverses measured in the official Windows x64 Blender 5.1.1.</summary>
    /// <param name="world">An object world matrix as Float32 bits in Blender memory order.</param>
    /// <param name="measured">Blender's parent inverse of that matrix (EIG_invert_m4_m4), in the same order.</param>
    /// <remarks>
    ///     Rows come from the October 3, 2026 qualification receipt. They include rotated scales whose Euler
    ///     residue leaves tiny nonzero lanes, and each discriminates packet division from RCPPS refinement.
    /// </remarks>
    [Theory]
    [InlineData(new[]
    {
        0xBEBB928Au, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0xBE62ACD3u, 0x00000000u, 0x00000000u,
        0x00000000u, 0x00000000u, 0x406B5520u, 0x00000000u, 0x42BD96E6u, 0xC3932B2Eu, 0x434A77C1u, 0x3F800000u
    }, new[]
    {
        0xC02EB1F8u, 0x80000000u, 0x80000000u, 0x80000000u, 0x80000000u, 0xC0908F31u, 0x80000000u, 0x00000000u,
        0x00000000u, 0x00000000u, 0x3E8B3DC5u, 0x80000000u, 0x4381605Eu, 0xC4A63536u, 0xC25C3FC0u, 0x3F800000u
    })]
    [InlineData(new[]
    {
        0xA23DCD17u, 0x3C3DCD17u, 0x00000000u, 0x00000000u, 0x00000000u, 0xA621CAF2u, 0x4021CAF2u, 0x00000000u,
        0x3CD37217u, 0x00000000u, 0xA2D37217u, 0x00000000u, 0xC2800B05u, 0x4388383Eu, 0xC322AD84u, 0x3F800000u
    }, new[]
    {
        0x0EACA4D4u, 0x24CA87DCu, 0x421AF8A5u, 0x80000000u, 0x42ACA4D4u, 0x0ACA87DCu, 0x281AF8A5u, 0x00000000u,
        0x28ACA4D4u, 0x3ECA87DCu, 0x0E1AF8A5u, 0x80000000u, 0xC6B7BAFEu, 0x4280B340u, 0x451B05FCu, 0x3F800000u
    })]
    [InlineData(new[]
    {
        0x24BE6D7Eu, 0x00000000u, 0x3EBE6D7Eu, 0x00000000u, 0xBDF4B113u, 0xA3F4B113u, 0x00000000u, 0x00000000u,
        0x00000000u, 0x41EE213Du, 0xA7EE213Du, 0x00000000u, 0xC301B349u, 0xC3487DF7u, 0x4340281Eu, 0x3F800000u
    }, new[]
    {
        0x8C2C1369u, 0xC105EA5Cu, 0xA3099B09u, 0x00000000u, 0x262C1369u, 0x0D05EA5Cu, 0x3D099B09u, 0x80000000u,
        0x402C1369u, 0x2705EA5Cu, 0x09099B09u, 0x80000000u, 0xC4012986u, 0xC487B1C3u, 0x40D789A9u, 0x3F800000u
    })]
    [InlineData(new[]
    {
        0xA6B0EF2Eu, 0xC0B0EF2Eu, 0x00000000u, 0x00000000u, 0x00000000u, 0x275A28ADu, 0x415A28ADu, 0x00000000u,
        0xBCB68325u, 0x80000000u, 0x22B68325u, 0x00000000u, 0xC2C20860u, 0x42A02FF9u, 0xC30888FBu, 0x3F800000u
    }, new[]
    {
        0x0A3932DEu, 0x239633D4u, 0xC23389E2u, 0x80000000u, 0xBE3932DEu, 0x899633D4u, 0x283389E2u, 0x80000000u,
        0x243932DEu, 0x3D9633D4u, 0x8E3389E2u, 0x80000000u, 0x4167C4FEu, 0x412037D0u, 0xC588145Du, 0x3F800000u
    })]
    public void DivisionReproducesMeasuredBlenderInverses(uint[] world, uint[] measured)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new BlendMatrixEnvelope(world.Select(static bits => B.Exact(BitConverter.UInt32BitsToSingle(bits)))
            .ToArray());
        var division = BlendMatrixInverseBounds.Enclose(source, BlendInverseReciprocalSchedule.Division, token);
        var admitted = BlendMatrixInverseBounds.Enclose(source, token);
        var widerAdmitted = false;
        for (var lane = 0; lane < 16; lane++)
        {
            double expected = BitConverter.UInt32BitsToSingle(measured[lane]);
            Assert.Equal(expected, division.Components[lane].Low);
            Assert.Equal(expected, division.Components[lane].High);
            Assert.InRange(expected, admitted.Components[lane].Low, admitted.Components[lane].High);
            widerAdmitted |= admitted.Components[lane].High > admitted.Components[lane].Low;
        }

        Assert.True(widerAdmitted);
    }

    /// <summary>Division keeps the exact identity inverse, excluding the refined reciprocal that the admitted hull covers.</summary>
    /// <remarks>RCPPS(1) refined by one fused Newton step is 0x3F7FFFFF on the measuring CPU; Blender returned exactly 1.</remarks>
    [Fact]
    public void DivisionExcludesTheRefinedIdentityReciprocal()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var division = BlendMatrixInverseBounds.Enclose(identity, BlendInverseReciprocalSchedule.Division, token);
        var admitted = BlendMatrixInverseBounds.Enclose(identity, token);
        var refined = (double)BitConverter.UInt32BitsToSingle(0x3F7FFFFF);

        Exact(division, Matrix4x4.Identity);
        Assert.InRange(refined, admitted.Components[0].Low, admitted.Components[0].High);
        Assert.True(refined < division.Components[0].Low);
        var world = BlendMatrixInverseBounds.EncloseObjectWorld(identity, BlendInverseReciprocalSchedule.Division,
            out var witness, token);
        Exact(world, Matrix4x4.Identity);
        Span<float> reciprocals = stackalloc float[4];
        Assert.True(Assert.IsType<BlendMatrixInverseWitness>(witness)
            .TryGetReciprocals(reciprocals, out var count, token));
        Assert.Equal(1, count);
        Assert.Equal(1f, reciprocals[0]);
        var singular = BlendMatrixEnvelope.FromMatrix(new Matrix4x4(0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        var retried =
            BlendMatrixInverseBounds.EncloseObjectWorld(singular, BlendInverseReciprocalSchedule.Division, token);
        var admittedRetry = BlendMatrixInverseBounds.EncloseObjectWorld(singular, token);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(retried.Components[lane].Low, admittedRetry.Components[lane].Low,
                admittedRetry.Components[lane].High);
            Assert.InRange(retried.Components[lane].High, admittedRetry.Components[lane].Low,
                admittedRetry.Components[lane].High);
        }

        Contains(retried, NativeDiagonal(1e-8f, 1, 1, 1, false));
    }

    /// <summary>Independently evaluates the diagonal packet numerator products and actual reciprocal instruction path.</summary>
    private static Matrix4x4 NativeDiagonal(float x, float y, float z, float w, bool refined)
    {
        var first = x * y;
        var second = z * w;
        var determinant = first * second;
        var reciprocal = 1f / determinant;
        if (refined)
        {
            Assert.True(Sse.IsSupported);
            var seed = Sse.Reciprocal(Vector128.Create(determinant)).GetElement(0);
            var residual = MathF.FusedMultiplyAdd(-determinant, seed, 1);
            reciprocal = MathF.FusedMultiplyAdd(seed, residual, seed);
        }

        return new Matrix4x4(y * second * reciprocal, 0, 0, 0,
            0, x * second * reciprocal, 0, 0,
            0, 0, w * first * reciprocal, 0,
            0, 0, 0, z * first * reciprocal);
    }

    /// <summary>Checks every expected native matrix lane against its independent destination enclosure.</summary>
    private static void Contains(BlendMatrixEnvelope actual, Matrix4x4 expected)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var lane = actual.Components[row * 4 + column];
            Assert.InRange(expected[row, column], lane.Low, lane.High);
        }
    }

    /// <summary>Checks an exact native fallback without allowing a different border or a silent perturbation.</summary>
    private static void Exact(BlendMatrixEnvelope actual, Matrix4x4 expected)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var lane = actual.Components[row * 4 + column];
            Assert.Equal(expected[row, column], lane.Low);
            Assert.Equal(expected[row, column], lane.High);
        }
    }
}
