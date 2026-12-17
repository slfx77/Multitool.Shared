// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks ordered factor projection against independent stored matrix executions and atomic fallback.</summary>
public sealed class SceneTrsFactorPointEvidenceTests
{
    private static readonly Matrix4x4 Projection = Matrix4x4.Identity with { M32 = 1 };
    private static readonly Vector3 FirstTranslation = new(1, -2, .25f);
    private static readonly Vector3 SecondTranslation = new(.25f, -.5f, .75f);
    private static readonly Vector3 FirstScale = new(-2, .75f, 1.25f);
    private static readonly Vector3 SecondScale = new(.5f, -1.5f, 2);

    /// <summary>Each quaternion position can retain cancellation through the other factor, including both translations.</summary>
    /// <param name="varyFirst">Whether the first or second factor carries the varying quaternion.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContractsEitherFactorBeforeIndependentMatrixBoxing(bool varyFirst)
    {
        var token = TestContext.Current.CancellationToken;
        var varying = QuaternionBox(64);
        var held = Exact(Quaternion.Identity);
        var firstQ = varyFirst ? varying : held;
        var secondQ = varyFirst ? held : varying;
        var firstT = varyFirst ? FirstTranslation : SecondTranslation;
        var secondT = varyFirst ? SecondTranslation : FirstTranslation;
        var point = varyFirst ? Vector3.UnitX : Vector3.UnitX - firstT;
        var first = Local(firstQ, firstT, Vector3.One);
        var second = Local(secondQ, secondT, Vector3.One);
        var evidence =
            Assert.IsType<SceneTrsFactorPointEvidence>(SceneTrsFactorPointEvidence.TryCreate([first, second]));
        var input = Exact(point);
        var columns = Columns(Projection);
        var before = Baseline(first, second, input, Projection);
        var after = before.ToArray();

        Assert.True(evidence.TryContractProjected(input, columns, after, token));

        Assert.True(after[1].High - after[1].Low < .75 * (before[1].High - before[1].Low),
            $"Two-factor Y width {after[1].High - after[1].Low:R}; original {before[1].High - before[1].Low:R}.");
        foreach (var w in Endpoints(varying[3]))
        {
            var q = new Quaternion(.5f, .5f, .5f, w);
            var firstMatrix = Stored(varyFirst ? q : Quaternion.Identity, firstT, Vector3.One);
            var secondMatrix = Stored(varyFirst ? Quaternion.Identity : q, secondT, Vector3.One);
            AssertContains(after,
                Apply(Apply(Apply([point.X, point.Y, point.Z], firstMatrix), secondMatrix), Projection));
        }
    }

    /// <summary>
    ///     Independent factor, point and parent choices remain enclosed with nonuniform negative scales and ordered
    ///     translation.
    /// </summary>
    [Fact]
    public void ContainsIndependentFactorPointAndProjectionChoices()
    {
        var token = TestContext.Current.CancellationToken;
        var firstQ = QuaternionBox(16);
        var secondQ = QuaternionBox(8);
        var first = Local(firstQ, FirstTranslation, FirstScale);
        var second = Local(secondQ, SecondTranslation, SecondScale);
        SceneAffineMatrixEnvelope[] factors = [first, second];
        var evidence = Assert.IsType<SceneTrsFactorPointEvidence>(SceneTrsFactorPointEvidence.TryCreate(factors));
        Bound[] point = [Bound.FromBounds(-.3125, -.1875), Bound.Exact(1), Bound.Exact(2)];
        var projection = Columns(Projection);
        projection[3] = Bound.FromBounds(.25 - 1d / 256, .25 + 1d / 256);
        Bound[] result = [Bound.FromBounds(-1000, 1000), Bound.FromBounds(-1000, 1000), Bound.FromBounds(-1000, 1000)];
        // The query borrows immutable envelopes, not the caller's replaceable factor list.
        factors[0] = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

        Assert.True(evidence.TryContractProjected(point, projection, result, token));

        var positions = Endpoints(point[0]);
        var shears = Endpoints(projection[3]);
        foreach (var firstW in Endpoints(firstQ[3]))
        foreach (var secondW in Endpoints(secondQ[3]))
        {
            for (var sample = 0; sample < 4; sample++)
            {
                var x = positions[sample >> 1];
                var shear = shears[sample & 1];
                var actual = Apply(Apply(
                        Apply([x, 1, 2], Stored(new Quaternion(.5f, .5f, .5f, firstW), FirstTranslation, FirstScale)),
                        Stored(new Quaternion(.5f, .5f, .5f, secondW), SecondTranslation, SecondScale)),
                    Projection with { M21 = shear });
                AssertContains(result, actual);
            }
        }
    }

