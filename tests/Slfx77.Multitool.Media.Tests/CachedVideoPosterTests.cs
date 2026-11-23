using System.Security.Cryptography;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises the actual format-neutral producer's ordering, ownership, cache identity and cancellation.</summary>
public sealed class CachedVideoPosterTests
{
    /// <summary>
    ///     Checks validation runs on every hit, decode receives the same rewound stream, and owned results survive
    ///     disposal.
    /// </summary>
    [Fact]
    public async Task ValidationPrecedesCacheAndDecoderBorrowsSameRewoundInput()
    {
        await using var fixture = new CachedVideoPosterFixture();
        Stream? validated = null;
        var validations = 0;
        var decodes = 0;

        // <summary>Consumes the fixture header while recording the protected stream and exact request token.</summary>
        // <param name="input">Borrowed captured input.</param><param name="token">Forwarded request cancellation.</param>
        async ValueTask Validate(Stream input, CancellationToken token)
        {
            Assert.Equal(TestContext.Current.CancellationToken, token);
            Assert.Equal(0, input.Position);
            validated = input;
            var bytes = new byte[4];
            await input.ReadExactlyAsync(bytes, token);
            Assert.Equal(new byte[] { 11, 22, 33, 44 }, bytes);
            validations++;
        }

        // <summary>Checks the shared reset boundary and supplies one owned pixel.</summary>
        // <param name="input">The same borrowed stream.</param><param name="pixels">Requested bound.</param>
        // <param name="token">Forwarded request cancellation.</param><returns>One owned image.</returns>
        ValueTask<DecodedImage?> Decode(Stream input, int pixels, CancellationToken token)
        {
            Assert.Same(validated, input);
            Assert.Equal(0, input.Position);
            Assert.Equal(8, pixels);
            Assert.Equal(TestContext.Current.CancellationToken, token);
            decodes++;
            return ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(71));
        }

        var first = await fixture.ReadAsync(Validate, Decode, TestContext.Current.CancellationToken);
        var second = await fixture.ReadAsync(Validate, Decode, TestContext.Current.CancellationToken);

