using Slfx77.Multitool.Core.Assets;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable path normalization at segment and platform-root boundaries.</summary>
public sealed class AssetPathTests
{
    /// <summary>Checks exact output for canonical paths, redundant separators, dot segments and Unicode names.</summary>
    /// <param name="input">A relative virtual path.</param>
    /// <param name="expected">Its independently specified canonical spelling.</param>
    [Theory]
    [InlineData("", "")]
    [InlineData(".", "")]
    [InlineData("././", "")]
    [InlineData("textures", "textures")]
    [InlineData("textures/face.dds", "textures/face.dds")]
    [InlineData("textures\\face.dds", "textures/face.dds")]
    [InlineData("textures//faces///skin.dds/", "textures/faces/skin.dds")]
    [InlineData("./textures/./faces/.", "textures/faces")]
    [InlineData("a/.../.hidden/dds..", "a/.../.hidden/dds..")]
    [InlineData("текстуры/顔.dds", "текстуры/顔.dds")]
    [InlineData("a/b:c", "a/b:c")]
    [InlineData("a/. /b", "a/. /b")]
    public void NormalizationPreservesNamesAndRemovesOnlyEmptyOrDotSegments(string input, string expected)
    {
        Assert.Equal(expected, AssetPath.Normalize(input));
        Assert.Equal(expected, AssetPath.Normalize(AssetPath.Normalize(input)));
    }

    /// <summary>Rejects traversal even when it follows a segment that requires normalization.</summary>
    /// <param name="input">A rooted path, exact parent segment or embedded null.</param>
    [Theory]
    [InlineData("..")]
    [InlineData("./../")]
    [InlineData("a//./../b")]
    [InlineData("a\\..\\b")]
    [InlineData("a/../")]
    [InlineData("/a")]
    [InlineData("\\a")]
    [InlineData("C:")]
    [InlineData("c:relative")]
    [InlineData("./C:/a")]
    [InlineData(".\\C:relative")]
    [InlineData("././c:")]
    [InlineData("a/\0/b")]
    public void InvalidRootsTraversalAndNullCharactersRemainRejected(string input)
    {
        Assert.Throws<ArgumentException>(() => AssetPath.Normalize(input));
    }

    /// <summary>Distinguishes a missing path from the valid empty source-root path.</summary>
    [Fact]
    public void MissingPathThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => AssetPath.Normalize(null!));
    }
}
