using Slfx77.Multitool.Core.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies independent encoded-byte identity and scoped file cleanup.</summary>
public sealed class PreparedMediaFileTests
{
    /// <summary>Files larger than one write chunk preserve every byte and are removed independently.</summary>
    [Fact]
    public async Task CopiesMultipleWriteChunksExactlyAndDeletesOnlyOwnedOutput()
    {
        var bytes = new byte[3 * 65536 + 19];
        new Random(451).NextBytes(bytes);
        var first = await PreparedMediaFile.CreateAsync(bytes, ".wav", TestContext.Current.CancellationToken);
        var second = await PreparedMediaFile.CreateAsync(bytes, ".wav", TestContext.Current.CancellationToken);
        try
        {
            Assert.NotEqual(first.FilePath, second.FilePath);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(first.FilePath, TestContext.Current.CancellationToken));
            await first.DisposeAsync();
            Assert.False(File.Exists(first.FilePath));
            Assert.True(File.Exists(second.FilePath));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(second.FilePath, TestContext.Current.CancellationToken));
        }
        finally { await first.DisposeAsync(); await second.DisposeAsync(); }
        Assert.False(Directory.Exists(Path.GetDirectoryName(second.FilePath)));
    }

    /// <summary>New same-length content creates a distinct immutable file instead of returning earlier preview bytes.</summary>
    [Fact]
    public async Task ChangedPayloadCannotReuseEarlierFileBytes()
    {
        await using var first = await PreparedMediaFile.CreateAsync(new byte[] { 1, 2, 3 }, ".mp3", TestContext.Current.CancellationToken);
        await using var second = await PreparedMediaFile.CreateAsync(new byte[] { 1, 9, 3 }, ".mp3", TestContext.Current.CancellationToken);
        Assert.NotEqual(first.FilePath, second.FilePath);
        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(first.FilePath, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 1, 9, 3 }, await File.ReadAllBytesAsync(second.FilePath, TestContext.Current.CancellationToken));
    }

    /// <summary>Path-like extensions cannot choose a directory or overwrite another owned file.</summary>
    [Theory]
    [InlineData("../bad")]
    [InlineData(".wav/other")]
    [InlineData(".wav\\other")]
    [InlineData("wav")]
    [InlineData(".")]
    public async Task RejectsUnsafeExtensions(string extension) =>
        await Assert.ThrowsAsync<ArgumentException>(() => PreparedMediaFile.CreateAsync(new byte[] { 1 }, extension, TestContext.Current.CancellationToken));

    /// <summary>Pre-canceled preparation does not begin file creation.</summary>
    [Fact]
    public async Task PreCanceledPreparationDoesNotWrite()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PreparedMediaFile.CreateAsync(new byte[] { 1 }, ".wav", cancellation.Token));
    }

    /// <summary>A canceled selection releases a real completed file even when its preparation returns after cancellation.</summary>
    [Fact]
    public async Task CanceledSelectionDeletesTheLatePreparedFile()
    {
        await using var jobs = new OwnedPreparation<PreparedMediaFile>();
        var ready = new TaskCompletionSource<PreparedMediaFile>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = jobs.RunAsync(async token =>
        {
            var file = await PreparedMediaFile.CreateAsync(new byte[65537], ".wav", token);
            ready.SetResult(file);
            await release.Task;
            return file;
        }, _ => throw new InvalidOperationException("Canceled file must not be adopted."), TestContext.Current.CancellationToken);
        PreparedMediaFile file;
        try
        {
            file = await ready.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.True(File.Exists(file.FilePath));
            jobs.Cancel();
        }
        finally { release.TrySetResult(); }
        Assert.False(await pending);
        Assert.False(File.Exists(file.FilePath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(file.FilePath)));
    }
}
