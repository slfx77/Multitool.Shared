using Slfx77.Multitool.Core.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks independent reader leases, owner retirement and retryable final file cleanup.</summary>
[Collection("Prepared media files")]
public sealed class PreparedMediaFileLeaseTests
{
    /// <summary>Retiring the selection owner rejects new leases while all existing readers retain the original bytes.</summary>
    /// <returns>Completion after only the final reader release removes the owned storage.</returns>
    [Fact]
    public async Task ExistingLeasesKeepRetiredOwnerFileAlive()
    {
        await using var prepared = await PreparedMediaFile.CreateAsync(new byte[] { 1, 2, 3 }, ".wav",
            TestContext.Current.CancellationToken);
        await using var first = prepared.AcquireLease();
        await using var second = prepared.AcquireLease();
        await prepared.DisposeAsync();
        Assert.Throws<ObjectDisposedException>(() => prepared.AcquireLease());
        Assert.Equal(new byte[] { 1, 2, 3 },
            await File.ReadAllBytesAsync(prepared.FilePath, TestContext.Current.CancellationToken));
        await first.DisposeAsync();
        await first.DisposeAsync();
        Assert.True(File.Exists(prepared.FilePath));
        await prepared.DisposeAsync();
        Assert.True(File.Exists(prepared.FilePath));
        await second.DisposeAsync();
        Assert.False(File.Exists(prepared.FilePath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(prepared.FilePath)));
        await second.DisposeAsync();
        await prepared.DisposeAsync();
    }

    /// <summary>Releasing all readers while the owner is active neither deletes the file nor prevents a new reader.</summary>
    /// <returns>Completion after the original owner performs the eventual deletion.</returns>
    [Fact]
    public async Task ReleasingReadersDoesNotRetireTheirOwner()
    {
        await using var prepared = await PreparedMediaFile.CreateAsync(new byte[] { 9 }, ".wav",
            TestContext.Current.CancellationToken);
        await using (var first = prepared.AcquireLease())
        {
            await first.DisposeAsync();
        }

        Assert.True(File.Exists(prepared.FilePath));
        await using (var second = prepared.AcquireLease())
        {
            await second.DisposeAsync();
        }

        Assert.True(File.Exists(prepared.FilePath));
        await prepared.DisposeAsync();
        Assert.False(File.Exists(prepared.FilePath));
    }

    /// <summary>Failed final deletion is retried without decrementing the same lease twice or admitting new readers.</summary>
    /// <param name="retryThroughOwner">Whether cleanup is retried through the retired owner instead of the last lease.</param>
    /// <returns>Completion after the exact formerly blocked directory is removed.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinalDeletionFailureRemainsRetryable(bool retryThroughOwner)
    {
        var prepared =
            await PreparedMediaFile.CreateAsync(new byte[] { 7 }, ".wav", TestContext.Current.CancellationToken);
        var lease = prepared.AcquireLease();
        var directory = Path.GetDirectoryName(prepared.FilePath)!;
        var blocker = Path.Combine(directory, "test-owned-blocker");
        try
        {
            await File.WriteAllBytesAsync(blocker, new byte[] { 8 }, TestContext.Current.CancellationToken);
            await prepared.DisposeAsync();
            await Assert.ThrowsAsync<IOException>(() => lease.DisposeAsync().AsTask());
            Assert.True(Directory.Exists(directory));
            Assert.Throws<ObjectDisposedException>(() => prepared.AcquireLease());
            File.Delete(blocker);
            if (retryThroughOwner)
            {
                await prepared.DisposeAsync();
            }
            else
            {
                await lease.DisposeAsync();
            }

            Assert.False(Directory.Exists(directory));
        }
        finally
        {
            if (File.Exists(blocker))
            {
                File.Delete(blocker);
            }

            await lease.DisposeAsync();
            await prepared.DisposeAsync();
        }
    }
}
