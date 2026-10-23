using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Pins the actual native sampler descriptions without allocating a device.</summary>
public sealed class SceneDisplaySamplerTests
{
    /// <summary>The old independent min/mag/mip mapping remains exact under Declared.</summary>
    [Theory]
    [InlineData(SceneTextureFilter.Nearest, SceneTextureFilter.Nearest, Filter.MinMagMipPoint, false)]
    [InlineData(SceneTextureFilter.Nearest, SceneTextureFilter.Linear, Filter.MinPointMagLinearMipPoint, false)]
    [InlineData(SceneTextureFilter.Linear, SceneTextureFilter.Nearest, Filter.MinLinearMagMipPoint, false)]
    [InlineData(SceneTextureFilter.Linear, SceneTextureFilter.Linear, Filter.MinMagLinearMipPoint, false)]
    [InlineData(SceneTextureFilter.Automatic, SceneTextureFilter.Automatic, Filter.MinMagLinearMipPoint, false)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest, SceneTextureFilter.Nearest, Filter.MinMagMipPoint, true)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear, SceneTextureFilter.Nearest, Filter.MinMagPointMipLinear, true)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest, SceneTextureFilter.Linear, Filter.MinPointMagLinearMipPoint, true)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear, SceneTextureFilter.Linear, Filter.MinPointMagMipLinear, true)]
    [InlineData(SceneTextureFilter.LinearMipmapNearest, SceneTextureFilter.Nearest, Filter.MinLinearMagMipPoint, true)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest, Filter.MinLinearMagPointMipLinear, true)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear, Filter.MinMagMipLinear, true)]
    public void DeclaredKeepsIndependentFilters(SceneTextureFilter min, SceneTextureFilter mag, Filter expected, bool mip)
    {
        var source = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.MirroredRepeat, min, mag);
        var sampler = SceneDisplaySampler.Create(source, NativeSceneDisplayFiltering.Declared);
        Assert.Equal(expected, sampler.Filter);
        Assert.Equal(float.MaxValue, sampler.MaxLOD);
        Assert.Equal(mip ? 4 : 1, SceneDisplaySampler.VisibleMipCount(source, NativeSceneDisplayFiltering.Declared, 4));
        Assert.Equal(TextureAddressMode.Wrap, sampler.AddressU);
        Assert.Equal(TextureAddressMode.Mirror, sampler.AddressV);
        Assert.Equal(TextureAddressMode.Clamp, sampler.AddressW);
        Assert.Equal(1u, sampler.MaxAnisotropy);
        Assert.Equal(0, sampler.MinLOD);
        Assert.Equal(0, sampler.MipLODBias);
        Assert.Equal(ComparisonFunction.Never, sampler.ComparisonFunction);
    }

    /// <summary>Minification and mip filtering change while point or linear magnification remains explicit.</summary>
    [Theory]
    [InlineData(SceneTextureFilter.Nearest, Filter.MinLinearMagPointMipLinear)]
    [InlineData(SceneTextureFilter.Linear, Filter.MinMagMipLinear)]
    [InlineData(SceneTextureFilter.Automatic, Filter.MinMagMipLinear)]
    public void TrilinearRetainsMagnificationAndWrap(SceneTextureFilter mag, Filter expected)
    {
        var sampler = SceneDisplaySampler.Create(new SceneSampler(SceneTextureWrap.ClampToEdge,
            SceneTextureWrap.Repeat, SceneTextureFilter.Nearest, mag), NativeSceneDisplayFiltering.FilteredDistance(1));
        Assert.Equal(expected, sampler.Filter);
        Assert.Equal(float.MaxValue, sampler.MaxLOD);
        Assert.Equal(TextureAddressMode.Clamp, sampler.AddressU);
        Assert.Equal(TextureAddressMode.Wrap, sampler.AddressV);
        Assert.Equal(1u, sampler.MaxAnisotropy);
        Assert.Equal(0, sampler.MipLODBias);
    }

    /// <summary>Only the effective distance policy or an explicit source mip filter exposes the admitted chain.</summary>
    [Theory]
    [InlineData(SceneTextureFilter.Nearest, false, 1)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest, false, 4)]
    [InlineData(SceneTextureFilter.Nearest, true, 4)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest, true, 4)]
    public void VisibleMipCountUsesEffectivePolicyAndDeclaredMipFilter(SceneTextureFilter min, bool filtered,
        int expected)
    {
        var source = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, min, SceneTextureFilter.Linear);
        var effective = filtered ? NativeSceneDisplayFiltering.FilteredDistance(1) : NativeSceneDisplayFiltering.Declared;
        Assert.Equal(expected, SceneDisplaySampler.VisibleMipCount(source, effective, 4));
        Assert.Equal(1, SceneDisplaySampler.VisibleMipCount(source, effective, 1));
    }

    /// <summary>A view cannot expose level zero from an absent or invalid admitted chain.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void VisibleMipCountRejectsUnavailableLevels(int available)
    {
        var source = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneDisplaySampler.VisibleMipCount(source, NativeSceneDisplayFiltering.Declared, available));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneDisplaySampler.VisibleMipCount(source, NativeSceneDisplayFiltering.FilteredDistance(1), available));
    }

    /// <summary>Unsupported numeric policies are refused before native allocation.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    [InlineData(int.MaxValue)]
    public void OutOfRangeDistancePolicyIsRefused(int anisotropy)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneDisplayFiltering.FilteredDistance(anisotropy));
    }
    /// <summary>Hardware anisotropy changes minification while the explicit shader mask preserves nearest magnification.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void AnisotropicDescriptorAndPointRequirementAreExplicit(int maximum)
    {
        var source = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat,
            SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
        var policy = NativeSceneDisplayFiltering.FilteredDistance(maximum);
        var description = SceneDisplaySampler.Create(source, policy);
        Assert.Equal(Filter.Anisotropic, description.Filter);
        Assert.Equal((uint)maximum, description.MaxAnisotropy);
        Assert.Equal(TextureAddressMode.Clamp, description.AddressU);
        Assert.Equal(TextureAddressMode.Mirror, description.AddressV);
        Assert.Equal(float.MaxValue, description.MaxLOD);
        Assert.True(SceneDisplaySampler.RequiresPointMagnification(source, policy));
        Assert.False(SceneDisplaySampler.RequiresPointMagnification(source with { MagFilter = SceneTextureFilter.Linear }, policy));
    }

    /// <summary>Unspecified source intent resolves natively without overwriting or fabricating its authored maximum.</summary>
    [Fact]
    public void DeclaredAnisotropyRetainsNullableSourceAndIndependentViews()
    {
        var source = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
            SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear)
            { Anisotropy = new SceneTextureAnisotropy() };
        Assert.Equal(16, SceneDisplaySampler.ResolveMaximumAnisotropy(source, NativeSceneDisplayFiltering.Declared));
        Assert.Null(source.Anisotropy.Value.Maximum);
        Assert.Equal(Filter.Anisotropic, SceneDisplaySampler.CreateComponentView(source).Filter);
        Assert.Equal(4, SceneDisplaySampler.VisibleMipCount(source, NativeSceneDisplayFiltering.Declared, 4));
        var exact = source with { Anisotropy = new SceneTextureAnisotropy(2) };
        Assert.Equal(2u, SceneDisplaySampler.Create(exact, NativeSceneDisplayFiltering.Declared).MaxAnisotropy);
        Assert.Throws<NotSupportedException>(() => SceneDisplaySampler.Create(
            source with { Anisotropy = new SceneTextureAnisotropy(17) }, NativeSceneDisplayFiltering.Declared));
    }

    /// <summary>Missing typed gather or custom-shader support cannot silently replace authored nearest magnification.</summary>
    [Fact]
    public void MissingPointCapabilityFallsBackOnlyForDisplayOverride()
    {
        var source = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest);
        var requested = NativeSceneDisplayFiltering.FilteredDistance(16);
        var admitted = SceneDisplaySampler.AdmitPointMagnification(source, requested, false);
        Assert.Equal(1, admitted.MaximumAnisotropy);
        Assert.Equal(Filter.MinLinearMagPointMipLinear, SceneDisplaySampler.Create(source, admitted).Filter);
        Assert.Same(requested, SceneDisplaySampler.AdmitPointMagnification(source, requested, true));
        Assert.Throws<NotSupportedException>(() => SceneDisplaySampler.AdmitPointMagnification(
            source with { Anisotropy = new SceneTextureAnisotropy(4) }, requested, false));
        Assert.Throws<NotSupportedException>(() => SceneDisplaySampler.AdmitPointMagnification(
            source with { Anisotropy = new SceneTextureAnisotropy(16) }, NativeSceneDisplayFiltering.Recommended, false));
        Assert.Same(NativeSceneDisplayFiltering.Declared, SceneDisplaySampler.AdmitPointMagnification(
            source, NativeSceneDisplayFiltering.Declared, false));
        Assert.Equal(1, NativeSceneDisplayFiltering.Recommended.MaximumAnisotropy);
    }

    /// <summary>The component view retains every native filter bit and wrap while its view alone limits mip access.</summary>
    [Theory]
    [InlineData(SceneTextureFilter.Nearest, SceneTextureFilter.Nearest, Filter.MinMagMipPoint)]
    [InlineData(SceneTextureFilter.Nearest, SceneTextureFilter.Linear, Filter.MinPointMagLinearMipPoint)]
    [InlineData(SceneTextureFilter.Linear, SceneTextureFilter.Nearest, Filter.MinLinearMagMipPoint)]
    [InlineData(SceneTextureFilter.Linear, SceneTextureFilter.Linear, Filter.MinMagLinearMipPoint)]
    [InlineData(SceneTextureFilter.Automatic, SceneTextureFilter.Automatic, Filter.MinMagLinearMipPoint)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear, SceneTextureFilter.Nearest, Filter.MinMagPointMipLinear)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear, SceneTextureFilter.Linear, Filter.MinPointMagMipLinear)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest, Filter.MinLinearMagPointMipLinear)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear, Filter.MinMagMipLinear)]
    public void ComponentViewRetainsSourceFiltersWithoutSamplerLodClamp(SceneTextureFilter min, SceneTextureFilter mag,
        Filter expectedFilter)
    {
        var source = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat, min, mag);
        var expected = new SamplerDescription
        {
            Filter = expectedFilter,
            AddressU = TextureAddressMode.Clamp,
            AddressV = TextureAddressMode.Mirror,
            AddressW = TextureAddressMode.Clamp,
            MipLODBias = 0,
            MaxAnisotropy = 1,
            ComparisonFunction = ComparisonFunction.Never,
            MinLOD = 0,
            MaxLOD = float.MaxValue
        };
        Assert.Equal(expected, SceneDisplaySampler.CreateComponentView(source));
    }

    /// <summary>One extra descriptor is required exactly when the complete component and display descriptions differ.</summary>
    [Theory]
    [InlineData(SceneTextureFilter.Nearest, SceneTextureFilter.Nearest, false, true)]
    [InlineData(SceneTextureFilter.Nearest, SceneTextureFilter.Linear, false, true)]
    [InlineData(SceneTextureFilter.Linear, SceneTextureFilter.Nearest, false, true)]
    [InlineData(SceneTextureFilter.Linear, SceneTextureFilter.Linear, false, true)]
    [InlineData(SceneTextureFilter.Automatic, SceneTextureFilter.Automatic, false, true)]
    [InlineData(SceneTextureFilter.NearestMipmapNearest, SceneTextureFilter.Linear, false, true)]
    [InlineData(SceneTextureFilter.NearestMipmapLinear, SceneTextureFilter.Nearest, false, true)]
    [InlineData(SceneTextureFilter.LinearMipmapNearest, SceneTextureFilter.Nearest, false, true)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest, false, false)]
    [InlineData(SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Linear, false, false)]
    public void ComponentSamplerSharesOnlyCompleteDeclaredDescription(SceneTextureFilter min, SceneTextureFilter mag,
        bool separateDeclared, bool separateFiltered)
    {
        var source = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat, min, mag);
        Assert.Equal(separateFiltered, SceneDisplaySampler.NeedsDeclaredComponentSampler(source,
            NativeSceneDisplayFiltering.FilteredDistance(1)));
        Assert.Equal(separateDeclared, SceneDisplaySampler.NeedsDeclaredComponentSampler(source,
            NativeSceneDisplayFiltering.Declared));
        var declared = SceneDisplaySampler.Create(source, NativeSceneDisplayFiltering.Declared);
        Assert.Equal(TextureAddressMode.Clamp, declared.AddressU);
        Assert.Equal(TextureAddressMode.Mirror, declared.AddressV);
        Assert.Equal(float.MaxValue, declared.MaxLOD);
    }
}
