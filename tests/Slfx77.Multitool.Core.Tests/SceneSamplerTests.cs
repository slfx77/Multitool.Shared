using Slfx77.Multitool.Core.Worlds;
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

    /// <summary>Absence, requested-unspecified, and positive source maxima remain distinct sampler values.</summary>
    [Fact]
    public void AuthoredAnisotropyRetainsNullableIntentAndSamplerIdentity()
    {
        var ordinary = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge);
        var unspecified = ordinary with { Anisotropy = new SceneTextureAnisotropy() };
        var bounded = ordinary with { Anisotropy = new SceneTextureAnisotropy(4) };
        Assert.Null(ordinary.Anisotropy);
        Assert.Null(unspecified.Anisotropy.Value.Maximum);
        Assert.Equal(4, bounded.Anisotropy.Value.Maximum);
        Assert.NotEqual(ordinary, unspecified);
        Assert.NotEqual(unspecified, bounded);
        Assert.True(unspecified.UsesMipmaps);
        Assert.True(bounded.UsesMipmaps);
        SceneValidation.Validate(Document(unspecified), TestContext.Current.CancellationToken);
        SceneValidation.Validate(Document(bounded), TestContext.Current.CancellationToken);
        var pointed = WorldSceneTextureFiltering.PointSample(Document(bounded),
            TestContext.Current.CancellationToken);
        Assert.Null(pointed.Samplers[0].Anisotropy);
        Assert.False(pointed.Samplers[0].UsesMipmaps);
        Assert.Equal(SceneTextureWrap.ClampToEdge, pointed.Samplers[0].WrapV);
    }

    /// <summary>A declared cap is positive; renderer limits do not narrow the portable source domain.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    [InlineData(16, true)]
    [InlineData(65535, true)]
    public void AuthoredAnisotropyMaximumHasAPortablePositiveDomain(int maximum, bool valid)
    {
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
            { Anisotropy = new SceneTextureAnisotropy(maximum) };
        if (valid)
        {
            SceneValidation.Validate(Document(sampler), TestContext.Current.CancellationToken);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.Validate(Document(sampler), TestContext.Current.CancellationToken));
        }
    }

    /// <summary>An explicit nearest, nonmip bilinear or other mip filter cannot be silently replaced by anisotropy.</summary>
    [Theory]
    [InlineData(SceneTextureFilter.Nearest)]
    [InlineData(SceneTextureFilter.Linear)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear)]
    [InlineData(SceneTextureFilter.LinearMipmapNearest)]
    public void ContradictoryAuthoredMinificationIsRefused(SceneTextureFilter minimum)
    {
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, minimum)
            { Anisotropy = new SceneTextureAnisotropy(4) };
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(sampler), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a valid empty scene so sampler validation cannot depend on a used material.</summary>
    private static ModelDocument Document(SceneSampler sampler)
    {
        return new ModelDocument("fixture", "sampler", [new SceneDefinition("empty", [])], [], [], samplers: [sampler]);
    }
}
