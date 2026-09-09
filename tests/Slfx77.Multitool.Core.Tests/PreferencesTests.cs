using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable preference persistence and explicit localization fallback.</summary>
public sealed class PreferencesTests
{
    /// <summary>Verifies default loading and persisted theme/language values without process-culture changes or leftover temporary files.</summary>
    [Fact]
    public async Task PreferencesRoundTripWithoutChangingMachineCulture()
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-preferences-" + Guid.NewGuid().ToString("N"));
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            using var store = new PreferencesStore(Path.Combine(root, "preferences.json"));
            Assert.Equal(new ApplicationPreferences(), await store.LoadAsync(TestContext.Current.CancellationToken));
            var value = new ApplicationPreferences(ThemeMode.Dark, "de-DE");
            await store.SaveAsync(value, TestContext.Current.CancellationToken);
            Assert.Equal(value, await store.LoadAsync(TestContext.Current.CancellationToken));
            Assert.Same(originalCulture, CultureInfo.CurrentCulture);
            Assert.Single(Directory.GetFiles(root));
        }
        finally
        {
            if (Directory.Exists(root)) { Directory.Delete(root, recursive: true); }
        }
    }

    /// <summary>Verifies parent-culture text, English fallback, missing keys, and culture-aware formatting before pseudo-localization.</summary>
    [Fact]
    public void CatalogUsesParentThenEnglishFallbackAndPreservesFormatting()
    {
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogs =
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string> { ["fallback"] = "English", ["value"] = "Value {0:N1}" },
                ["fr"] = new Dictionary<string, string> { ["value"] = "Valeur {0:N1}" }
            };
        var catalog = new StringCatalog(catalogs, CultureInfo.GetCultureInfo("fr-CA"), pseudoLocalize: true);
        Assert.StartsWith("[English", catalog.GetString("fallback"), StringComparison.Ordinal);
        Assert.StartsWith("[Valeur 1,5", catalog.Format("value", 1.5), StringComparison.Ordinal);
        Assert.Contains("missing", catalog.GetString("missing"), StringComparison.Ordinal);
    }

    /// <summary>Verifies that the shared English Explore resource resolves from a portable embedded catalog.</summary>
    [Fact]
    public void SharedCatalogIsEmbeddedAndAvailableWithoutWindowsResources()
        => Assert.Equal("Explore", SharedStrings.Create(CultureInfo.GetCultureInfo("en-US")).GetString("Explore.Title"));
}
