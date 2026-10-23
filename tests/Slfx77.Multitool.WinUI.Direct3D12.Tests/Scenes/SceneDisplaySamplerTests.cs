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

    /// <summary>Unimplemented anisotropy is refused instead of silently changing point magnification.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(16)]
    [InlineData(int.MaxValue)]
    public void OnlyImplementedTrilinearPolicyIsAdmitted(int anisotropy)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneDisplayFiltering.FilteredDistance(anisotropy));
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
