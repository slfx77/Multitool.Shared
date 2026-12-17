using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks immutable authored mip ownership and non-square, partial and malformed scene chains.</summary>
public sealed class SceneAuthoredMipTests
{
    /// <summary>Neither source collections nor input/output byte arrays can mutate the owned scene image.</summary>
    [Fact]
    public void BaseAndLowerLevelsAreIndependentlyOwned()
    {
        var top = Png(5, 3);
        var lower = Png(2, 1);
        var expected = lower.ToArray();
        var level = new SceneImageMipLevel(2, 1, lower);
        SceneImageMipLevel[] levels = [level];
        var image = new SceneImage("authored", top, mipLevels: levels);
        top[0] = 0;
        lower[0] = 0;
        levels[0] = new SceneImageMipLevel(1, 1, Png(1, 1));
        var returned = level.CopyContent();
        returned[0] = 0;
        Assert.Equal(expected, image.MipLevels[0].CopyContent());
        Assert.Same(level, Assert.Single(image.MipLevels));
        Assert.True(Assert.IsAssignableFrom<IList<SceneImageMipLevel>>(image.MipLevels).IsReadOnly);
        Validate(image);
    }

    /// <summary>Both complete and deliberately partial floor-halved non-square chains remain authored.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonSquareChainsDoNotFabricateMissingLevels(bool complete)
    {
        SceneImageMipLevel[] lower = complete
            ? [new SceneImageMipLevel(2, 1, Png(2, 1)), new SceneImageMipLevel(1, 1, Png(1, 1))]
            : [new SceneImageMipLevel(2, 1, Png(2, 1))];
        var image = new SceneImage("odd", Png(5, 3), mipLevels: lower);
        Validate(image);
        Assert.Equal(complete ? 2 : 1, image.MipLevels.Count);
    }

    /// <summary>An incorrect next size, a false encoded size or a repeated terminal level cannot enter a validated scene.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RejectsMismatchedAndOverlongMipChains(int variant)
    {
        SceneImageMipLevel[] lower = variant switch
        {
            0 => [new SceneImageMipLevel(3, 2, Png(3, 2))],
            1 => [new SceneImageMipLevel(2, 1, Png(1, 1))],
            _ =>
            [
                new SceneImageMipLevel(2, 1, Png(2, 1)), new SceneImageMipLevel(1, 1, Png(1, 1)),
                new SceneImageMipLevel(1, 1, Png(1, 1))
            ]
        };
        Assert.Throws<InvalidDataException>(() => Validate(new SceneImage("invalid", Png(5, 3), mipLevels: lower)));
    }

    /// <summary>Even an infinite source enumeration is bounded by the maximum managed image dimension.</summary>
    [Fact]
    public void RejectsUnboundedMipEnumerations()
    {
        var level = new SceneImageMipLevel(1, 1, Png(1, 1));
        Assert.Throws<ArgumentException>(() => new SceneImage("invalid", Png(2, 2), mipLevels: Repeat(level)));
    }

    /// <summary>Supplies a deliberately nonterminating input without allocating an infinite collection.</summary>
    private static IEnumerable<SceneImageMipLevel> Repeat(SceneImageMipLevel level)
    {
        while (true)
        {
            yield return level;
        }
    }

    /// <summary>Builds a complete transparent PNG for structural image validation.</summary>
    private static byte[] Png(int width, int height)
    {
        return PngExporter.WritePngToMemory(width, height, new byte[width * height * 4]);
    }

    /// <summary>Runs the same public scene validator used by import, rendering and export.</summary>
    private static void Validate(SceneImage image)
    {
        SceneValidation.Validate(
            new ModelDocument("fixture", "mips", [new SceneDefinition("empty", [])], [], [], images: [image]),
            TestContext.Current.CancellationToken);
    }
}
