// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Validates portable pass declarations before any native command list or resource is required.</summary>
public sealed class ShaderPassPlanTests
{
    /// <summary>Preserves caller order and exact names while rejecting names outside the compiled pass domain.</summary>
    [Fact]
    public void NamesRemainCallerOrderedAndIndicesAreBounded()
    {
        var plan = new ShaderPassPlan([new ShaderPassResource(0, 0, ResourceStates.Common)],
        [
            new ShaderPassDefinition("second alphabetically", [new ShaderPassUse(0, ResourceStates.CopySource)], []),
            new ShaderPassDefinition("first alphabetically", [new ShaderPassUse(0, ResourceStates.CopySource)],
                ["second alphabetically"])
        ]);
        Assert.Equal(2, plan.PassCount);
        Assert.Equal("second alphabetically", plan.GetPassName(0));
        Assert.Equal("first alphabetically", plan.GetPassName(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => plan.GetPassName(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => plan.GetPassName(2));
    }

    /// <summary>Rejects empty or whitespace names before they can become ambiguous dependency keys.</summary>
    /// <param name="name">A missing or blank workflow-local pass name.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" \t")]
    [InlineData(null)]
    public void BlankPassNamesAreRejected(string? name)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common)],
            [new ShaderPassDefinition(name!, [new ShaderPassUse(0, ResourceStates.CopySource)], [])]));
    }

    /// <summary>Rejects duplicate pass names instead of choosing one dependency target implicitly.</summary>
    [Fact]
    public void DuplicatePassNamesAreRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common)],
            [
                new ShaderPassDefinition("copy", [new ShaderPassUse(0, ResourceStates.CopySource)], []),
                new ShaderPassDefinition("copy", [new ShaderPassUse(0, ResourceStates.CopySource)], [])
            ]));
    }

    /// <summary>Rejects self, missing, repeated and forward dependencies without silently sorting the submitted passes.</summary>
    /// <param name="kind">The invalid dependency shape.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void InvalidDependenciesAreRejected(int kind)
    {
        string[] firstDependencies = kind switch
        {
            0 => ["first"],
            1 => ["missing"],
            3 => ["second"],
            _ => []
        };
        string[] secondDependencies = kind == 2 ? ["first", "first"] : ["first"];
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common)],
            [
                new ShaderPassDefinition("first", [new ShaderPassUse(0, ResourceStates.CopySource)], firstDependencies),
                new ShaderPassDefinition("second", [new ShaderPassUse(0, ResourceStates.CopySource)],
                    secondDependencies)
            ]));
    }

    /// <summary>Rejects duplicate declarations of one physical subresource even when their resting states agree.</summary>
    [Fact]
    public void DuplicateSubresourceDeclarationsAreRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common), new ShaderPassResource(0, 0, ResourceStates.Common)],
            [new ShaderPassDefinition("copy", [new ShaderPassUse(0, ResourceStates.CopySource)], [])]));
    }

    /// <summary>Rejects repeated use entries instead of silently merging conflicting resource declarations.</summary>
    [Fact]
    public void DuplicateUsesAreRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common)],
            [
                new ShaderPassDefinition("copy",
                    [new ShaderPassUse(0, ResourceStates.CopySource), new ShaderPassUse(0, ResourceStates.CopySource)],
                    [])
            ]));
    }

    /// <summary>Rejects use indices outside the flattened declared subresource list.</summary>
    /// <param name="index">The negative or past-end declared subresource index.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void InvalidUseIndicesAreRejected(int index)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common)],
            [new ShaderPassDefinition("copy", [new ShaderPassUse(index, ResourceStates.CopySource)], [])]));
    }

    /// <summary>Rejects read/write combinations, multiple writers and unknown state bits in both baselines and uses.</summary>
    /// <param name="kind">The unsupported resource-state combination.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void IllegalStatesAreRejected(int kind)
    {
        var state = kind switch
        {
            0 => ResourceStates.UnorderedAccess | ResourceStates.CopySource,
            1 => ResourceStates.UnorderedAccess | ResourceStates.RenderTarget,
            _ => unchecked((ResourceStates)0x80000000)
        };
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common)],
            [new ShaderPassDefinition("invalid use", [new ShaderPassUse(0, state)], [])]));
        Assert.ThrowsAny<ArgumentException>(() => new ShaderPassPlan([new ShaderPassResource(0, 0, state)],
            [new ShaderPassDefinition("invalid baseline", [new ShaderPassUse(0, ResourceStates.CopySource)], [])]));
    }

    /// <summary>Admits combined read-only states and independent mips of the same physical resource.</summary>
    [Fact]
    public void ReadOnlyCombinationsAndDistinctMipsAreSupported()
    {
        var reads = ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource |
                    ResourceStates.CopySource;
        var plan = new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common), new ShaderPassResource(0, 1, ResourceStates.Common)],
            [
                new ShaderPassDefinition("read both",
                    [new ShaderPassUse(0, reads), new ShaderPassUse(1, ResourceStates.CopySource)], [])
            ]);
        Assert.Equal(1, plan.PassCount);
        Assert.Equal("read both", plan.GetPassName(0));
    }

    /// <summary>
    ///     Copies caller-owned pass and dependency arrays instead of retaining a mutable navigation or execution
    ///     declaration.
    /// </summary>
    [Fact]
    public void CallerMutationDoesNotRenameCompiledPasses()
    {
        ShaderPassUse[] uses = [new(0, ResourceStates.CopySource)];
        string[] dependencies = ["first"];
        ShaderPassDefinition[] passes = [new("first", uses, []), new("second", uses, dependencies)];
        ShaderPassResource[] resources = [new(0, 0, ResourceStates.Common)];
        var plan = new ShaderPassPlan(resources, passes);
        resources[0] = new ShaderPassResource(-1, uint.MaxValue, unchecked((ResourceStates)0x80000000));
        uses[0] = new ShaderPassUse(-1, ResourceStates.RenderTarget | ResourceStates.CopySource);
        dependencies[0] = "missing";
        passes[0] = new ShaderPassDefinition("changed", [], []);
        Assert.Equal("first", plan.GetPassName(0));
        Assert.Equal("second", plan.GetPassName(1));
    }
}