        Assert.Equal(2, validations);
        Assert.Equal(1, decodes);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.False(validated!.CanRead);
        Assert.NotSame(first, second);
        fixture.Cache.Clear(TestContext.Current.CancellationToken);
        File.Delete(fixture.InputPath);
        Assert.Equal(new byte[] { 71, 71, 71, 255 }, first.Pixels.ToArray());
        Assert.Equal(first.Pixels.ToArray(), second.Pixels.ToArray());
    }

    /// <summary>Checks a preexisting matching disk entry cannot bypass current adapter admission.</summary>
    [Fact]
    public async Task RejectedInputCannotReturnAStoredHit()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var digest =
            SHA256.HashData(await File.ReadAllBytesAsync(fixture.InputPath, TestContext.Current.CancellationToken));
        var key = VideoPosterCacheIdentity.Create(fixture.Reference, "example.media", digest, 8, 8, fixture.Policy);
        var storage = fixture.Cache.TryOpen(TestContext.Current.CancellationToken)!;
        Assert.True(storage.TryStore(key, CachedVideoPosterFixture.Image(3), TestContext.Current.CancellationToken));
        var expected = new NotSupportedException("The format adapter declined this profile.");
        var decoded = false;

        var actual = await Assert.ThrowsAsync<NotSupportedException>(() => fixture.ReadAsync(
            (_, _) => throw expected,
            (_, _, _) =>
            {
                decoded = true;
                return ValueTask.FromResult<DecodedImage?>(null);
            },
            TestContext.Current.CancellationToken).AsTask());

        Assert.Same(expected, actual);
        Assert.False(decoded);
        Assert.NotNull(storage.TryRead(key, TestContext.Current.CancellationToken));
    }

    /// <summary>Checks cancellation from a validator prevents storage opening or decoder invocation.</summary>
    [Fact]
    public async Task ValidatorCancellationPreventsCacheAndDecode()
    {
        await using var fixture = new CachedVideoPosterFixture();
        using var cancellation = new CancellationTokenSource();
        Stream? borrowed = null;
        var decoded = false;

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.ReadAsync(
            (input, _) =>
            {
                borrowed = input;
                cancellation.Cancel();
                return ValueTask.CompletedTask;
            },
            (_, _, _) =>
            {
                decoded = true;
                return ValueTask.FromResult<DecodedImage?>(null);
            }, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.False(decoded);
        Assert.False(Directory.Exists(fixture.CachePath));
        Assert.False(borrowed!.CanRead);
    }

    /// <summary>Checks a decoder that returns after cancellation cannot publish either pixels or a positive cache entry.</summary>
    [Fact]
    public async Task DecoderCancellationPreventsPositivePublication()
    {
        await using var fixture = new CachedVideoPosterFixture();
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.ReadAsync(
            (_, _) => ValueTask.CompletedTask,
            (_, _, _) =>
            {
                cancellation.Cancel();
                return ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(9));
            },
            cancellation.Token).AsTask());

        Assert.Empty(Directory.EnumerateFiles(fixture.CachePath, "*.thumb", SearchOption.AllDirectories));
    }

    /// <summary>Checks unavailable optional cache storage preserves a successfully decoded image.</summary>
    [Fact]
    public async Task UnavailableStoragePreservesDecoderSuccess()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var unavailable = fixture.UnavailableCache();

        var image = await fixture.ReadAsync((_, _) => ValueTask.CompletedTask,
            (_, _, _) => ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(8)),
            TestContext.Current.CancellationToken, cache: unavailable);

        Assert.NotNull(image);
        Assert.Equal((byte)8, image.Pixels.Span[0]);
        Assert.NotNull(unavailable.LastError);
    }

    /// <summary>Checks different format recipes share orchestration while maintaining separate stored pixels.</summary>
    [Fact]
    public async Task DifferentAdaptersUseOnePipelineWithDistinctRecipes()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var alternate = new VideoPosterCachePolicy("other-key-v1", "other-decoder-v1", "color=2");
        var first = await fixture.ReadAsync((_, _) => ValueTask.CompletedTask,
            (_, _, _) => ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(1)),
            TestContext.Current.CancellationToken);
        var second = await fixture.ReadAsync((_, _) => ValueTask.CompletedTask,
            (_, _, _) => ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(2)),
            TestContext.Current.CancellationToken, alternate);
        var firstAgain = await fixture.ReadAsync((_, _) => ValueTask.CompletedTask,
            (_, _, _) => throw new InvalidOperationException("Expected the first adapter's cached pixels."),
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)1, first!.Pixels.Span[0]);
        Assert.Equal((byte)2, second!.Pixels.Span[0]);
        Assert.Equal(first.Pixels.ToArray(), firstAgain!.Pixels.ToArray());
        Assert.Equal(2, Directory.EnumerateFiles(fixture.CachePath, "*.thumb", SearchOption.AllDirectories).Count());
    }

    /// <summary>Checks a decoder contract violation cannot store an image exceeding the requested bounds.</summary>
    [Fact]
    public async Task OversizeDecoderResultIsRejectedBeforeStorage()
    {
        await using var fixture = new CachedVideoPosterFixture();

        await Assert.ThrowsAsync<InvalidDataException>(() => fixture.ReadAsync((_, _) => ValueTask.CompletedTask,
            (_, _, _) => ValueTask.FromResult<DecodedImage?>(new DecodedImage(9, 1, new byte[36])),
            TestContext.Current.CancellationToken).AsTask());

        Assert.Empty(Directory.EnumerateFiles(fixture.CachePath, "*.thumb", SearchOption.AllDirectories));
    }

    /// <summary>Checks borrowed captured bytes remain stable while a non-Windows source path is replaced during validation.</summary>
    [Fact]
    public async Task PortableSnapshotSeparatesDecodeFromLaterExternalMutation()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip(
                "Private snapshot behavior requires a non-Windows host; Windows uses a protected source handle.");
        }

        await using var fixture = new CachedVideoPosterFixture();
        var originalDigest = SHA256.HashData(new byte[] { 11, 22, 33, 44 });
        var replacement = new byte[] { 5, 6, 7, 8 };

        var image = await fixture.ReadAsync(async (_, token) =>
                await File.WriteAllBytesAsync(fixture.InputPath, replacement, token),
            async (input, _, token) =>
            {
                var bytes = new byte[4];
                await input.ReadExactlyAsync(bytes, token);
                Assert.Equal(new byte[] { 11, 22, 33, 44 }, bytes);
                return CachedVideoPosterFixture.Image(bytes[0]);
            }, TestContext.Current.CancellationToken);

        Assert.Equal((byte)11, image!.Pixels.Span[0]);
        var key = VideoPosterCacheIdentity.Create(fixture.Reference, "example.media", originalDigest, 8, 8,
            fixture.Policy);
        Assert.NotNull(fixture.Cache.TryOpen()!.TryRead(key, TestContext.Current.CancellationToken));
        Assert.Equal(replacement,
            await File.ReadAllBytesAsync(fixture.InputPath, TestContext.Current.CancellationToken));
    }
}
