using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks sampler domains independently of image decoding or any particular renderer.</summary>
public sealed class SceneSamplerTests
{
    /// <summary>Existing serialized filter numbers and automatic, level-zero sampling remain unchanged.</summary>
    [Fact]
    public void ExistingFilterValuesAndSamplerDefaultsRemainCompatible()
    {
        Assert.Equal(0, (int)SceneTextureFilter.Automatic);
        Assert.Equal(1, (int)SceneTextureFilter.Nearest);
        Assert.Equal(2, (int)SceneTextureFilter.Linear);
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge);
        Assert.Equal(SceneTextureFilter.Automatic, sampler.MinFilter);
        Assert.Equal(SceneTextureFilter.Automatic, sampler.MagFilter);
        Assert.False(sampler.UsesMipmaps);
        SceneValidation.Validate(Document(sampler), TestContext.Current.CancellationToken);
    }

    /// <summary>Only authored mip-level policies request mip storage, independently of magnification.</summary>
    /// <param name="minification">One represented minification mode.</param>
    /// <param name="usesMipmaps">Whether this mode samples generated mip levels.</param>
    [Theory]
    [InlineData(SceneTextureFilter.Automatic, false)]
    [InlineData(SceneTextureFilter.Nearest, false)]
    [InlineData(SceneTextureFilter.Linear, false)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest, true)]
    [InlineData(SceneTextureFilter.LinearMipmapNearest, true)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear, true)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, true)]
    public void ValidMinificationAndMagnificationCombinationsRemainIndependent(
        SceneTextureFilter minification, bool usesMipmaps)
    {
        SceneTextureFilter[] magnifications =
            [SceneTextureFilter.Automatic, SceneTextureFilter.Nearest, SceneTextureFilter.Linear];
        foreach (var magnification in magnifications)
        {
            var sampler = new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge,
                minification, magnification);
            SceneValidation.Validate(Document(sampler), TestContext.Current.CancellationToken);
            Assert.Equal(usesMipmaps, sampler.UsesMipmaps);
        }
    }

    /// <summary>A defined minification enum does not make it valid for magnification, even on an unused sampler.</summary>
    /// <param name="magnification">A mip-level mode forbidden in magnification.</param>
    [Theory]
    [InlineData(SceneTextureFilter.NearestMipmapNearest)]
    [InlineData(SceneTextureFilter.LinearMipmapNearest)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear)]
    public void MipMagnificationIsInvalidData(SceneTextureFilter magnification)
    {
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
            SceneTextureFilter.Linear, magnification);
        var error = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(sampler), TestContext.Current.CancellationToken));
        Assert.Contains("Magnification", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Extending the enum does not admit undefined numeric filter values.</summary>
    /// <param name="minimum">A valid or unknown minification number.</param>
    /// <param name="maximum">A valid or unknown magnification number.</param>
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(7, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 7)]
    public void UnknownFiltersRemainInvalid(int minimum, int maximum)
    {
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
            (SceneTextureFilter)minimum, (SceneTextureFilter)maximum);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(sampler), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a valid empty scene so sampler validation cannot depend on a used material.</summary>
    private static ModelDocument Document(SceneSampler sampler)
    {
        return new ModelDocument("fixture", "sampler", [new SceneDefinition("empty", [])], [], [], samplers: [sampler]);
    }
}
