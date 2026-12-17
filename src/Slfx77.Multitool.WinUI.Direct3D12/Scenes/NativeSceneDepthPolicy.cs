// SPDX-License-Identifier: 0BSD

using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Validates immutable scene depth storage before allocation, source acquisition or cache lookup.</summary>
internal static class NativeSceneDepthPolicy
{
    /// <summary>Returns the typed resource, depth-view and pipeline format for an admitted declaration.</summary>
    /// <param name="format">The scene's immutable depth representation.</param>
    /// <returns>The exact format used by both color-pass and integer-inspection depth targets.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The declaration is unknown.</exception>
    internal static Format TargetFormat(NativeSceneDepthFormat format)
    {
        return format switch
        {
            NativeSceneDepthFormat.D32Float => Format.D32_Float,
            NativeSceneDepthFormat.D24UnormS8 => Format.D24_UNorm_S8_UInt,
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }

    /// <summary>Rejects a capture whose depth declaration differs from the acquired scene.</summary>
    /// <param name="source">The representation retained by the prepared scene.</param>
    /// <param name="requested">The representation in the requested output and cache identity.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either declaration is unknown.</exception>
    /// <exception cref="ArgumentException">The valid declarations differ.</exception>
    internal static void ValidateMatch(NativeSceneDepthFormat source, NativeSceneDepthFormat requested)
    {
        _ = TargetFormat(source);
        _ = TargetFormat(requested);
        if (source != requested)
        {
            throw new ArgumentException("The capture depth format does not match its acquired scene.",
                nameof(requested));
        }
    }
}
