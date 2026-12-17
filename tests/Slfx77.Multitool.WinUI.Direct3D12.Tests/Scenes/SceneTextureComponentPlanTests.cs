using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Original-component identity and complete resource-plan controls; no adapter or native allocation is used.</summary>
public sealed class SceneTextureComponentPlanTests
{
    private static readonly int[] ExpectedPackedLengths = [512, 768, 256];

    /// <summary>Aliases follow each actual role's levels rather than counting resource ownership twice.</summary>
    /// <param name="colorMips">The primary resource's complete admitted levels.</param>
    /// <param name="dataMips">A separate data resource's levels, or zero when it shares the primary.</param>
    /// <param name="expected">The independently specified zero-to-two descriptor charge.</param>
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 0, 2)]
    [InlineData(1, 1, 0)]
    [InlineData(2, 1, 1)]
    [InlineData(1, 2, 1)]
    [InlineData(2, 2, 2)]
    public void LevelZeroAliasesRespectSeparateAndSharedRoleChains(int colorMips, int dataMips, int expected)
    {
        var color = Allocation(Level(17), 256, 65536) with { Mips = new SceneTextureMipAllocation[colorMips] };
        SceneTextureAllocation? data = dataMips == 0
            ? null
            : Allocation(Level(29), 256, 65536) with { Mips = new SceneTextureMipAllocation[dataMips] };
        Assert.Equal(expected, new SceneTexturePlan(color, data).LevelZeroViewCount);
    }

    /// <summary>The unchanged primary level supplies components even when a separate data chain exists.</summary>
    [Fact]
    public void OriginalPrimarySharesWithoutAnExtraResource()
    {
        var original = Level(17);
        var primary = Allocation(original, 256, 65536);
        var data = Allocation(Level(29), 512, 65536);
        var plan = new SceneTexturePlan(primary, data).WithComponentLevelZero(original, NeverPreflight);
        Assert.Null(plan.Components);
        Assert.False(plan.ComponentsUseData);
        Assert.Equal(new[] { primary, data }, plan.Allocations);
    }

    /// <summary>A rewritten color chain borrows the unchanged data level, with no duplicate upload.</summary>
    [Fact]
    public void OriginalDataSharesWhenColorWasRewritten()
    {
        var original = Level(17);
        var primary = Allocation(Level(29), 512, 65536);
        var data = Allocation(original, 256, 65536);
        var plan = new SceneTexturePlan(primary, data).WithComponentLevelZero(original, NeverPreflight);
        Assert.Null(plan.Components);
        Assert.True(plan.ComponentsUseData);
        Assert.Equal(new[] { primary, data }, plan.Allocations);
    }

    /// <summary>When both display bases change, all three actual resources are ordered and charged once.</summary>
    [Fact]
    public void BothRewrittenBasesRetainAndChargeOriginalComponents()
    {
        var original = Level(17);
        var primary = Allocation(Level(29), 512, 65536);
        var data = Allocation(Level(41), 768, 131072);
        var calls = 0;
        var plan = new SceneTexturePlan(primary, data).WithComponentLevelZero(original, level =>
        {
            calls++;
            Assert.Same(original, level);
            return Allocation(level, 256, 65536);
        });
        Assert.Equal(1, calls);
        Assert.False(plan.ComponentsUseData);
        var component = Assert.IsType<SceneTextureAllocation>(plan.Components);
        Assert.Same(original, Assert.Single(component.Levels));
        Assert.Equal(new byte[] { 17, 0, 0, 255 }, component.Levels[0].Pixels.ToArray());
        Assert.Equal(new[] { primary, data, component }, plan.Allocations);
        Assert.Equal(262144UL, plan.Allocations.Aggregate(0UL, (sum, item) => checked(sum + item.AllocationBytes)));
        var packed = SceneUploadPacking.PackTextureFootprints(
            plan.Allocations.Select(item => item.UploadBytes).ToArray(),
            TestContext.Current.CancellationToken);
        Assert.Equal(3, packed.Ranges.Count);
        Assert.Equal(ExpectedPackedLengths, packed.Ranges.Select(range => range.Length));
    }

    /// <summary>Equal bytes in different prepared objects do not establish immutable resource identity.</summary>
    [Fact]
    public void EqualContentWithoutIdentityDoesNotShare()
    {
        var original = Level(17);
        var copy = Level(17);
        Assert.Equal(original.Pixels.ToArray(), copy.Pixels.ToArray());
        var plan = new SceneTexturePlan(Allocation(copy, 256, 65536), null)
            .WithComponentLevelZero(original, level => Allocation(level, 256, 65536));
        Assert.NotNull(plan.Components);
        Assert.Equal(2, plan.Allocations.Count());
    }

    /// <summary>A plain shared chain needs no new allocation even without a separate data resource.</summary>
    [Fact]
    public void OneUnchangedResourceServesAllViews()
    {
        var original = Level(17);
        var primary = Allocation(original, 256, 65536);
        var plan = new SceneTexturePlan(primary, null).WithComponentLevelZero(original, NeverPreflight);
        Assert.Equal(primary, Assert.Single(plan.Allocations));
        Assert.Null(plan.Components);
    }

    /// <summary>A foreign image, a different level object, or a multilevel component allocation is refused.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void PreflightCannotSubstituteComponentIdentity(int fault)
    {
        var original = Level(17);
        var plan = new SceneTexturePlan(Allocation(Level(29), 256, 65536), null);
        Assert.Throws<InvalidOperationException>(() => plan.WithComponentLevelZero(original, level =>
        {
            var result = Allocation(level, 256, 65536);
            return fault switch
            {
                0 => result with { ImageIndex = 8 },
                1 => result with { Levels = new[] { Level(17) } },
                _ => result with { Levels = new[] { level, level } }
            };
        }));
    }

    /// <summary>An original level with different dimensions cannot be attached to the image plan.</summary>
    [Fact]
    public void ForeignDimensionsAreRejectedBeforePreflight()
    {
        var plan = new SceneTexturePlan(Allocation(Level(29), 256, 65536), null);
        var foreign = new SceneTextureLevel(new DecodedImage(2, 1, new byte[8]));
        Assert.Throws<InvalidOperationException>(() => plan.WithComponentLevelZero(foreign, NeverPreflight));
    }

    /// <summary>Required inputs are checked even when the primary level could otherwise be shared.</summary>
    [Fact]
    public void MissingOriginalOrPreflightIsRejected()
    {
        var original = Level(17);
        var plan = new SceneTexturePlan(Allocation(original, 256, 65536), null);
        Assert.Throws<ArgumentNullException>(() => plan.WithComponentLevelZero(null!, NeverPreflight));
        Assert.Throws<ArgumentNullException>(() => plan.WithComponentLevelZero(original, null!));
    }

    /// <summary>Builds immutable literal pixels independent of the display generator.</summary>
    private static SceneTextureLevel Level(byte red)
    {
        return new SceneTextureLevel(new DecodedImage(1, 1, new byte[] { red, 0, 0, 255 }));
    }

    /// <summary>Supplies explicit planning-only charges without querying an adapter.</summary>
    private static SceneTextureAllocation Allocation(SceneTextureLevel level, int upload, ulong allocation)
    {
        return new SceneTextureAllocation(7, [level], default, [], upload, 0, allocation);
    }

    /// <summary>Fails the test if a resource-sharing path requests an extra allocation.</summary>
    private static SceneTextureAllocation NeverPreflight(SceneTextureLevel _)
    {
        throw new InvalidOperationException("An unchanged component source must be shared.");
    }
}
