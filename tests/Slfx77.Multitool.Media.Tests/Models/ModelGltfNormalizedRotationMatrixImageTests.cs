// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded normalization-to-matrix images against independently executed stored source tuples.</summary>
public sealed class ModelGltfNormalizedRotationMatrixImageTests
{
    /// <summary>Adjacent signed components retain every source matrix, including both representations of zero.</summary>
    /// <param name="reflect">Reflects the nonzero components to exercise both signs of the stored domains.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdjacentSignedTuplesEncloseActualSourceMatrices(bool reflect)
    {
        var sign = reflect ? -1f : 1f;
        float[][] samples =
        [
            Consecutive(sign * .6f, 3),
            Consecutive(sign * -.8f, 3),
            Consecutive(sign * .00769f, 3),
            [-float.Epsilon, -0f, 0f, float.Epsilon]
        ];
        Assert.True(ModelGltfNormalizedRotationMatrixImages.TryEnclose(Bounds(samples), out var images,
            TestContext.Current.CancellationToken));
        Assert.Equal(108, CheckAll(samples, images, Vector3.Zero, Vector3.One));
    }

    /// <summary>Held nonunit inputs undergo source normalization before matrix conversion.</summary>
    /// <param name="amplitude">
    ///     A stored amplitude that differs from a unit quaternion and crosses destination sanitation
    ///     regimes.
    /// </param>
    [Theory]
    [InlineData(.5f)]
    [InlineData(1.005f)]
    [InlineData(1.2f)]
    public void HeldNonunitInputsUseSourceNormalization(float amplitude)
    {
        var raw = new Quaternion(.5f, -.25f, .125f, .75f) * amplitude;
        Assert.True(ModelGltfNormalizedRotationMatrixImages.TryEnclose(Values(raw), out var images,
            TestContext.Current.CancellationToken));
        var actual = SourceMatrix(raw, Vector3.Zero, Vector3.One);
        Check(actual, images);
        var unnormalized = new SceneTrs(Vector3.Zero, raw, Vector3.One).ToMatrix();
        Assert.True(Math.Abs((double)actual.M11 - unnormalized.M11) > .01,
            "The fixture must distinguish source normalization from direct raw matrix construction.");
    }

    /// <summary>Binary64-safe norm extremes and exact zero components retain their actual stored matrices.</summary>
    /// <param name="magnitude">An ordinary, minimum-subnormal, or maximum-finite Float32 magnitude.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(float.Epsilon)]
    [InlineData(float.MaxValue)]
    public void AxesAndExtremeStoredInputsRemainEnclosed(float magnitude)
    {
        ReadOnlySpan<float> signs = [-1, 1];
        foreach (var sign in signs)
        {
            var value = sign * magnitude;
            var axis = new Quaternion(value, -0f, 0f, -0f);
            Assert.True(ModelGltfNormalizedRotationMatrixImages.TryEnclose(Values(axis), out var images,
                TestContext.Current.CancellationToken));
            Check(SourceMatrix(axis, Vector3.Zero, Vector3.One), images);
            var diagonal = new Quaternion(value, -value, value, -value);
            Assert.True(ModelGltfNormalizedRotationMatrixImages.TryEnclose(Values(diagonal), out images,
                TestContext.Current.CancellationToken));
            Check(SourceMatrix(diagonal, Vector3.Zero, Vector3.One), images);
        }
    }

    /// <summary>The complete Cartesian domain at the fixed cap is admitted, with every actual tuple enclosed.</summary>
    [Fact]
    public void Exactly256StoredTuplesAreCompletelyEnclosed()
    {
        float[][] samples =
        [
            Consecutive(.6f, 4), Consecutive(-.8f, 4),
            Consecutive(.00769f, 4), Consecutive(-.125f, 4)
        ];
        Assert.True(ModelGltfNormalizedRotationMatrixImages.TryEnclose(Bounds(samples), out var images,
            TestContext.Current.CancellationToken));
        Assert.Equal(256, CheckAll(samples, images, Vector3.Zero, Vector3.One));
    }

    /// <summary>A Cartesian product beyond the cap, or a broad single lane, cannot publish a sampled prefix.</summary>
    [Fact]
    public void OverCapDomainsReturnNoPartialImage()
    {
        float[][] samples =
        [
            Consecutive(.6f, 5), Consecutive(-.8f, 4),
            Consecutive(.00769f, 4), Consecutive(-.125f, 4)
        ];
        var raw = Bounds(samples);
        Assert.False(ModelGltfNormalizedRotationMatrixImages.TryEnclose(raw, out var images,
            TestContext.Current.CancellationToken));
        Assert.Empty(images);
        raw = Values(Quaternion.Identity);
        raw[0] = B.FromBounds(-float.MaxValue, float.MaxValue);
        Assert.False(ModelGltfNormalizedRotationMatrixImages.TryEnclose(raw, out images,
            TestContext.Current.CancellationToken));
        Assert.Empty(images);
    }

