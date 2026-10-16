using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks prepared-file context without creating files or synthesizing replacement source identities.</summary>
public sealed class MediaDecoderInputTests
{
    /// <summary>Missing files may be described before preparation, and original occurrence identity remains exact.</summary>
    [Fact]
    public void InputRetainsOriginalNameAndOccurrenceWithoutOpeningThePath()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "prepared.bin");
        var reference = new AssetReference("cabinet", "movies/same.vid", "occurrence:2;language:1033");
        var input = new MediaDecoderInput(path, "same.vid", reference);
        Assert.Equal(path, input.PreparedPath);
        Assert.Equal("same.vid", input.OriginalFileName);
        Assert.Same(reference, input.AssetReference);
        Assert.Same(MediaDecoderRequirements.None, input.Requirements);
        Assert.False(File.Exists(path));
    }

    /// <summary>Prepared source context carries exact required track identities without reopening the input.</summary>
    [Fact]
    public void InputRetainsRequiredTrackSnapshot()
    {
        var requirements = new MediaDecoderRequirements([
            new MediaTrackRequirement(DecodedMediaKind.Audio, "bd:80", "ps2-adpcm")
        ]);
        var input = new MediaDecoderInput(Path.Combine(Path.GetTempPath(), "prepared.bin"), "original.pss",
            requirements: requirements);
        Assert.Same(requirements, input.Requirements);
        Assert.Null(input.AssetReference);
        Assert.False(File.Exists(input.PreparedPath));
    }

    /// <summary>Provider names cannot accidentally become relative paths or archive extraction destinations.</summary>
    /// <param name="name">Invalid original basename.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a/b.vid")]
    [InlineData("a\\b.vid")]
    [InlineData("a\0.vid")]
    public void OriginalNameRequiresABasename(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            new MediaDecoderInput(Path.Combine(Path.GetTempPath(), "prepared.bin"), name));
    }

    /// <summary>Relative prepared paths cannot depend on a changing process working directory.</summary>
    [Fact]
    public void RelativePreparedPathIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new MediaDecoderInput("prepared.bin", "original.vid"));
    }
}
