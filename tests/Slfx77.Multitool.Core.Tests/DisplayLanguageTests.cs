using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks live publication, explicit formatting, and recovery from failed catalog loads.</summary>
public sealed class DisplayLanguageTests
{
    /// <summary>Existing subscribers observe one coherent new selection without ambient culture changes.</summary>
    [Fact]
    public void RefreshPublishesCoherentCatalogAndKeepsAmbientCultures()
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        var defaultCulture = CultureInfo.DefaultThreadCurrentCulture;
        var defaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
        var language = new DisplayLanguage(CreateCatalog, language: "en-US");
        var previous = language.Catalog;
        var notifications = 0;
        language.Changed += (_, _) =>
        {
            notifications++;
            Assert.Equal("fr-FR", language.Language);
            Assert.Equal("fr-FR", language.Culture.Name);
            Assert.NotSame(previous, language.Catalog);
            Assert.Equal("Valeur 1,5", language.Format("value", 1.5));
        };

        language.SetLanguage("fr-FR");
        language.SetLanguage("FR-fr");

        Assert.Equal(1, notifications);
        Assert.Equal("Value 1.5", previous.Format("value", 1.5));
        Assert.Same(culture, CultureInfo.CurrentCulture);
        Assert.Same(uiCulture, CultureInfo.CurrentUICulture);
        Assert.Same(defaultCulture, CultureInfo.DefaultThreadCurrentCulture);
        Assert.Same(defaultUiCulture, CultureInfo.DefaultThreadCurrentUICulture);
    }

    /// <summary>A failing factory cannot publish a name with the previous catalog or notify subscribers.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedFactoryRetainsPreviousSelectionAndCanRecover(bool returnsNull)
    {
        var fail = false;
        var calls = 0;
        var notifications = 0;
        var language = new DisplayLanguage((culture, pseudo) =>
        {
            calls++;
            if (fail)
            {
                if (returnsNull)
                {
                    return null!;
                }

                throw new IOException("The catalog could not be read.");
            }

            return CreateCatalog(culture, pseudo);
        }, language: "en-US");
        var previous = language.Catalog;
        language.Changed += (_, _) => notifications++;
        fail = true;
        language.SetLanguage("EN-us");
        Assert.Equal(1, calls);
        var exception = Record.Exception(() => language.SetLanguage("fr-FR"));
        Assert.IsType(returnsNull ? typeof(InvalidOperationException) : typeof(IOException), exception);
        Assert.Equal("en-US", language.Language);
        Assert.Same(previous, language.Catalog);
        Assert.Equal(0, notifications);
        fail = false;
        language.SetLanguage("fr-FR");
        Assert.Equal("Valeur 1,5", language.Format("value", 1.5));
        Assert.Equal(1, notifications);
    }

    /// <summary>The system option restores its captured culture even when the caller mutates its original object.</summary>
    [Fact]
    public void SystemSelectionRetainsCapturedFormatting()
    {
        var system = new CultureInfo("fr-FR");
        var language = new DisplayLanguage(CreateCatalog, system);
        system.NumberFormat.NumberDecimalSeparator = "!";
        language.SetLanguage("en-US");
        language.SetLanguage("");
        Assert.Equal("", language.Language);
        Assert.Equal("Valeur 1,5", language.Format("value", 1.5));
        Assert.True(language.Culture.IsReadOnly);
    }

    /// <summary>A saved pseudo selection formats as English and remains reversible without corrupting resource keys.</summary>
    [Fact]
    public void SavedPseudoSelectionExpandsOnlyDisplayValues()
    {
        var language = new DisplayLanguage(CreateCatalog, language: "QPS-PLOC");
        Assert.True(language.IsPseudoLocalized);
        Assert.Equal(DisplayLanguage.PseudoLanguage, language.Language);
        Assert.Equal("en-US", language.Culture.Name);
        Assert.StartsWith("[Value 1.5", language.Format("value", 1.5), StringComparison.Ordinal);
        Assert.Equal("[Name~~~~]", language.GetString("name"));
        language.SetLanguage("en-US");
        Assert.False(language.IsPseudoLocalized);
        Assert.Equal("Name", language.GetString("name"));
    }

    /// <summary>Malformed choices fail before replacing the catalog or emitting a refresh notification.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("invalid/culture")]
    public void InvalidSelectionDoesNotPublish(string? selection)
    {
        var language = new DisplayLanguage(CreateCatalog);
        var previous = language.Catalog;
        var notifications = 0;
        language.Changed += (_, _) => notifications++;
        Assert.IsAssignableFrom<ArgumentException>(Record.Exception(() => language.SetLanguage(selection!)));
        Assert.Same(previous, language.Catalog);
        Assert.Equal(0, notifications);
    }

    /// <summary>Builds parent-language resources with culture-sensitive numeric formatting for the refresh checks.</summary>
    /// <param name="culture">The selected display and formatting culture.</param>
    /// <param name="pseudo">Whether to expand rendered strings.</param>
    /// <returns>An isolated catalog with English fallback.</returns>
    private static StringCatalog CreateCatalog(CultureInfo culture, bool pseudo)
    {
        return new StringCatalog(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string> { ["value"] = "Value {0:N1}", ["name"] = "Name" },
                ["fr"] = new Dictionary<string, string> { ["value"] = "Valeur {0:N1}" }
            }, culture, pseudo);
    }
}