    /// <summary>A measured raw interval retains narrower matrix images than its independently normalized component hull.</summary>
    [Fact]
    public void MeasuredNode32RawIntervalNarrowsMatrixHull()
    {
        var samples = MeasuredNode32Samples();
        var raw = Bounds(samples);
        var normalized = ModelGltfHierarchyRotationImages.NormalizeSource(raw);
        Assert.True(ModelGltfHeldQuaternionImages.TryRuntimeImages(normalized, out var original));
        Assert.True(ModelGltfNormalizedRotationMatrixImages.TryEnclose(raw, out var refined,
            TestContext.Current.CancellationToken));
        Assert.Equal(36, CheckAll(samples, refined, Vector3.Zero, Vector3.One));
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(refined[lane].Low, original[lane].Low, original[lane].High);
            Assert.InRange(refined[lane].High, original[lane].Low, original[lane].High);
        }

        // The retained measurement gives more than a threefold width reduction in these two lanes.
        // A twofold requirement leaves room for conservative arithmetic while detecting lost correlation.
        Assert.True(Width(refined[2]) < Width(original[2]) / 2);
        Assert.True(Width(refined[8]) < Width(original[8]) / 2);
    }

    /// <summary>Signed scale and translation preserve source enclosure, strict refinement, and the original on late failure.</summary>
    [Fact]
    public void LocalIntegrationRetainsOperandsAndNeverMutatesOriginal()
    {
        var token = TestContext.Current.CancellationToken;
        var samples = MeasuredNode32Samples();
        var raw = Bounds(samples);
        var translation = new Vector3(4096.125f, -8192.5f, float.Epsilon);
        var scale = new Vector3(-1.25f, .75f, -.5f);
        B[] translations = [B.Exact(translation.X), B.Exact(translation.Y), B.Exact(translation.Z)];
        B[] scales = [B.Exact(scale.X), B.Exact(scale.Y), B.Exact(scale.Z)];
        Assert.True(ModelGltfHierarchyTrsImages.TryEnclose(ModelGltfHierarchyRotationImages.NormalizeSource(raw),
            translations, scales, out var original));
        var retained = original.ToArray();
        var refined = ModelGltfHierarchyTrsImages.RefineNormalizedSource(original, raw, translations, scales, token);
        Assert.NotSame(original, refined);
        Assert.Equal(retained, original);
        Assert.Equal(36, CheckAll(samples, refined, translation, scale));
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(refined[lane].Low, original[lane].Low, original[lane].High);
            Assert.InRange(refined[lane].High, original[lane].Low, original[lane].High);
        }

        Assert.True(Width(refined[2]) < Width(original[2]));
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(translations[axis], refined[12 + axis]);
        }

        // Earlier scale/translation rows have already been processed when this final operand is rejected.
        translations[2] = B.Exact(double.NaN);
        Assert.Same(original,
            ModelGltfHierarchyTrsImages.RefineNormalizedSource(original, raw, translations, scales, token));
        Assert.Equal(retained, original);
    }

    /// <summary>Malformed domains and endpoints outside the exact finite Float32 premise publish no optional image.</summary>
    [Fact]
    public void UnqualifiedOperandsReturnNoPartialImage()
    {
        B[][] boxes =
        [
            [],
            [B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(1), B.Exact(0), B.Exact(0), B.Exact(0), B.Exact(0)],
            [B.Exact(.1d), B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.FromBounds(Math.BitDecrement(1d), 1d), B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(double.PositiveInfinity), B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(double.NegativeInfinity), B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(double.NaN), B.Exact(1), B.Exact(0), B.Exact(0)],
            [B.Exact(double.MaxValue), B.Exact(1), B.Exact(0), B.Exact(0)]
        ];
        foreach (var raw in boxes)
        {
            Assert.False(ModelGltfNormalizedRotationMatrixImages.TryEnclose(raw, out var images,
                TestContext.Current.CancellationToken));
            Assert.Empty(images);
        }
    }

    /// <summary>A zero-norm tuple rejects the whole domain even when other admitted tuples have valid matrices.</summary>
    [Fact]
    public void ZeroNormInsideDomainDiscardsEarlierValidTuples()
    {
        B[] raw = [B.FromBounds(-float.Epsilon, float.Epsilon), B.Exact(0), B.Exact(0), B.Exact(0)];
        Assert.False(ModelGltfNormalizedRotationMatrixImages.TryEnclose(raw, out var images,
            TestContext.Current.CancellationToken));
        Assert.Empty(images);
        raw[0] = B.Exact(0);
        Assert.False(ModelGltfNormalizedRotationMatrixImages.TryEnclose(raw, out images,
            TestContext.Current.CancellationToken));
        Assert.Empty(images);
    }

    /// <summary>Cancellation remains observable and cannot expose a previous or partial output array.</summary>
    [Fact]
    public void CancellationThrowsWithEmptyOutput()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var raw = Values(new Quaternion(.6f, -.8f, .00769f, -.125f));
        B[] images = [B.Exact(42)];
        var error = Assert.Throws<OperationCanceledException>(() =>
            ModelGltfNormalizedRotationMatrixImages.TryEnclose(raw, out images, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Empty(images);
    }

    /// <summary>Retains the compact measured raw box from node 32 without requiring or asserting full-corpus parity.</summary>
    /// <returns>The exact 3-by-2-by-3-by-2 stored component domains.</returns>
    private static float[][] MeasuredNode32Samples()
    {
        return
        [
            // ReporterLocalMatrixCorrelation02/result.json, node 32 open interior:
            // [4.4703494e-8, 4.5200192e-8] seconds. These are raw intervals, not sampled playback keys.
            [.6953662633895874f, .6953663229942322f, .695366382598877f],
            [.1283186823129654f, .1283186972141266f],
            [-.6952640414237976f, -.6952639818191528f, -.6952639222145081f],
            [-.12887237966060638f, -.1288723647594452f]
        ];
    }

    /// <summary>Builds a small explicit test domain by advancing through neighboring stored values.</summary>
    /// <param name="first">The first finite nonzero stored value.</param>
    /// <param name="count">The fixed small domain size.</param>
    /// <returns>All consecutive Float32 samples in ascending order.</returns>
    private static float[] Consecutive(float first, int count)
    {
        var result = new float[count];
        result[0] = first;
        for (var index = 1; index < count; index++)
        {
            result[index] = MathF.BitIncrement(result[index - 1]);
        }

        return result;
    }

    /// <summary>Encloses the endpoints of four explicit ordered test domains.</summary>
    /// <param name="samples">Four finite ascending component sample arrays.</param>
    /// <returns>Their four raw boxes.</returns>
    private static B[] Bounds(float[][] samples)
    {
        var result = new B[4];
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] = B.FromBounds(samples[lane][0], samples[lane][^1]);
        }

        return result;
    }

    /// <summary>Copies a held stored quaternion without changing its normalization policy.</summary>
    /// <param name="value">The raw XYZW quaternion.</param>
    /// <returns>Four singleton component intervals.</returns>
    private static B[] Values(Quaternion value)
    {
        return [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];
    }

    /// <summary>Executes every explicitly listed Cartesian tuple independently of the proof's enumeration machinery.</summary>
    /// <param name="samples">Four complete bounded sample domains.</param>
    /// <param name="images">The matrix enclosure to verify.</param>
    /// <param name="translation">The exact local translation.</param>
    /// <param name="scale">The exact local scale.</param>
    /// <returns>The number of independently executed source matrices.</returns>
    private static int CheckAll(float[][] samples, B[] images, Vector3 translation, Vector3 scale)
    {
        var checkedCount = 0;
        foreach (var x in samples[0])
        {
            foreach (var y in samples[1])
            {
                foreach (var z in samples[2])
                {
                    foreach (var w in samples[3])
                    {
                        Check(SourceMatrix(new Quaternion(x, y, z, w), translation, scale), images);
                        checkedCount++;
                    }
                }
            }
        }

        return checkedCount;
    }

    /// <summary>Executes the source's ordered binary64 norm, Float32 component stores, and actual TRS matrix construction.</summary>
    /// <param name="raw">One actual stored quaternion.</param>
    /// <param name="translation">Exact local translation.</param>
    /// <param name="scale">Exact local scale.</param>
    /// <returns>The independently executed source matrix.</returns>
    private static Matrix4x4 SourceMatrix(Quaternion raw, Vector3 translation, Vector3 scale)
    {
        var length = Math.Sqrt((double)raw.X * raw.X + (double)raw.Y * raw.Y +
                               (double)raw.Z * raw.Z + (double)raw.W * raw.W);
        Assert.True(double.IsFinite(length) && length > 0);
        var normalized = new Quaternion((float)(raw.X / length), (float)(raw.Y / length),
            (float)(raw.Z / length), (float)(raw.W / length));
        return new SceneTrs(translation, normalized, scale).ToMatrix();
    }

    /// <summary>Checks every affine lane of an actual source matrix against its complete optional enclosure.</summary>
    /// <param name="actual">The independently executed matrix.</param>
    /// <param name="images">Sixteen row-major intervals.</param>
    private static void Check(Matrix4x4 actual, B[] images)
    {
        Assert.Equal(16, images.Length);
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var bound = images[row * 4 + column];
                Assert.InRange(actual[row, column], bound.Low, bound.High);
            }
        }
    }

    /// <summary>Measures one retained interval without re-centering or changing its endpoints.</summary>
    /// <param name="value">A finite matrix image.</param>
    /// <returns>The nonnegative image width.</returns>
    private static double Width(B value)
    {
        return value.High - value.Low;
    }
}
