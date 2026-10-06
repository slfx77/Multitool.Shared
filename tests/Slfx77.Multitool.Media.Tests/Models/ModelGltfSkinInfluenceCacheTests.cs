// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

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
        Assert.NotEqual(SceneSkinPositionCertificate.Enclose(retained, Vector3.Zero, token).Position.ReferencePosition[0],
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
            if (ReferenceEquals(owners[index], again)) retained++;
            Assert.Equal(1, again.InfluenceCount);
        }
        // One slot charges the current entry base plus both three-array input copies (24 bytes).
        var byteBound = ModelGltfSkinInfluenceCache.MaximumRetainedBytes /
            (ModelGltfSkinInfluenceCache.EntryBaseBytes + 24);
        Assert.Equal((int)Math.Min(byteBound, ModelGltfSkinInfluenceCache.MaximumEntries), retained);
        Assert.Same(owners[0], cache.GetOrPrepare([0], [1], [1], token));
        var lastWeight = 1 + (owners.Length - 1) / 1024f;
        Assert.NotSame(owners[^1], cache.GetOrPrepare([0], [lastWeight], [lastWeight], token));
        Assert.NotSame(cache.GetOrPrepare([0], [3], [3], token), cache.GetOrPrepare([0], [3], [3], token));
    }

    /// <summary>Map reuse preserves every normal-certificate bit while actual source and written vectors change.</summary>
    /// <param name="runtime">Selects completed destination inputs or the original reference/error path.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NormalPreparationReusesMapsWithoutRetainingNormalInputs(bool runtime)
    {
        var token = TestContext.Current.CancellationToken;
        var cache = new ModelGltfSkinInfluenceCache(Palette(0, token));
        var influences = cache.GetOrPrepare([0, 1, 0], [.5f, .25f, .25f], [.5f, .25f, .25f], token);
        var preparation = Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(influences, runtime, null, token));
        var other = Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(influences, !runtime, null, token));
        Assert.NotSame(preparation, other);
        var reference = runtime
            ? Assert.IsType<SceneAffineMatrixEnvelope>(influences.DestinationRuntimeLinearMap)
            : influences.LinearMap.Reference;
        IReadOnlyList<double> errors = runtime ? new double[16] : influences.LinearMap.DestinationErrors;
        Assert.Same(reference, preparation.DestinationReference);
        Assert.Same(runtime ? influences.LinearMap.Reference : influences.DestinationRuntimeLinearMap,
            other.DestinationReference);
        Bound[][] sources =
        [
            [Bound.Exact(2), Bound.Exact(BitConverter.Int64BitsToDouble(long.MinValue)), Bound.Exact(3)],
            [Bound.FromBounds(1, 1.01), Bound.FromBounds(-.2, -.19), Bound.Exact(2)],
            [Bound.Exact(-3), Bound.Exact(.1), Bound.FromBounds(.5, .501)]
        ];
        Bound[][] written =
        [
            [Bound.Exact(1), Bound.Exact(0), Bound.Exact(0)],
            [Bound.Exact(0), Bound.FromBounds(1, 1.00001), Bound.Exact(0)],
            [Bound.Exact(1), Bound.FromBounds(2, 2.00001), Bound.Exact(3)]
        ];
        for (var index = 0; index < sources.Length; index++)
        {
            Assert.Same(preparation, cache.GetOrPrepareNormal(influences, runtime, null, token));
            var expected = SceneDirectionTransportCertificate.EncloseStoredNormalRange(sources[index], reference,
                errors, written[index], cancellationToken: token);
            var actual = SceneDirectionTransportCertificate.EncloseStoredNormalRange(sources[index], preparation,
                written[index], token);
            AssertNormalEquivalent(expected, actual);
            sources[index][0] = Bound.Exact(-99);
            written[index][0] = Bound.Exact(99);
            AssertNormalEquivalent(expected, actual);
        }
        Assert.Same(other, cache.GetOrPrepareNormal(influences, !runtime, null, token));
    }

    /// <summary>Equal values never authorize foreign influence owners, palettes or comparison-space owner reuse.</summary>
    /// <param name="runtime">Selects either separately retained normal arithmetic path.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NormalPreparationRequiresOwnedInfluencesAndExactOutputContext(bool runtime)
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Palette(0, token);
        var cache = new ModelGltfSkinInfluenceCache(palette);
        var influences = cache.GetOrPrepare([0], [1], [1], token);
        var equalButForeign = SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [1], token);
        var otherCache = new ModelGltfSkinInfluenceCache(palette);
        var foreignCacheOwner = otherCache.GetOrPrepare([0], [1], [1], token);
        var foreignPaletteOwner = SceneSkinPositionCertificate.PrepareInfluences(Palette(64, token),
            [0], [1], [1], token);
        Assert.Null(cache.GetOrPrepareNormal(equalButForeign, runtime, null, token));
        Assert.Null(cache.GetOrPrepareNormal(foreignCacheOwner, runtime, null, token));
        Assert.Null(cache.GetOrPrepareNormal(foreignPaletteOwner, runtime, null, token));

        var map = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 4));
        var output = new SceneHierarchyOutputTransform(map, map, new double[16]);
        var equalOutput = new SceneHierarchyOutputTransform(map, map, new double[16]);
        var retained = Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(influences, runtime, output, token));
        Assert.Same(output, retained.Output);
        Assert.Null(cache.GetOrPrepareNormal(influences, runtime, equalOutput, token));
        Assert.Null(cache.GetOrPrepareNormal(influences, !runtime, equalOutput, token));
        Assert.Null(cache.GetOrPrepareNormal(influences, runtime, null, token));
        Assert.Same(retained, cache.GetOrPrepareNormal(influences, runtime, output, token));
        Assert.Same(output, Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(influences, !runtime, output, token)).Output);

        var nullOutputOwner = cache.GetOrPrepare([1], [1], [1], token);
        var nullOutputPreparation = Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(nullOutputOwner, runtime, null, token));
        Assert.Null(cache.GetOrPrepareNormal(nullOutputOwner, runtime, output, token));
        Assert.Null(cache.GetOrPrepareNormal(nullOutputOwner, !runtime, output, token));
        Assert.Same(nullOutputPreparation, cache.GetOrPrepareNormal(nullOutputOwner, runtime, null, token));
    }

    /// <summary>A canceled cache hit cannot return retained normal evidence or replace either arithmetic path.</summary>
    /// <param name="runtime">Selects either retained path as the canceled hit.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NormalPreparationCancellationPrecedesCacheHits(bool runtime)
    {
        var token = TestContext.Current.CancellationToken;
        var cache = new ModelGltfSkinInfluenceCache(Palette(0, token));
        var influences = cache.GetOrPrepare([0], [1], [1], token);
        var retained = Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(influences, runtime, null, token));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        await canceled.CancelAsync();
        var error = Assert.Throws<OperationCanceledException>(() =>
            cache.GetOrPrepareNormal(influences, runtime, null, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Same(retained, cache.GetOrPrepareNormal(influences, runtime, null, token));
        Assert.NotNull(cache.GetOrPrepareNormal(influences, !runtime, null, token));
    }

    /// <summary>A singular influence map never becomes a successful retained normal preparation on a retry.</summary>
    /// <param name="runtime">Selects the completed or original singular map.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingularNormalPreparationFailureDoesNotPublishEvidence(bool runtime)
    {
        var token = TestContext.Current.CancellationToken;
        var cache = new ModelGltfSkinInfluenceCache(Palette(0, token));
        var singular = cache.GetOrPrepare([0], [0], [0], token);
        Assert.Throws<NotSupportedException>(() => cache.GetOrPrepareNormal(singular, runtime, null, token));
        Assert.Throws<NotSupportedException>(() => cache.GetOrPrepareNormal(singular, runtime, null, token));
        Assert.Same(singular, cache.GetOrPrepare([0], [0], [0], token));
        var valid = cache.GetOrPrepare([0], [1], [1], token);
        Assert.NotNull(cache.GetOrPrepareNormal(valid, runtime, null, token));
    }

    /// <summary>Failed preparations consume no bytes, and successful normal maps fill the exact eight-MiB boundary.</summary>
    [Fact]
    public void NormalPreparationsRespectExactByteCapAndLeaveUncachedFallbackAvailable()
    {
        var token = TestContext.Current.CancellationToken;
        var cache = new ModelGltfSkinInfluenceCache(Palette(0, token));
        var first = cache.GetOrPrepare([0], [1], [1], token);
        var singularMap = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(1, 0, 1));
        var singularOutput = new SceneHierarchyOutputTransform(singularMap, singularMap, new double[16]);
        Assert.Throws<NotSupportedException>(() => cache.GetOrPrepareNormal(first, false, singularOutput, token));
        Assert.Throws<NotSupportedException>(() => cache.GetOrPrepareNormal(first, true, singularOutput, token));
        var firstNormal = Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(first, false, null, token));

        const long slotBytes = 24;
        var baseBytes = ModelGltfSkinInfluenceCache.EntryBaseBytes;
        var normalBytes = SceneStoredNormalPreparation.MaximumRetainedBytes;
        var maximumBytes = ModelGltfSkinInfluenceCache.MaximumRetainedBytes;
        Assert.Equal(8L * 1024 * 1024, maximumBytes);
        Assert.Equal(4096L, normalBytes);
        var oneSlotBytes = baseBytes + slotBytes;
        var prefixCount = (int)((maximumBytes - 2 * normalBytes - baseBytes - slotBytes) / oneSlotBytes);
        var tailSlotBytes = maximumBytes - 2 * normalBytes - prefixCount * oneSlotBytes - baseBytes;
        Assert.Equal(0L, tailSlotBytes % slotBytes);
        var tailSlots = checked((int)(tailSlotBytes / slotBytes));
        Assert.InRange(tailSlots, 1, SceneSkinPositionCertificate.MaximumInfluences);
        Assert.InRange(prefixCount + 1, 1, ModelGltfSkinInfluenceCache.MaximumEntries);
        for (var index = 1; index < prefixCount; index++)
        {
            var weight = 1 + index / 1024f;
            var retained = cache.GetOrPrepare([0], [weight], [weight], token);
            Assert.Same(retained, cache.GetOrPrepare([0], [weight], [weight], token));
        }
        var tailIndices = new int[tailSlots];
        var tailWeights = new float[tailSlots];
        tailWeights[0] = 1;
        var tail = cache.GetOrPrepare(tailIndices, tailWeights, tailWeights, token);
        Assert.Same(tail, cache.GetOrPrepare(tailIndices, tailWeights, tailWeights, token));
        var finalNormal = Assert.IsType<SceneStoredNormalPreparation>(
            cache.GetOrPrepareNormal(first, true, null, token));
        Assert.NotSame(firstNormal, finalNormal);
        Assert.Same(firstNormal, cache.GetOrPrepareNormal(first, false, null, token));
        Assert.Same(finalNormal, cache.GetOrPrepareNormal(first, true, null, token));
        Assert.Null(cache.GetOrPrepareNormal(tail, false, null, token));
        Assert.Null(cache.GetOrPrepareNormal(tail, true, null, token));
        var uncached = cache.GetOrPrepare([0], [3], [3], token);
        Assert.NotSame(uncached, cache.GetOrPrepare([0], [3], [3], token));
        Assert.Null(cache.GetOrPrepareNormal(uncached, false, null, token));
        Assert.Null(cache.GetOrPrepareNormal(uncached, true, null, token));

        Bound[] normal = [Bound.Exact(1), Bound.Exact(2), Bound.Exact(3)];
        var reference = Assert.IsType<SceneAffineMatrixEnvelope>(first.DestinationRuntimeLinearMap);
        var fallback = SceneDirectionTransportCertificate.EncloseStoredNormalRange(normal, reference,
            new double[16], normal, cancellationToken: token);
        var independent = SceneDirectionTransportCertificate.PrepareStoredNormalRange(reference, new double[16],
            cancellationToken: token);
        AssertNormalEquivalent(fallback,
            SceneDirectionTransportCertificate.EncloseStoredNormalRange(normal, independent, normal, token));
    }

    /// <summary>Creates two distinct affine joints with exact unchanged inverse binds for a single cache phase.</summary>
    /// <param name="offset">Translation distinguishing otherwise identical phases.</param><param name="token">Test cancellation.</param>
    /// <returns>One immutable palette containing both validated joint identities.</returns>
    private static SceneSkinPositionPalette Palette(float offset, CancellationToken token)
    {
        var first = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(offset, -3, 2));
        var second = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f, 2, -1) *
            Matrix4x4.CreateTranslation(offset + 16, 8, -4));
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, first, 0, [first]),
             new SceneHierarchyConversionNode(null, second, 0, [second])], token);
        return SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity, Matrix4x4.Identity],
            cancellationToken: token);
    }

    /// <summary>Compares every public position, weight and linear-map field without asserting an independent numeric oracle.</summary>
    /// <param name="expected">Freshly prepared evidence.</param><param name="actual">Evidence reused through the cache.</param>
    private static void AssertEquivalent(SceneSkinPositionError expected, SceneSkinPositionError actual)
    {
        Assert.Equal(expected.Position.ReferencePosition, actual.Position.ReferencePosition);
        Assert.Equal(expected.Position.SourceArithmeticErrors, actual.Position.SourceArithmeticErrors);
        Assert.Equal(expected.Position.DestinationErrors, actual.Position.DestinationErrors);
        Assert.Equal(expected.Position.MaximumAbsoluteAxisErrors, actual.Position.MaximumAbsoluteAxisErrors);
        Assert.Equal(expected.MaximumEuclideanDisplacement, actual.MaximumEuclideanDisplacement);
        Assert.Equal(expected.WeightConversionAxisErrors, actual.WeightConversionAxisErrors);
        Assert.Equal(expected.LinearMap.Reference.Components, actual.LinearMap.Reference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentReference.Components, actual.LinearMap.SourceDocumentReference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentErrors, actual.LinearMap.SourceDocumentErrors);
        Assert.Equal(expected.LinearMap.SourceArithmeticErrors, actual.LinearMap.SourceArithmeticErrors);
        Assert.Equal(expected.LinearMap.DestinationErrors, actual.LinearMap.DestinationErrors);
    }

    /// <summary>Compares every public normal-certificate field, preserving all binary64 endpoint and error bits.</summary>
    /// <param name="expected">The independent complete uncached certificate.</param><param name="actual">The prepared-path result.</param>
    private static void AssertNormalEquivalent(SceneStoredNormalRangeError expected, SceneStoredNormalRangeError actual)
    {
        AssertDoubleBits(expected.SourceDocumentLength.Low, actual.SourceDocumentLength.Low);
        AssertDoubleBits(expected.SourceDocumentLength.High, actual.SourceDocumentLength.High);
        AssertDoubleBits(expected.IdealDirectionErrorDegrees, actual.IdealDirectionErrorDegrees);
        AssertDoubleBits(expected.DestinationArithmeticErrorDegrees, actual.DestinationArithmeticErrorDegrees);
        AssertDoubleBits(expected.MaximumErrorDegrees, actual.MaximumErrorDegrees);
        AssertDoubleBits(expected.MinimumDestinationReciprocalCondition, actual.MinimumDestinationReciprocalCondition);
        Assert.Equal(expected.DestinationDeterminantSign, actual.DestinationDeterminantSign);
        Assert.Equal(expected.SourceDocumentNormal.Count, actual.SourceDocumentNormal.Count);
        for (var lane = 0; lane < expected.SourceDocumentNormal.Count; lane++)
        {
            AssertDoubleBits(expected.SourceDocumentNormal[lane].Low, actual.SourceDocumentNormal[lane].Low);
            AssertDoubleBits(expected.SourceDocumentNormal[lane].High, actual.SourceDocumentNormal[lane].High);
        }
    }

    /// <summary>Rejects changes hidden by ordinary numeric equality, including signed-zero differences.</summary>
    /// <param name="expected">Original certificate value.</param><param name="actual">Prepared certificate value.</param>
    private static void AssertDoubleBits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
