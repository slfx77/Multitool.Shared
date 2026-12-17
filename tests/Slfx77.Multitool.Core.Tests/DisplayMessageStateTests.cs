using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Protects live display-message ownership and the unchanged machine-culture boundary.</summary>
public sealed class DisplayMessageStateTests
{
    /// <summary>Changes a retained message's language/number formatting while preserving global cultures and source arguments.</summary>
    [Fact]
    public void RefreshUsesDisplayCultureAndCapturedArgumentsOnly()
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        object?[] arguments = [1234.5, "voice/path.ogg"];
        var value = new DisplayMessageState();
        value.SetMessage("Loaded", arguments);
        arguments[1] = "changed/path.ogg";
        Assert.Equal("Loaded 1,234.5 from voice/path.ogg", value.Render(Catalog("en-US")));
        Assert.Equal("Chargé 1 234,5 depuis voice/path.ogg", value.Render(Catalog("fr-FR")));
        Assert.Same(culture, CultureInfo.CurrentCulture);
        Assert.Same(uiCulture, CultureInfo.CurrentUICulture);
    }

    /// <summary>A raw record title replaces a placeholder and cannot be overwritten by later language refresh.</summary>
    [Fact]
    public void ExternalRecordNameRelinquishesMessageOwnership()
    {
        var value = new DisplayMessageState();
        value.SetMessage("Empty");
        value.Render(Catalog("en-US"));
        value.Observe("Boone [00092BD2]");
        Assert.False(value.IsActive);
        Assert.Throws<InvalidOperationException>(() => value.Render(Catalog("fr-FR")));
    }

    /// <summary>Explicit raw assignment handles data whose bytes equal the previous translated placeholder.</summary>
    [Fact]
    public void EqualRawTextCanStillReleaseOwnership()
    {
        var value = new DisplayMessageState();
        value.SetMessage("Empty");
        var former = value.Render(Catalog("en-US"));
        value.Observe(former);
        Assert.True(value.IsActive);
        value.Clear();
        Assert.False(value.IsActive);
        value.SetMessage("Loaded", 1.0, "record.bin");
        Assert.Equal("Chargé 1,0 depuis record.bin", value.Render(Catalog("fr-FR")));
    }

    /// <summary>English fallback and pseudo layout text preserve resource arguments and formatting placeholders.</summary>
    [Fact]
    public void PseudoFormattingDoesNotTranslateSourceIdentity()
    {
        var value = new DisplayMessageState();
        value.SetMessage("Loaded", 2.0, "sound/voice/MyPlugin.esm");
        var text = value.Render(Catalog("en-US", true));
        Assert.StartsWith("[Loaded 2.0 from sound/voice/MyPlugin.esm", text);
        Assert.EndsWith("]", text);
        Assert.DoesNotContain("{0", text);
    }

    /// <summary>Caption matching can resolve a decorated label without reclaiming its property from raw data.</summary>
    [Fact]
    public void ResolveDoesNotReclaimExternalValue()
    {
        var value = new DisplayMessageState();
        value.SetMessage("Empty");
        value.Render(Catalog("en-US"));
        value.Observe("Select a record ↑");
        Assert.Equal("Choisir un enregistrement", value.Resolve(Catalog("fr-FR"), "missing"));
        Assert.False(value.IsActive);
        Assert.Throws<InvalidOperationException>(() => value.Render(Catalog("fr-FR")));
    }

    /// <summary>
    ///     Independent window catalogs resolve the common settings, image and transport vocabulary without leaking pseudo
    ///     mode.
    /// </summary>
    [Fact]
    public void CommonCatalogsKeepWindowSelectionsIndependent()
    {
        var english = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), true);
        foreach (var key in new[] { "Settings.Pseudo", "Settings.LanguageHelp", "Image.ZoomToFit", "Playback.Play" })
        {
            Assert.NotEqual(key, english.GetString(key));
            Assert.StartsWith("[", pseudo.GetString(key));
            Assert.DoesNotContain("[", english.GetString(key));
        }

        Assert.Contains("layout test", english.GetString("Settings.Pseudo"), StringComparison.Ordinal);
    }

    /// <summary>Creates independent test catalogs with deliberately different translations and display cultures.</summary>
    /// <param name="name">The display culture.</param>
    /// <param name="pseudo">Whether to expand the formatted display text.</param>
    /// <returns>The bounded fixture catalog.</returns>
    private static StringCatalog Catalog(string name, bool pseudo = false)
    {
        return new StringCatalog(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string>
                    { ["Loaded"] = "Loaded {0:N1} from {1}", ["Empty"] = "Select a record" },
                ["fr-FR"] = new Dictionary<string, string>
                    { ["Loaded"] = "Chargé {0:N1} depuis {1}", ["Empty"] = "Choisir un enregistrement" }
            }, CultureInfo.GetCultureInfo(name), pseudo);
    }
}
