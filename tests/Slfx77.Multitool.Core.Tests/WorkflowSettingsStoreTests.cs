using System.Text.Json;
using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks durable migration, failed-write preservation, and updates from independent settings instances.</summary>
public sealed class WorkflowSettingsStoreTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "multitool-workflow-" + Guid.NewGuid().ToString("N"));

    /// <summary>Deletes only this test instance's generated temporary directory.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>A removed migrated value stays removed across store instances and later legacy changes.</summary>
    [Fact]
    public void ImportsOnceAndDoesNotResurrectRemovedLegacyValues()
    {
        var imports = 0;
        var legacy = new Dictionary<string, string> { ["Bank"] = "original.sf2", ["Volume"] = "0.25" };
        var path = Path.Combine(_directory, "workflow.json");
        var store = new WorkflowSettingsStore(path, () =>
        {
            imports++;
            return legacy;
        });
        Assert.Equal("original.sf2", store.Load()["Bank"]);
        Assert.True(store.Set("Bank", null));
        legacy["Bank"] = "changed.dls";
        var reopened = new WorkflowSettingsStore(path, () =>
        {
            imports++;
            return legacy;
        });
        Assert.False(reopened.Load().ContainsKey("Bank"));
        Assert.Equal("0.25", reopened.Load()["Volume"]);
        Assert.Equal(1, imports);
        Assert.Equal("changed.dls", legacy["Bank"]);
    }

    /// <summary>A failed legacy read creates no misleading completion file and can be retried.</summary>
    [Fact]
    public void FailedMigrationRetainsLegacyAndRetries()
    {
        var attempts = 0;
        var path = Path.Combine(_directory, "workflow.json");
        var store = new WorkflowSettingsStore(path, () => ++attempts == 1
            ? throw new IOException("Unavailable legacy source")
            : new Dictionary<string, string> { ["Path"] = "restored" });
        Assert.Throws<IOException>(() => store.Load());
        Assert.False(File.Exists(path));
        Assert.Equal("restored", store.Load()["Path"]);
        Assert.Equal(2, attempts);
    }

    /// <summary>Invalid existing data is preserved and cannot be silently replaced by legacy settings.</summary>
    [Theory]
    [InlineData("{broken")]
    [InlineData("{\"version\":2,\"values\":{}}")]
    [InlineData("{\"version\":\"1\",\"values\":{}}")]
    [InlineData("{\"version\":1,\"values\":{\"x\":\"one\",\"x\":\"two\"}}")]
    public void InvalidExistingFileRemainsUnchanged(string contents)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "workflow.json");
        File.WriteAllText(path, contents);
        var store = new WorkflowSettingsStore(path, () => throw new InvalidOperationException("Must not import"));
        Assert.ThrowsAny<JsonException>(() => store.Load());
        Assert.ThrowsAny<JsonException>(() => store.Set("Path", "new"));
        Assert.Equal(contents, File.ReadAllText(path));
    }

    /// <summary>Independent writers retain one another's options and readers observe committed updates.</summary>
    [Fact]
    public async Task IndependentStoresPreserveConcurrentKeys()
    {
        var path = Path.Combine(_directory, "workflow.json");
        await Task.WhenAll(Enumerable.Range(0, 20).Select(index => Task.Run(() =>
                new WorkflowSettingsStore(path).Set("option" + index, "value" + index),
            TestContext.Current.CancellationToken)));
        var reader = new WorkflowSettingsStore(path);
        Assert.Equal(20, reader.Load().Count);
        Assert.False(reader.Set("option1", "value1"));
        Assert.True(new WorkflowSettingsStore(path).Set("option1", "updated"));
        Assert.Equal("updated", reader.Load()["option1"]);
    }

    /// <summary>An oversized update fails before publication and removes its temporary file.</summary>
    [Fact]
    public void OversizedWritePreservesPreviousSnapshot()
    {
        var path = Path.Combine(_directory, "workflow.json");
        var store = new WorkflowSettingsStore(path);
        store.Set("small", "original");
        Assert.Throws<IOException>(() => store.Set("huge", new string('x', 1024 * 1024)));
        Assert.Equal("original", Assert.Single(store.Load()).Value);
        Assert.Empty(Directory.EnumerateFiles(_directory, "*.tmp"));
    }
}
