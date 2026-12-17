// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.NativeRendering.Sample;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.ShaderPackTool;

/// <summary>The inventories the tool can pack, by identifier.</summary>
/// <remarks>
///     Shared's <c>neutral</c> set, which every drawing application ships, and the development gallery's and sample's
///     sets. Each is created over texts compiled into this tool from the same files the applications compile, so a pack
///     written here passes the application's fingerprint check. A consumer's own inventory reaches the tool through the
///     work list of design 3.2 step 1, which RC1 does not have yet.
/// </remarks>
internal static class KnownShaderInventories
{
    /// <summary>Gets every identifier the tool knows, in a fixed order.</summary>
    internal static IReadOnlyList<string> Identifiers { get; } =
    [
        SceneShaderCompiler.InventoryIdentifier, ComponentProbeShaders.InventoryIdentifier,
        SampleShaders.InventoryIdentifier
    ];

    /// <summary>Finds an inventory by its identifier.</summary>
    /// <param name="identifier">The identifier, such as <c>neutral</c>.</param>
    /// <param name="inventory">The inventory, or null when the tool does not know the identifier.</param>
    /// <returns>True when the tool knows the identifier.</returns>
    internal static bool TryGet(string identifier, [NotNullWhen(true)] out ShaderInventory? inventory)
    {
        inventory = identifier switch
        {
            SceneShaderCompiler.InventoryIdentifier => SceneShaderCompiler.Inventory,
            ComponentProbeShaders.InventoryIdentifier => ComponentProbeShaders.Inventory,
            SampleShaders.InventoryIdentifier => SampleShaders.Inventory,
            _ => null
        };
        return inventory is not null;
    }
}
