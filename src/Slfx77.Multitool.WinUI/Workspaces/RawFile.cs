// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One file found inside a larger one, such as a texture in a memory dump.</summary>
/// <param name="Offset">Where it starts.</param>
/// <param name="Length">Its size in bytes.</param>
/// <param name="Type">Its short type, for example DDS.</param>
/// <param name="Family">The group its type is listed under, for example Textures.</param>
/// <param name="Name">Its file name, or null when none was found.</param>
/// <param name="CanSave">Whether its bytes can be saved as a file.</param>
public sealed record RawFile(long Offset, long Length, string Type, string Family, string? Name = null, bool CanSave = true)
{
    /// <summary>The last byte's offset.</summary>
    public long End => Offset + Math.Max(0, Length - 1);
}
