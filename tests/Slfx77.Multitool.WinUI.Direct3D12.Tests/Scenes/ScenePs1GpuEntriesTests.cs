// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     The program each PS1 GPU surface kind draws with, which the route and the WARP harness both take from
///     <see cref="ScenePs1GpuEntries" />. Its pack lookups are held to the inventory by
///     <see cref="NeutralShaderPackTests.EveryCallSiteLookupNamesTheEntryOfItsFormerCompile" />, whose requests ask
///     through <see cref="ScenePs1GpuEntries.Bytecode" /> as the route does.
/// </summary>
public sealed class ScenePs1GpuEntriesTests
{
    /// <summary>
    ///     A packet surface draws P2's program and a Display surface the v6 port, entry by entry; every entry is one the
    ///     neutral inventory holds under that program, the display entries without a definition.
    /// </summary>
    [Fact]
    public void EachKindDrawsWithItsOwnProgram()
    {
        Assert.Equal(("Slfx77.Multitool.WinUI.Direct3D12.Scenes.ScenePs1Gpu.hlsl", "VSPs1Gpu", "VSPs1GpuCorner",
                "PSPs1GpuColor", "PSPs1GpuInspection"),
            ScenePs1GpuEntries.For(ScenePs1GpuSurfaceKind.Packet));
        Assert.Equal(("Slfx77.Multitool.WinUI.Direct3D12.Scenes.ScenePs1GpuDisplay.hlsl", "VSPs1GpuDisplay",
                "VSPs1GpuDisplayCorner", "PSPs1GpuDisplay", "PSPs1GpuDisplayInspection"),
            ScenePs1GpuEntries.For(ScenePs1GpuSurfaceKind.Display));

        var inventory = NeutralShaderCheckout.CreateInventory();
        foreach (var kind in (ScenePs1GpuSurfaceKind[])[ScenePs1GpuSurfaceKind.Packet, ScenePs1GpuSurfaceKind.Display])
        {
            var entries = ScenePs1GpuEntries.For(kind);
            foreach (var entry in (string[])[entries.Vertex, entries.CornerVertex, entries.Color, entries.Inspection])
            {
                var held = inventory.Permutations
                    .Where(permutation => permutation.SourceName == entries.Resource && permutation.EntryPoint == entry)
                    .ToArray();
                Assert.NotEmpty(held);
                Assert.True(kind == ScenePs1GpuSurfaceKind.Packet || held.All(static permutation =>
                    permutation.Definitions.Count == 0), $"Display entry {entry} takes a definition.");
            }
        }
    }

    /// <summary>An undefined kind names no program.</summary>
    [Fact]
    public void AnUndefinedKindIsRefused()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScenePs1GpuEntries.For((ScenePs1GpuSurfaceKind)2));

        Assert.Equal("kind", refusal.ParamName);
    }
}
