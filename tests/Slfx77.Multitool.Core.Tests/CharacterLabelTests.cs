using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks actor-label precedence without translating, trimming or reinterpreting source identifiers.</summary>
public sealed class CharacterLabelTests
{
    /// <summary>A nonblank authored name takes precedence over every identifier and offset.</summary>
    [Fact]
    public void DisplayNameWinsAndRetainsExactSourceText()
    {
        const string name = "  Jimmy {0}\r\n";
        var label = CharacterLabel.Select(name, "editor", "000000FF", 0x42);

        Assert.Same(name, label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))));
        Assert.Same(name, label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("fr-FR"), true)));
    }

    /// <summary>Blank names defer to editor identifiers without trimming or pseudo-localizing them.</summary>
    /// <param name="name">An absent, empty or Unicode-whitespace-only authored name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n\u2003")]
    public void BlankNamesUseExactEditorIdentifier(string? name)
    {
        const string editor = "  NPC_Cindy:{0}  ";
        var label = CharacterLabel.Select(name, editor, "0xBEEF", 0x1234);

        Assert.Same(editor, label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("ar-SA"), true)));
    }

    /// <summary>Native identifiers are interpreted by adapters, so their supplied text is preserved exactly.</summary>
    [Fact]
    public void NativeIdentifierIsNotParsedOrReformatted()
    {
        const string nativeId = " 0000abcd:placement-2 ";
        var label = CharacterLabel.Select("\t", "\u2003", nativeId, 0x5678);

        Assert.Same(nativeId, label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))));
        Assert.Same(nativeId, label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("tr-TR"), true)));
    }

    /// <summary>Offsets retain their full unsigned range and invariant hexadecimal spelling under all display catalogs.</summary>
    /// <param name="offset">The source offset used when all labels are blank.</param>
    /// <param name="expected">The exact invariant label, including prefix and uppercase hexadecimal digits.</param>
    [Theory]
    [InlineData(0UL, "0x0")]
    [InlineData(0xABCDUL, "0xABCD")]
    [InlineData(ulong.MaxValue, "0xFFFFFFFFFFFFFFFF")]
    public void DumpOffsetsRemainInvariant(ulong offset, string expected)
    {
        var label = CharacterLabel.Select(" ", null, "\t", offset);

        Assert.Equal(expected, label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))));
        Assert.Equal(expected, label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("ar-SA"), true)));
    }

    /// <summary>The final fallback is a reusable resource expression that follows the active catalog.</summary>
    [Fact]
    public void UnnamedFallbackUsesSharedResourceAndLiveCatalogResolution()
    {
        var label = CharacterLabel.Select();
        var english = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), true);

        Assert.Equal("Unnamed actor", label.Resolve(english));
        Assert.Equal("Unnamed actor", label.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("fr-FR"))));
        Assert.Equal("[Unnamed actor~~~~]", label.Resolve(pseudo));
        Assert.Equal("Unnamed actor", label.Resolve(english));
        Assert.Equal("Unnamed actor", CharacterLabel.Select(" ", "\t", "\r\n").Resolve(english));
    }
}
