using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable preference persistence and explicit localization fallback.</summary>
public sealed class PreferencesTests
{
    /// <summary>
    ///     Verifies default loading and persisted theme/language values without process-culture changes or leftover
    ///     temporary files.
    /// </summary>
    [Theory]
    [InlineData("de-DE")]
    [InlineData(DisplayLanguage.PseudoLanguage)]
    public async Task PreferencesRoundTripWithoutChangingMachineCulture(string language)
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-preferences-" + Guid.NewGuid().ToString("N"));
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            using var store = new PreferencesStore(Path.Combine(root, "preferences.json"));
            Assert.Equal(new ApplicationPreferences(), await store.LoadAsync(TestContext.Current.CancellationToken));
            var value = new ApplicationPreferences(ThemeMode.Dark, language);
            await store.SaveAsync(value, TestContext.Current.CancellationToken);
            Assert.Equal(value, await store.LoadAsync(TestContext.Current.CancellationToken));
            Assert.Same(originalCulture, CultureInfo.CurrentCulture);
            Assert.Single(Directory.GetFiles(root));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    /// <summary>Verifies that a failed publication cleans up and permits another save through the same store.</summary>
    [Fact]
    public async Task FailedPublicationReleasesTheSaveGate()
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-preferences-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(root, "preferences.json");
        Directory.CreateDirectory(path);
        try
        {
            using var store = new PreferencesStore(path);
            var value = new ApplicationPreferences(ThemeMode.Dark, "en-US");
            var failure =
                await Record.ExceptionAsync(() => store.SaveAsync(value, TestContext.Current.CancellationToken));
            Assert.NotNull(failure);
            Assert.True(failure is IOException or UnauthorizedAccessException, failure.ToString());
            Assert.Empty(Directory.GetFiles(root));
            Directory.Delete(path);
            await store.SaveAsync(value, TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(value, await store.LoadAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    /// <summary>Verifies that an invalid schema is reported without replacing the original preferences.</summary>
    [Fact]
    public async Task InvalidSchemaRemainsAvailableForRecovery()
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-preferences-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(root, "preferences.json");
        const string invalid = "{\"version\":\"1\",\"theme\":\"dark\"}";
        Directory.CreateDirectory(root);
        try
        {
            await File.WriteAllTextAsync(path, invalid, TestContext.Current.CancellationToken);
            using var store = new PreferencesStore(path);
            await Assert.ThrowsAsync<JsonException>(() => store.LoadAsync(TestContext.Current.CancellationToken));
            Assert.Equal(invalid, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    /// <summary>
    ///     Verifies parent-culture text, English fallback, missing keys, and culture-aware formatting before
    ///     pseudo-localization.
    /// </summary>
    [Fact]
    public void CatalogUsesParentThenEnglishFallbackAndPreservesFormatting()
    {
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogs =
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string> { ["fallback"] = "English", ["value"] = "Value {0:N1}" },
                ["fr"] = new Dictionary<string, string> { ["value"] = "Valeur {0:N1}" }
            };
        var catalog = new StringCatalog(catalogs, CultureInfo.GetCultureInfo("fr-CA"), true);
        Assert.StartsWith("[English", catalog.GetString("fallback"), StringComparison.Ordinal);
        Assert.StartsWith("[Valeur 1,5", catalog.Format("value", 1.5), StringComparison.Ordinal);
        Assert.Contains("missing", catalog.GetString("missing"), StringComparison.Ordinal);
    }

    /// <summary>Verifies that the shared English Explore resource resolves from a portable embedded catalog.</summary>
    [Fact]
    public void SharedCatalogIsEmbeddedAndAvailableWithoutWindowsResources()
    {
        Assert.Equal("Explore", SharedStrings.Create(CultureInfo.GetCultureInfo("en-US")).GetString("Explore.Title"));
    }

    /// <summary>Verifies that invariant-culture copies terminate fallback before an empty-name catalog can override English.</summary>
    [Fact]
    public void ClonedInvariantCultureUsesTheSameEnglishFallback()
    {
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogs =
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string> { ["value"] = "English {0:N1}" },
                [""] = new Dictionary<string, string> { ["value"] = "Unexpected {0:N1}" }
            };
        var singleton = new StringCatalog(catalogs, CultureInfo.InvariantCulture);
        var cloned = new StringCatalog(catalogs, (CultureInfo)CultureInfo.InvariantCulture.Clone());
        Assert.Equal("English 1.5", cloned.Format("value", 1.5));
        Assert.Equal(singleton.GetString("value"), cloned.GetString("value"));
    }
}
