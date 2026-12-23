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
///     written here passes the application's fingerprint check. An application's own inventory reaches the tool through
///     a work list (<see cref="ShaderInventoryWorkList" />).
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

    /// <summary>Reads the inventory an application wrote for this build.</summary>
    /// <param name="path">The work list, named after its inventory's identifier.</param>
    /// <returns>The inventory.</returns>
    /// <exception cref="InvalidDataException">The file is damaged, or holds an inventory of another name.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    internal static ShaderInventory ReadWorkList(string path)
    {
        using var input = File.OpenRead(path);
        var inventory = ShaderInventoryWorkList.Read(input);
        return string.Equals(Path.GetFileNameWithoutExtension(path), inventory.Identifier, StringComparison.Ordinal)
            ? inventory
            : throw new InvalidDataException(
                $"The file holds the inventory '{inventory.Identifier}', and its pack takes the file's name.");
    }
}
