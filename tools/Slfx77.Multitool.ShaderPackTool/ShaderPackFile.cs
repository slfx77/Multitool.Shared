// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.ShaderPackTool;

/// <summary>Writes one inventory's pack into a folder so that a reader never sees a partial pack.</summary>
/// <remarks>
///     The pack is written under a temporary name in the same folder, flushed to the disk, read back against the
///     inventory as an application would read it, and only then moved over <c>{identifier}.shaderpack</c>. A failure
///     at any step leaves the previous pack as it was and removes the temporary file.
/// </remarks>
internal static class ShaderPackFile
{
    /// <summary>Writes the pack of an inventory into a folder, creating the folder if needed.</summary>
    /// <param name="folder">The output folder, normally beside an executable.</param>
    /// <param name="inventory">The inventory compiled.</param>
    /// <param name="compilers">The identity of each compiler used.</param>
    /// <param name="entries">The bytecode of every permutation by key.</param>
    /// <returns>The full path of the pack written.</returns>
    /// <exception cref="ArgumentException">The folder is blank, or the compilers or keys do not fit the inventory.</exception>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ShaderPackException">The written pack does not read back.</exception>
    /// <exception cref="IOException">The file cannot be written or moved.</exception>
    internal static string Write(string folder, ShaderInventory inventory,
        IEnumerable<ShaderCompilerIdentity> compilers, IReadOnlyDictionary<string, byte[]> entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(inventory);
        var directory = Directory.CreateDirectory(folder).FullName;
        var path = Path.Combine(directory, ShaderInventoryPack.GetFileName(inventory.Identifier));
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ShaderInventoryPack.Write(output, inventory, compilers, entries);
                output.Flush(true);
            }

            ShaderInventoryPack.ReadFile(temporary, inventory);
            File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }

        return path;
    }
}
