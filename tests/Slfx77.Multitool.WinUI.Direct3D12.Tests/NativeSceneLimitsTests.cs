using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins independent scene and inspection allocation allowances to their corresponding renderer budgets.</summary>
/// <remarks>
///     The public type takes geometry, texture and depth byte allowances and hands the renderer a
///     <c>SceneRenderBudget</c> carrying the same three. All three are <c>ulong</c> and positional, so
///     transposing two compiles cleanly and silently enforces the wrong ceiling on each - a texture
///     budget applied to geometry would refuse or admit the wrong allocations with no type error
///     anywhere to catch it.
/// </remarks>
public sealed class NativeSceneLimitsTests
{
    /// <summary>Distinct explicit allowances reach their corresponding renderer fields.</summary>
    [Fact]
    public void EachAllowanceReachesItsOwnBudgetField()
    {
        // Distinct values ensure that swapping any two independently enforced budgets changes the result.
        var limits = new NativeSceneLimits(geometryBytes: 11, textureBytes: 22, depthBytes: 33,
            inspectionBytes: 44, presentedNormalBytes: 55, transmissionBytes: 66, multisampleColorBytes: 77);

        Assert.Equal(11ul, limits.GeometryBytes);
        Assert.Equal(22ul, limits.TextureBytes);
        Assert.Equal(33ul, limits.DepthBytes);
        Assert.Equal(44ul, limits.InspectionBytes);
        Assert.Equal(55L, limits.PresentedNormalBytes);
        Assert.Equal(66ul, limits.TransmissionBytes);
        Assert.Equal(77ul, limits.MultisampleColorBytes);

        var budget = limits.Budget;
        Assert.Equal(11ul, budget.GeometryBytes);
        Assert.Equal(22ul, budget.TextureBytes);
        Assert.Equal(33ul, budget.DepthBytes);
        Assert.Equal(44ul, budget.InspectionBytes);
        Assert.Equal(55L, budget.PresentedNormalBytes);
        Assert.Equal(66ul, budget.TransmissionBytes);
        Assert.Equal(77ul, budget.MultisampleColorBytes);
    }

    /// <summary>Zero disables each allocation while three-argument callers retain bounded inspection and transmission defaults.</summary>
    [Fact]
    public void ZeroIsAdmittedAsAnAllowanceThatPermitsNothing()
    {
        // The constructor documents zero as "permits no geometry allocation" rather than as unset,
        // so it must not be treated as absent or replaced with a default.
        Assert.Equal(0ul, new NativeSceneLimits(0, 0, 0).Budget.GeometryBytes);
        Assert.Equal(0ul, new NativeSceneLimits(0, 0, 0, 0).Budget.InspectionBytes);
        Assert.Equal(8UL * 1024 * 1024, new NativeSceneLimits(0, 0, 0).Budget.InspectionBytes);
        Assert.Equal(0ul, new NativeSceneLimits(1, 2, 3, transmissionBytes: 0).Budget.TransmissionBytes);
        Assert.Equal(256UL * 1024 * 1024, new NativeSceneLimits(0, 0, 0).Budget.TransmissionBytes);
        Assert.Equal(0ul, new NativeSceneLimits(1, 2, 3, multisampleColorBytes: 0).Budget.MultisampleColorBytes);
        Assert.Equal(320UL * 1024 * 1024, new NativeSceneLimits(0, 0, 0).Budget.MultisampleColorBytes);
    }

    /// <summary>Payload limits retain their unsigned width without narrowing or transposition.</summary>
    [Fact]
    public void TheFullUnsignedRangeSurvivesWithoutNarrowing()
    {
        // A budget held as long or int would wrap here; these are deliberately ulong.
        var limits = new NativeSceneLimits(ulong.MaxValue, ulong.MaxValue - 1, ulong.MaxValue - 2,
            transmissionBytes: ulong.MaxValue - 3, multisampleColorBytes: ulong.MaxValue - 4);

        Assert.Equal(ulong.MaxValue, limits.Budget.GeometryBytes);
        Assert.Equal(ulong.MaxValue - 1, limits.Budget.TextureBytes);
        Assert.Equal(ulong.MaxValue - 2, limits.Budget.DepthBytes);
        Assert.Equal(ulong.MaxValue - 3, limits.Budget.TransmissionBytes);
        Assert.Equal(ulong.MaxValue - 4, limits.Budget.MultisampleColorBytes);
    }
}
