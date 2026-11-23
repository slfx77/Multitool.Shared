using Slfx77.Multitool.Core.Assets;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies loose-file identity, streaming ownership, cancellation, and link boundaries.</summary>
public sealed class FolderAssetSourceTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "multitool-folders-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates an isolated source and neighboring folder for each test.</summary>
    public FolderAssetSourceTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "source", "nested"));
        Directory.CreateDirectory(Path.Combine(_root, "neighbor"));
    }

    /// <summary>Removes only this test's isolated temporary directory after streams have closed.</summary>
    public void Dispose()
    {
        Directory.Delete(_root, true);
    }

    /// <summary>Verifies recursive source-relative enumeration retains duplicate basenames.</summary>
    [Fact]
    public async Task EnumeratesNestedPathsWithoutCollapsingDuplicateNames()
    {
        await File.WriteAllTextAsync(Path.Combine(_root, "source", "same.txt"), "top",
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_root, "source", "nested", "same.txt"), "nested",
            TestContext.Current.CancellationToken);
        await using var source = new FolderAssetSource(Path.Combine(_root, "source"));
        var entries = new List<AssetEntry>();
        await foreach (var entry in source.EnumerateAsync(cancellationToken: TestContext.Current.CancellationToken))
        {
            entries.Add(entry);
        }

        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, entry => entry.Reference.Path == "same.txt" && entry.Length == 3);
        Assert.Contains(entries, entry => entry.Reference.Path == "nested/same.txt" && entry.Length == 6);
    }

    /// <summary>Verifies callers own opened streams while disposed sources reject new reads.</summary>
    [Fact]
    public async Task ExistingStreamRemainsUsableAfterSourceDisposal()
    {
        await File.WriteAllTextAsync(Path.Combine(_root, "source", "value.txt"), "payload",
            TestContext.Current.CancellationToken);
        var source = new FolderAssetSource(Path.Combine(_root, "source"));
        var reference = new AssetReference(source.Id, "value.txt");
        await using var stream = await source.OpenReadAsync(reference, TestContext.Current.CancellationToken);
        await source.DisposeAsync();
        using var reader = new StreamReader(stream, leaveOpen: true);
        Assert.Equal("payload", await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await source.OpenReadAsync(reference, TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies another source's identity cannot be used to read coincident paths.</summary>
    [Fact]
    public async Task RejectsForeignReferences()
    {
        await using var source = new FolderAssetSource(Path.Combine(_root, "source"));
        await using var other = new FolderAssetSource(Path.Combine(_root, "neighbor"));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await source.OpenReadAsync(new AssetReference(other.Id, "same.txt"),
                TestContext.Current.CancellationToken));
    }

    /// <summary>A supplied occurrence token is rejected even when the unqualified loose-file path exists.</summary>
    [Fact]
    public async Task RejectsOccurrenceReferencesWithoutOpeningTheMatchingLoosePath()
    {
        await File.WriteAllTextAsync(Path.Combine(_root, "source", "same.txt"), "actual loose bytes",
            TestContext.Current.CancellationToken);
        await using var source = new FolderAssetSource(Path.Combine(_root, "source"));
        await Assert.ThrowsAsync<NotSupportedException>(async () =>
            await source.OpenReadAsync(new AssetReference(source.Id, "same.txt", "entry:1"),
                TestContext.Current.CancellationToken));
        await using var input = await source.OpenReadAsync(new AssetReference(source.Id, "same.txt"),
            TestContext.Current.CancellationToken);
        using var reader = new StreamReader(input);
        Assert.Equal("actual loose bytes", await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies cancellation is observed even when a folder contains no files.</summary>
    [Fact]
    public async Task CanceledEmptyEnumerationThrows()
    {
        await using var source = new FolderAssetSource(Path.Combine(_root, "source"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in source.EnumerateAsync(cancellationToken: new CancellationToken(true)))
            {
            }
        });
    }

    /// <summary>Verifies linked descendants are neither enumerated nor opened explicitly.</summary>
    [Fact]
    public async Task DoesNotFollowLinkedDescendants()
    {
        var link = Path.Combine(_root, "source", "linked");
        try
        {
            Directory.CreateSymbolicLink(link, Path.Combine(_root, "neighbor"));
        }
        catch (UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links is not permitted on this host.");
        }
        catch (IOException exception) when (OperatingSystem.IsWindows() && (exception.HResult & 0xFFFF) == 1314)
        {
            Assert.Skip("Windows has not granted this process the symbolic-link privilege.");
        }

        await File.WriteAllTextAsync(Path.Combine(_root, "neighbor", "outside.txt"), "outside",
            TestContext.Current.CancellationToken);
        await using var source = new FolderAssetSource(Path.Combine(_root, "source"));
        await foreach (var entry in source.EnumerateAsync(cancellationToken: TestContext.Current.CancellationToken))
        {
            Assert.DoesNotContain("linked", entry.Reference.Path, StringComparison.Ordinal);
        }

        await Assert.ThrowsAsync<IOException>(async () =>
            await source.OpenReadAsync(new AssetReference(source.Id, "linked/outside.txt"),
                TestContext.Current.CancellationToken));
    }
}
