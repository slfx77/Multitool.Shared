using Slfx77.Multitool.Core.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact streamed production, bounded disk growth and cleanup of producer failures.</summary>
[Collection("Prepared media files")]
public sealed class PreparedMediaProducerTests
{
    /// <summary>A producer can mix synchronous and asynchronous writes without taking ownership of the temporary file.</summary>
    /// <param name="disposeView">Whether the producer disposes its borrowed stream before returning.</param>
    /// <returns>Completion after exact bytes, retired stream access and owner cleanup are verified.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProducerWritesExactBytesAndCannotRetainWritableFile(bool disposeView)
    {
        var bytes = new byte[2 * 65536 + 7];
        new Random(451).NextBytes(bytes);
        Stream? borrowed = null;
        var prepared = await PreparedMediaFile.CreateAsync(async (output, token) =>
        {
            borrowed = output;
            Assert.False(output.CanRead);
            Assert.False(output.CanSeek);
            output.Write(bytes, 0, 7);
            for (var offset = 7; offset < bytes.Length; offset += 65536)
                await output.WriteAsync(bytes.AsMemory(offset, Math.Min(65536, bytes.Length - offset)), token);
            Assert.Equal(bytes.LongLength, output.Length);
            await output.FlushAsync(token);
            if (disposeView) await output.DisposeAsync();
        }, ".wav", bytes.Length, TestContext.Current.CancellationToken);
        var path = prepared.FilePath;
        try
        {
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            Assert.NotNull(borrowed);
            Assert.False(borrowed.CanWrite);
            Assert.Throws<ObjectDisposedException>(() => borrowed.WriteByte(1));
        }
        finally
        {
            await prepared.DisposeAsync();
        }

        Assert.False(File.Exists(path));
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
    }

    /// <summary>An empty producer is valid only when its exact expected payload is empty.</summary>
    /// <returns>Completion after independent empty-file ownership is verified.</returns>
    [Fact]
    public async Task ZeroLengthProductionOwnsAnEmptyFile()
    {
        await using var prepared = await PreparedMediaFile.CreateAsync(static (_, _) => Task.CompletedTask,
            ".wav", 0, TestContext.Current.CancellationToken);
        Assert.True(File.Exists(prepared.FilePath));
        Assert.Equal(0, new FileInfo(prepared.FilePath).Length);
    }

    /// <summary>Short output, producer errors and cancellation remove only the failed preparation's storage.</summary>
    /// <param name="kind">The producer failure or cancellation boundary to exercise.</param>
    /// <returns>Completion after no new temporary directories or writable views remain.</returns>
    [Theory]
    [InlineData("short")]
    [InlineData("throw")]
    [InlineData("cancel-return")]
    [InlineData("cancel-write")]
    public async Task FailedProductionCleansOwnedStorage(string kind)
    {
        await using var sentinel =
            await PreparedMediaFile.CreateAsync(new byte[] { 9 }, ".wav", TestContext.Current.CancellationToken);
        var directories = MediaDirectories();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Stream? borrowed = null;
        var pending = PreparedMediaFile.CreateAsync(async (output, token) =>
        {
            borrowed = output;
            await output.WriteAsync(new byte[] { 1, 2 }, token);
            if (kind == "throw") throw new InvalidOperationException("Synthetic producer failure.");
            if (kind.StartsWith("cancel", StringComparison.Ordinal)) await cancellation.CancelAsync();
            if (kind == "cancel-write") await output.WriteAsync(new byte[] { 3, 4 }, CancellationToken.None);
        }, ".wav", kind == "cancel-return" ? 2 : 4, cancellation.Token);
        if (kind == "short") await Assert.ThrowsAsync<EndOfStreamException>(() => pending);
        else if (kind == "throw")
            Assert.Equal("Synthetic producer failure.",
                (await Assert.ThrowsAsync<InvalidOperationException>(() => pending)).Message);
        else await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(directories, MediaDirectories());
        Assert.Equal(new byte[] { 9 },
            await File.ReadAllBytesAsync(sentinel.FilePath, TestContext.Current.CancellationToken));
        Assert.NotNull(borrowed);
        Assert.False(borrowed.CanWrite);
    }

    /// <summary>An oversized write is rejected in full before it can grow the on-disk payload.</summary>
    /// <returns>Completion after both the flushed file length and final cleanup are checked.</returns>
    [Fact]
    public async Task ExcessWriteCannotGrowTheTemporaryBeyondItsAllowance()
    {
        var directories = MediaDirectories();
        var pending = PreparedMediaFile.CreateAsync(async (output, token) =>
        {
            await output.WriteAsync(new byte[] { 1, 2 }, token);
            await output.FlushAsync(token);
            var directory = Assert.Single(MediaDirectories().Except(directories, StringComparer.Ordinal));
            var path = Path.Combine(directory, "source.wav");
            try
            {
                await output.WriteAsync(new byte[] { 3, 4, 5 }, token);
            }
            catch (InvalidDataException)
            {
                Assert.Equal(2, output.Length);
                Assert.Equal(2, new FileInfo(path).Length);
                throw;
            }
        }, ".wav", 4, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(() => pending);
        Assert.Equal(directories, MediaDirectories());
    }

    /// <summary>Producers cannot bypass the exact-length bound using seek or direct length changes.</summary>
    /// <returns>Completion after unsupported operations leave an otherwise valid preparation intact.</returns>
    [Fact]
    public async Task SeekAndLengthChangesCannotBypassTheBound()
    {
        await using var prepared = await PreparedMediaFile.CreateAsync((output, _) =>
        {
            Assert.Throws<NotSupportedException>(() => output.SetLength(1024));
            Assert.Throws<NotSupportedException>(() => output.Seek(1024, SeekOrigin.Begin));
            Assert.Throws<NotSupportedException>(() => output.Position = 1024);
            Assert.Throws<NotSupportedException>(() => output.ReadByte());
            output.WriteByte(17);
            return Task.CompletedTask;
        }, ".wav", 1, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 17 },
            await File.ReadAllBytesAsync(prepared.FilePath, TestContext.Current.CancellationToken));
    }

    /// <summary>Argument validation and pre-cancellation precede storage creation and producer invocation.</summary>
    /// <returns>Completion after all rejected calls leave the temporary parent unchanged.</returns>
    [Fact]
    public async Task InvalidArgumentsNeverInvokeTheProducer()
    {
        var directories = MediaDirectories();
        var calls = 0;
        Func<Stream, CancellationToken, Task> producer = (_, _) =>
        {
            calls++;
            return Task.CompletedTask;
        };
        var token = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<ArgumentNullException>(() => PreparedMediaFile.CreateAsync(
            null!, ".wav", 0, token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            PreparedMediaFile.CreateAsync(producer, ".wav/other", 0, token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            PreparedMediaFile.CreateAsync(producer, ".wav", -1, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PreparedMediaFile.CreateAsync(producer, ".wav", 0,
            new CancellationToken(true)));
        Assert.Equal(0, calls);
        Assert.Equal(directories, MediaDirectories());
    }

    /// <summary>Snapshots directory names only so serialized tests can detect failed-preparation storage leaks.</summary>
    /// <returns>Ordinally ordered names without reading unrelated media payloads.</returns>
    private static string[] MediaDirectories()
    {
        var parent = Path.Combine(Path.GetTempPath(), "Multitool.Shared", "media-preview");
        return Directory.Exists(parent) ? Directory.GetDirectories(parent).Order(StringComparer.Ordinal).ToArray() : [];
    }
}
