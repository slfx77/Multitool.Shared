using System.Text.Json;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks browser preference isolation, future-value preservation and durable explicit choices.</summary>
public sealed class BrowserViewSettingsTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "multitool-browser-mode-" + Guid.NewGuid().ToString("N"));

    /// <summary>The unique workflow path used by one test instance.</summary>
    private string StoragePath => Path.Combine(_directory, "workflow.json");

    /// <summary>Removes only the unique directory owned by this test instance.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>Reading absent preferences preserves each browser's established default without creating files.</summary>
    [Fact]
    public async Task AbsentPreferenceDoesNotWriteDefaults()
    {
        var settings = new BrowserViewSettings(new WorkflowSettingsStore(StoragePath), "Textures");
        Assert.Equal(BrowserViewMode.Thumbnails, await settings.LoadAsync(BrowserViewMode.Thumbnails));
        Assert.Equal(BrowserViewMode.List, await settings.LoadAsync(BrowserViewMode.List));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Independent browser saves retain unrelated workflow values and survive a fresh store instance.</summary>
    [Fact]
    public async Task BrowserChoicesRemainSeparateAcrossReopen()
    {
        var store = new WorkflowSettingsStore(StoragePath);
        store.Set("Export.Overwrite", "false");
        await Task.WhenAll(new BrowserViewSettings(store, "Textures").SaveAsync(BrowserViewMode.List),
            new BrowserViewSettings(new WorkflowSettingsStore(StoragePath), "Audio").SaveAsync(BrowserViewMode
                .Thumbnails));
        var reopened = new WorkflowSettingsStore(StoragePath);
        Assert.Equal(BrowserViewMode.List,
            await new BrowserViewSettings(reopened, "Textures").LoadAsync(BrowserViewMode.Thumbnails));
        Assert.Equal(BrowserViewMode.Thumbnails,
            await new BrowserViewSettings(reopened, "Audio").LoadAsync(BrowserViewMode.List));
        Assert.Equal("false", reopened.Load()["Export.Overwrite"]);
        Assert.Equal("list", reopened.Load()["Browser.Textures.ViewMode"]);
    }

    /// <summary>A future layout value is left byte-for-byte intact until the user explicitly chooses a supported layout.</summary>
    [Fact]
    public async Task UnknownValueFallsBackWithoutOverwriting()
    {
        var store = new WorkflowSettingsStore(StoragePath);
        store.Set("Browser.Textures.ViewMode", "future-layout");
        var before = File.ReadAllBytes(StoragePath);
        var settings = new BrowserViewSettings(store, "Textures");
        Assert.Equal(BrowserViewMode.Thumbnails, await settings.LoadAsync(BrowserViewMode.Thumbnails));
        Assert.Equal(before, File.ReadAllBytes(StoragePath));
        await settings.SaveAsync(BrowserViewMode.List);
        Assert.Equal("list", store.Load()["Browser.Textures.ViewMode"]);
    }

    /// <summary>Malformed workflow data produces an actionable failure and remains available for recovery.</summary>
    [Fact]
    public async Task MalformedStoreIsNotReplaced()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(StoragePath, "{broken");
        var settings = new BrowserViewSettings(new WorkflowSettingsStore(StoragePath), "Textures");
        await Assert.ThrowsAnyAsync<JsonException>(() => settings.LoadAsync(BrowserViewMode.List));
        await Assert.ThrowsAnyAsync<JsonException>(() => settings.SaveAsync(BrowserViewMode.Thumbnails));
        Assert.Equal("{broken", File.ReadAllText(StoragePath));
    }

    /// <summary>Localized or ambiguous browser names cannot become persisted machine keys.</summary>
    [Theory]
    [InlineData("Images/Textures")]
    [InlineData("Images:Textures")]
    [InlineData("Pictures gallery")]
    [InlineData("Bilderä")]
    public void InvalidBrowserIdentifiersAreRejectedBeforeIo(string identifier)
    {
        Assert.Throws<ArgumentException>(() =>
            new BrowserViewSettings(new WorkflowSettingsStore(StoragePath), identifier));
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Include subfolders is on when nothing is stored, and reading it creates no file.</summary>
    [Fact]
    public async Task IncludeSubfoldersDefaultsOnWhenAbsent()
    {
        var settings = new BrowserViewSettings(new WorkflowSettingsStore(StoragePath), "Files");
        Assert.True(await settings.LoadIncludeSubfoldersAsync());
        Assert.False(Directory.Exists(_directory));
    }

    /// <summary>Only the exact text "false" turns Include subfolders off; other values keep it on and stay untouched.</summary>
    /// <param name="stored">The stored value.</param>
    /// <param name="expected">The choice it gives.</param>
    [Theory]
    [InlineData("false", false)]
    [InlineData("true", true)]
    [InlineData("False", true)]
    [InlineData("0", true)]
    [InlineData("", true)]
    public async Task IncludeSubfoldersOffOnlyForExactFalse(string stored, bool expected)
    {
        var store = new WorkflowSettingsStore(StoragePath);
        store.Set("Browser.Files.Recursive", stored);
        var before = File.ReadAllBytes(StoragePath);
        Assert.Equal(expected, await new BrowserViewSettings(store, "Files").LoadIncludeSubfoldersAsync());
        Assert.Equal(before, File.ReadAllBytes(StoragePath));
    }

    /// <summary>The choice survives a fresh store, is written as true or false, and leaves the view mode alone.</summary>
    [Fact]
    public async Task IncludeSubfoldersRoundTrips()
    {
        var store = new WorkflowSettingsStore(StoragePath);
        var settings = new BrowserViewSettings(store, "Files");
        await settings.SaveAsync(BrowserViewMode.List);
        await settings.SaveIncludeSubfoldersAsync(false);
        var reopened = new BrowserViewSettings(new WorkflowSettingsStore(StoragePath), "Files");
        Assert.False(await reopened.LoadIncludeSubfoldersAsync());
        Assert.Equal(BrowserViewMode.List, await reopened.LoadAsync(BrowserViewMode.Thumbnails));
        Assert.Equal("false", store.Load()["Browser.Files.Recursive"]);
        await settings.SaveIncludeSubfoldersAsync(true);
        Assert.True(await reopened.LoadIncludeSubfoldersAsync());
        Assert.Equal("true", store.Load()["Browser.Files.Recursive"]);
        Assert.Equal("list", store.Load()["Browser.Files.ViewMode"]);
    }

    /// <summary>BMT's gallery id reads the key BMT already stores, so its saved choice carries over.</summary>
    [Fact]
    public async Task AssetsImagesIdUsesBmtRecursiveKey()
    {
        var store = new WorkflowSettingsStore(StoragePath);
        store.Set("Browser.Assets.Images.Recursive", "false");
        Assert.False(await new BrowserViewSettings(store, "Assets.Images").LoadIncludeSubfoldersAsync());
        Assert.True(await new BrowserViewSettings(store, "Files").LoadIncludeSubfoldersAsync());
    }

    /// <summary>Undefined modes never reach workflow storage.</summary>
    [Fact]
    public void InvalidModesAreRejectedBeforeIo()
    {
        var settings = new BrowserViewSettings(new WorkflowSettingsStore(StoragePath), "Textures");
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = settings.LoadAsync((BrowserViewMode)123); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = settings.SaveAsync((BrowserViewMode)123); });
        Assert.False(Directory.Exists(_directory));
    }
}