    /// <summary>Unsupported chains and failed/canceled queries retain the original completed image.</summary>
    [Fact]
    public void MissingEvidenceAndFailedQueriesRetainFallback()
    {
        var token = TestContext.Current.CancellationToken;
        var enriched = Local(Exact(Quaternion.Identity), FirstTranslation, Vector3.One);
        var plain = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        Assert.Null(SceneTrsFactorPointEvidence.TryCreate([]));
        Assert.Null(SceneTrsFactorPointEvidence.TryCreate([enriched]));
        Assert.Null(SceneTrsFactorPointEvidence.TryCreate([enriched, enriched, enriched]));
        Assert.Null(SceneTrsFactorPointEvidence.TryCreate([plain, enriched]));
        Assert.Null(SceneTrsFactorPointEvidence.TryCreate([enriched, plain]));
        var evidence =
            Assert.IsType<SceneTrsFactorPointEvidence>(SceneTrsFactorPointEvidence.TryCreate([enriched, enriched]));
        var point = Exact(Vector3.UnitX);
        var projection = Columns(Projection);
        Bound[] result = [Bound.FromBounds(-100, 100), Bound.FromBounds(-100, 100), Bound.Exact(1000)];
        var before = result.ToArray();
        Assert.False(evidence.TryContractProjected(point, projection, result, token));
        Assert.Equal(before, result);
        projection[0] = Bound.Exact(double.PositiveInfinity);
        Assert.False(evidence.TryContractProjected(point, projection, result, token));
        Assert.Equal(before, result);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            evidence.TryContractProjected(point, projection, result, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal(before, result);
    }

    /// <summary>Builds one admitted immutable factor and attaches its actual stored operands.</summary>
    private static SceneAffineMatrixEnvelope Local(Bound[] q, Vector3 translation, Vector3 scale)
    {
        var t = Exact(translation);
        var s = Exact(scale);
        Assert.True(SceneTrsLocalImages.TryEnclose(q, t, s, out var matrix));
        return SceneTrsLocalImages.WithPointEvidence(new SceneAffineMatrixEnvelope(matrix), q, t, s);
    }

    /// <summary>Evaluates the original folded coefficient baseline, without optional factor evidence.</summary>
    private static Bound[] Baseline(SceneAffineMatrixEnvelope first, SceneAffineMatrixEnvelope second,
        Bound[] point, Matrix4x4 projection)
    {
        var folded = SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
            SceneHierarchyArithmetic.Nodes(first), SceneHierarchyArithmetic.Nodes(second)));
        Bound[] input = [point[0], point[1], point[2], Bound.Exact(1)];
        var local = new Bound[4];
        var result = new Bound[4];
        Assert.True(SceneHierarchyPointComparison.TransformPoint(input, folded, local));
        local[3] = Bound.Exact(0);
        Assert.True(SceneHierarchyPointComparison.TransformPoint(local,
            SceneAffineMatrixEnvelope.FromMatrix(projection), result));
        return result[..3];
    }

    /// <summary>Constructs actual stored local matrices using ordinary scale, quaternion and translation operations.</summary>
    private static Matrix4x4 Stored(Quaternion q, Vector3 translation, Vector3 scale)
    {
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(q) *
               Matrix4x4.CreateTranslation(translation);
    }

    /// <summary>Varies one actual stored W lane around an exact half.</summary>
    private static Bound[] QuaternionBox(int steps)
    {
        return
        [
            Bound.Exact(.5), Bound.Exact(.5), Bound.Exact(.5), Bound.FromBounds(
                BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) - steps),
                BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(.5f) + steps))
        ];
    }

    /// <summary>Copies three exact stored vector lanes.</summary>
    private static Bound[] Exact(Vector3 value)
    {
        return [Bound.Exact(value.X), Bound.Exact(value.Y), Bound.Exact(value.Z)];
    }

    /// <summary>Copies four exact stored quaternion lanes.</summary>
    private static Bound[] Exact(Quaternion value)
    {
        return [Bound.Exact(value.X), Bound.Exact(value.Y), Bound.Exact(value.Z), Bound.Exact(value.W)];
    }

    /// <summary>Copies nine parent-linear coefficients, without parent translation.</summary>
    private static Bound[] Columns(Matrix4x4 value)
    {
        return
        [
            Bound.Exact(value.M11), Bound.Exact(value.M12), Bound.Exact(value.M13),
            Bound.Exact(value.M21), Bound.Exact(value.M22), Bound.Exact(value.M23),
            Bound.Exact(value.M31), Bound.Exact(value.M32), Bound.Exact(value.M33)
        ];
    }

    /// <summary>Chooses the independent stored endpoints of the small synthetic domain.</summary>
    private static float[] Endpoints(Bound value)
    {
        return [(float)value.Low, (float)value.High];
    }

    /// <summary>Applies stored coefficients in binary64 without inventing an intermediate Float32 point store.</summary>
    private static double[] Apply(double[] point, Matrix4x4 matrix)
    {
        return
        [
            point[0] * matrix.M11 + point[1] * matrix.M21 + point[2] * matrix.M31 + matrix.M41,
            point[0] * matrix.M12 + point[1] * matrix.M22 + point[2] * matrix.M32 + matrix.M42,
            point[0] * matrix.M13 + point[1] * matrix.M23 + point[2] * matrix.M33 + matrix.M43
        ];
    }

    /// <summary>Requires every independently evaluated scalar to stay in its complete optional image.</summary>
    private static void AssertContains(Bound[] image, double[] actual)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(actual[axis], image[axis].Low, image[axis].High);
        }
    }
}
