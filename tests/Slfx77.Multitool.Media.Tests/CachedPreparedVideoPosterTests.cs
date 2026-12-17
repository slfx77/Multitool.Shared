using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks prepared-file reuse retains ownership and exact content/occurrence cache identity.</summary>
public sealed class CachedPreparedVideoPosterTests
{
    /// <summary>Native path readers share the existing protected file, while every cache hit still performs admission.</summary>
    [Fact]
    public async Task PreparedFileIsBorrowedAndValidatedOnEveryHit()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var validations = 0;
        var decodes = 0;
        Stream? borrowed = null;

        // The callback reopens the exact path as a native reader would; no private second snapshot is needed.
        // <summary>Checks the borrowed prepared-file handle and independently reopens its path to verify the four fixture bytes before counting validation.</summary>
        // <param name="input">The borrowed handle retained for identity assertions, without taking disposal ownership.</param>
        // <param name="token">The cancellation token passed to the independent reader.</param>
        // <returns>Completion after the independently owned reader is disposed.</returns>
        async ValueTask Validate(Stream input, CancellationToken token)
        {
            borrowed = input;
            Assert.Equal(0, input.Position);
            Assert.Equal(fixture.InputPath, Assert.IsType<FileStream>(input).Name);
            using var nativeReader = new FileStream(fixture.InputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var bytes = new byte[4];
            await nativeReader.ReadExactlyAsync(bytes, token);
            Assert.Equal(new byte[] { 11, 22, 33, 44 }, bytes);
            validations++;
        }

        // Each decoding invocation owns its result independently of both file and cache.
        // <summary>Checks the decoder receives the validated borrowed handle at offset zero and the requested eight-pixel budget, then counts one decode.</summary>
        // <param name="input">The borrowed prepared-file handle to compare with the validator handle.</param>
        // <param name="pixels">The expected pixel budget passed through by the poster reader.</param>
        // <param name="token">The token checked before producing the fixture image.</param>
        // <returns>A fresh fixture image for the caller to own independently of the prepared file.</returns>
        ValueTask<DecodedImage?> Decode(Stream input, int pixels, CancellationToken token)
        {
            Assert.Same(borrowed, input);
            Assert.Equal(0, input.Position);
            Assert.Equal(8, pixels);
            token.ThrowIfCancellationRequested();
            decodes++;
            return ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image(2));
        }

        for (var i = 0; i < 2; i++)
        {
            Assert.NotNull(await CachedVideoPoster.ReadPreparedFileAsync(fixture.InputPath, fixture.Reference,
                "example.media", 8, fixture.Policy, fixture.Cache, Validate, Decode,
                TestContext.Current.CancellationToken));
        }

        Assert.Equal(2, validations);
        Assert.Equal(1, decodes);
        Assert.False(borrowed!.CanRead);
        Assert.True(File.Exists(fixture.InputPath));
        using var exclusive = new FileStream(fixture.InputPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }

    /// <summary>Timestamp-preserving replacement and duplicate archive occurrences cannot reuse another poster.</summary>
    [Fact]
    public async Task DigestAndOccurrenceRemainPartOfPreparedFileIdentity()
    {
        await using var fixture = new CachedVideoPosterFixture();
        var decodes = 0;

        // The grayscale value makes each actual decode distinguishable from a disk hit.
        // <summary>Produces a fresh image whose grayscale value records the decode count, distinguishing actual decoding from cache hits.</summary>
        // <param name="input">The unused prepared-file handle.</param>
        // <param name="pixels">The unused requested pixel budget.</param>
        // <param name="token">The token checked before counting a decode and creating its image.</param>
        // <returns>The independently owned image carrying the next decode count.</returns>
        ValueTask<DecodedImage?> Decode(Stream input, int pixels, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult<DecodedImage?>(CachedVideoPosterFixture.Image((byte)++decodes));
        }

        await CachedVideoPoster.ReadPreparedFileAsync(fixture.InputPath, fixture.Reference, "example.media", 8,
            fixture.Policy, fixture.Cache, (_, _) => ValueTask.CompletedTask, Decode,
            TestContext.Current.CancellationToken);
        var modified = File.GetLastWriteTimeUtc(fixture.InputPath);
        await File.WriteAllBytesAsync(fixture.InputPath, [44, 33, 22, 11], TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(fixture.InputPath, modified);
        await CachedVideoPoster.ReadPreparedFileAsync(fixture.InputPath, fixture.Reference, "example.media", 8,
            fixture.Policy, fixture.Cache, (_, _) => ValueTask.CompletedTask, Decode,
            TestContext.Current.CancellationToken);
        var duplicate = new AssetReference(fixture.Reference.SourceId, fixture.Reference.Path, "second");
        await CachedVideoPoster.ReadPreparedFileAsync(fixture.InputPath, duplicate, "example.media", 8,
            fixture.Policy, fixture.Cache, (_, _) => ValueTask.CompletedTask, Decode,
            TestContext.Current.CancellationToken);
        Assert.Equal(3, decodes);
    }

    /// <summary>Cancelled preparation releases its handle, preserves the caller's file and never invokes the decoder.</summary>
    [Fact]
    public async Task CancellationPreservesPreparedFileOwner()
    {
        await using var fixture = new CachedVideoPosterFixture();
        using var cancellation = new CancellationTokenSource();
        var decoded = false;
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CachedVideoPoster
            .ReadPreparedFileAsync(
                fixture.InputPath, fixture.Reference, "example.media", 8, fixture.Policy, fixture.Cache,
                (_, _) =>
                {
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
        Assert.True(File.Exists(fixture.InputPath));
        using var exclusive = new FileStream(fixture.InputPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }
}
