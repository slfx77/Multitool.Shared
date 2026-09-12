using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Pins the pattern syntax a layering policy is written in.</summary>
/// <remarks>
///     A layering is only as trustworthy as the matcher that decides which layer owns a file, so the cases that
///     matter here are the ones where a slightly wrong matcher still looks right: a single star silently
///     crossing a directory would fold every nested format into its parent category, and a directory pattern
///     that also matched a longer sibling name would pull unrelated files into a layer.
/// </remarks>
public sealed class PathGlobTests
{
    [Theory]
    [InlineData("src/*/Reader.cs", "src/Nif/Reader.cs", true)]
    [InlineData("src/*/Reader.cs", "src/Nif/Deep/Reader.cs", false)]
    [InlineData("src/**/Reader.cs", "src/Nif/Deep/Reader.cs", true)]
    [InlineData("src/**/Reader.cs", "src/Reader.cs", true)]
    [InlineData("src/Formats/**", "src/Formats/Nif/Reader.cs", true)]
    [InlineData("src/Formats/**", "src/Formats", false)]
    [InlineData("src/Formats/", "src/Formats/Nif/Reader.cs", true)]
    [InlineData("src/Formats/", "src/FormatsExtra/Reader.cs", false)]
    [InlineData("src/Formats/Reader.cs", "src/Formats/Reader.cs", true)]
    [InlineData("src/Formats/Reader.cs", "src/Formats/Reader.cs.bak", false)]
    [InlineData("src/Formats/?eader.cs", "src/Formats/Reader.cs", true)]
    [InlineData("src/Formats/?eader.cs", "src/Formats/Deep/Reader.cs", false)]
    [InlineData("src/formats/", "src/Formats/Reader.cs", false)]
    public void APatternCoversExactlyThePathsItNames(string pattern, string path, bool expected)
    {
        Assert.Equal(expected, PathGlob.IsMatch(pattern, path));
    }

    [Fact]
    public void APathIsMatchedWhicheverSeparatorItArrivesWith()
    {
        // Inventory paths are normalised, but a policy or a caller may still spell one the Windows way.
        Assert.True(PathGlob.IsMatch("src/Formats/", "src\\Formats\\Nif\\Reader.cs"));
        Assert.True(PathGlob.IsMatch("src\\Formats\\", "src/Formats/Nif/Reader.cs"));
    }

    [Fact]
    public void ARegexMetacharacterInAPatternIsALiteral()
    {
        // A pattern is a path, not a regular expression; a dot must not match an arbitrary character.
        Assert.True(PathGlob.IsMatch("src/A.B/x.cs", "src/A.B/x.cs"));
        Assert.False(PathGlob.IsMatch("src/A.B/x.cs", "src/AXB/x.cs"));
    }

    [Theory]
    [InlineData("src/Formats/Nif/", 3)]
    [InlineData("src/Formats/", 2)]
    [InlineData("src/**", 1)]
    [InlineData("**/Reader.cs", 0)]
    [InlineData("src/Form*/Nif/", 1)]
    public void LiteralDepthCountsOnlyTheLeadingWildcardFreeSegments(string pattern, int expected)
    {
        Assert.Equal(expected, PathGlob.LiteralDepth(pattern));
    }

    [Fact]
    public void TheDeeperPatternOutranksTheOneItSitsInside()
    {
        // This ordering is the whole reason a nested layer needs no exclusion written into its parent.
        Assert.True(PathGlob.LiteralDepth("src/Formats/Nif/") > PathGlob.LiteralDepth("src/Formats/"));
        Assert.True(PathGlob.IsMatch("src/Formats/", "src/Formats/Nif/Reader.cs"));
        Assert.True(PathGlob.IsMatch("src/Formats/Nif/", "src/Formats/Nif/Reader.cs"));
    }
}
