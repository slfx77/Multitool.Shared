// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks exact influence-cache identity, bounded retention, caller ownership and palette isolation.</summary>
public sealed class ModelGltfSkinInfluenceCacheTests
{
    /// <summary>Retained keys survive reuse of sliced caller scratch, while cached and fresh evidence remain identical.</summary>
    [Fact]
    public void CacheOwnsKeysAndRetainsExactPreparedResults()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Palette(0, token);
        var cache = new ModelGltfSkinInfluenceCache(palette);
        int[] indices = [-1, 0, 1, 0, -1];
        float[] source = [float.NaN, .75f, .375f, -.125f, float.NaN];
        float[] written = [float.NaN, .625f, .5f, -.125f, float.NaN];
        var retained = cache.GetOrPrepare(indices.AsSpan(1, 3), source.AsSpan(1, 3), written.AsSpan(1, 3), token);
        var independent = SceneSkinPositionCertificate.PrepareInfluences(palette, [0, 1, 0],
            [.75f, .375f, -.125f], [.625f, .5f, -.125f], token);
        Array.Fill(indices, int.MaxValue);
        Array.Fill(source, float.NaN);
        Array.Fill(written, float.PositiveInfinity);
        Assert.Same(retained, cache.GetOrPrepare([0, 1, 0], [.75f, .375f, -.125f], [.625f, .5f, -.125f], token));
        foreach (var position in new[] { Vector3.Zero, new Vector3(17, -29, .125f) })
        {
            var expected = SceneSkinPositionCertificate.Enclose(independent, position, token);
            var actual = SceneSkinPositionCertificate.Enclose(retained, position, token);
            AssertEquivalent(expected, actual);
            Assert.Same(retained.LinearMap, actual.LinearMap);
        }
    }

    /// <summary>Zero slots, duplicate identities, order and each source/written signed-zero bit remain significant.</summary>
    [Fact]
    public void FullOrderedSignatureRemainsDistinct()
    {
        var token = TestContext.Current.CancellationToken;
        var cache = new ModelGltfSkinInfluenceCache(Palette(0, token));
        var original = cache.GetOrPrepare([0, 1, 0], [1, 0, 0], [1, 0, 0], token);
        var sourceNegativeZero = cache.GetOrPrepare([0, 1, 0], [1, -0f, 0], [1, 0, 0], token);
        var writtenNegativeZero = cache.GetOrPrepare([0, 1, 0], [1, 0, 0], [1, -0f, 0], token);
        Assert.NotSame(original, sourceNegativeZero);
        Assert.NotSame(original, writtenNegativeZero);
        Assert.NotSame(sourceNegativeZero, writtenNegativeZero);
        Assert.Same(sourceNegativeZero, cache.GetOrPrepare([0, 1, 0], [1, -0f, 0], [1, 0, 0], token));
        Assert.Same(writtenNegativeZero, cache.GetOrPrepare([0, 1, 0], [1, 0, 0], [1, -0f, 0], token));
        Assert.NotSame(original, cache.GetOrPrepare([0, 0, 1], [1, 0, 0], [1, 0, 0], token));
        Assert.NotSame(original, cache.GetOrPrepare([0, 1, 0, 0], [1, 0, 0, 0], [1, 0, 0, 0], token));
        Assert.NotSame(original, cache.GetOrPrepare([0, 1, 0], [MathF.BitIncrement(1), 0, 0], [1, 0, 0], token));
        Assert.NotSame(original, cache.GetOrPrepare([0, 1, 0], [1, 0, 0], [MathF.BitIncrement(1), 0, 0], token));
        Assert.NotSame(cache.GetOrPrepare([0], [1], [1], token),
            cache.GetOrPrepare([0, 0], [.5f, .5f], [.5f, .5f], token));
    }

    /// <summary>Palettes cannot share owners, and invalid or canceled lookups cannot replace valid retained evidence.</summary>
    [Fact]
    public void PaletteChangesFailuresAndCancellationPreserveIsolation()
    {
        var token = TestContext.Current.CancellationToken;
        var cache = new ModelGltfSkinInfluenceCache(Palette(0, token));
        var other = new ModelGltfSkinInfluenceCache(Palette(64, token));
        var retained = cache.GetOrPrepare([0], [1], [1], token);
        var changed = other.GetOrPrepare([0], [1], [1], token);
        Assert.NotSame(retained, changed);
        Assert.NotEqual(
            SceneSkinPositionCertificate.Enclose(retained, Vector3.Zero, token).Position.ReferencePosition[0],
            SceneSkinPositionCertificate.Enclose(changed, Vector3.Zero, token).Position.ReferencePosition[0]);
        Assert.Throws<ArgumentException>(() => cache.GetOrPrepare([0], [], [1], token));
        Assert.Throws<ArgumentException>(() => cache.GetOrPrepare([0, 2], [1, 0], [1, 0], token));
        Assert.Throws<ArgumentException>(() => cache.GetOrPrepare([0], [float.NaN], [1], token));
        Assert.Throws<ArgumentException>(() => cache.GetOrPrepare([0], [1], [float.PositiveInfinity], token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => cache.GetOrPrepare([0], [1], [1], canceled.Token));
        Assert.Throws<OperationCanceledException>(() => cache.GetOrPrepare([1], [.5f], [.5f], canceled.Token));
        Assert.Same(retained, cache.GetOrPrepare([0], [1], [1], token));
        Assert.Same(changed, other.GetOrPrepare([0], [1], [1], token));
    }

    /// <summary>The byte/count cap stops new retention while preserving hits and complete uncached preparation.</summary>
    [Fact]
    public void FullCacheKeepsInitialEntriesAndPreparesUncachedMisses()
    {
        var token = TestContext.Current.CancellationToken;
        var cache = new ModelGltfSkinInfluenceCache(Palette(0, token));
        var owners = new SceneSkinPositionInfluences[ModelGltfSkinInfluenceCache.MaximumEntries];
        for (var index = 0; index < owners.Length; index++)
        {
            var weight = 1 + index / 1024f;
            owners[index] = cache.GetOrPrepare([0], [weight], [weight], token);
        }

        var retained = 0;
        for (var index = 0; index < owners.Length; index++)
        {
            var weight = 1 + index / 1024f;
            var again = cache.GetOrPrepare([0], [weight], [weight], token);
            if (ReferenceEquals(owners[index], again))
            {
                retained++;
            }

            Assert.Equal(1, again.InfluenceCount);
        }

        // One slot charges the accepted 8,192-byte base plus both three-array input copies (24 bytes).
        var byteBound = ModelGltfSkinInfluenceCache.MaximumRetainedBytes / (8192 + 24);
        Assert.InRange(retained, 1, (int)Math.Min(byteBound, ModelGltfSkinInfluenceCache.MaximumEntries));
        Assert.Same(owners[0], cache.GetOrPrepare([0], [1], [1], token));
        var lastWeight = 1 + (owners.Length - 1) / 1024f;
        Assert.NotSame(owners[^1], cache.GetOrPrepare([0], [lastWeight], [lastWeight], token));
        Assert.NotSame(cache.GetOrPrepare([0], [3], [3], token), cache.GetOrPrepare([0], [3], [3], token));
    }

    /// <summary>Creates two distinct affine joints with exact unchanged inverse binds for a single cache phase.</summary>
    /// <param name="offset">Translation distinguishing otherwise identical phases.</param>
    /// <param name="token">Test cancellation.</param>
    /// <returns>One immutable palette containing both validated joint identities.</returns>
    private static SceneSkinPositionPalette Palette(float offset, CancellationToken token)
    {
        var first = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(offset, -3, 2));
        var second = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f, 2, -1) *
                                                          Matrix4x4.CreateTranslation(offset + 16, 8, -4));
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
        [
            new SceneHierarchyConversionNode(null, first, 0, [first]),
            new SceneHierarchyConversionNode(null, second, 0, [second])
        ], token);
        return SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity, Matrix4x4.Identity],
            cancellationToken: token);
    }

    /// <summary>Compares every public position, weight and linear-map field without asserting an independent numeric oracle.</summary>
    /// <param name="expected">Freshly prepared evidence.</param>
    /// <param name="actual">Evidence reused through the cache.</param>
    private static void AssertEquivalent(SceneSkinPositionError expected, SceneSkinPositionError actual)
    {
        Assert.Equal(expected.Position.ReferencePosition, actual.Position.ReferencePosition);
        Assert.Equal(expected.Position.SourceArithmeticErrors, actual.Position.SourceArithmeticErrors);
        Assert.Equal(expected.Position.DestinationErrors, actual.Position.DestinationErrors);
        Assert.Equal(expected.Position.MaximumAbsoluteAxisErrors, actual.Position.MaximumAbsoluteAxisErrors);
        Assert.Equal(expected.MaximumEuclideanDisplacement, actual.MaximumEuclideanDisplacement);
        Assert.Equal(expected.WeightConversionAxisErrors, actual.WeightConversionAxisErrors);
        Assert.Equal(expected.LinearMap.Reference.Components, actual.LinearMap.Reference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentReference.Components,
            actual.LinearMap.SourceDocumentReference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentErrors, actual.LinearMap.SourceDocumentErrors);
        Assert.Equal(expected.LinearMap.SourceArithmeticErrors, actual.LinearMap.SourceArithmeticErrors);
        Assert.Equal(expected.LinearMap.DestinationErrors, actual.LinearMap.DestinationErrors);
    }
}
