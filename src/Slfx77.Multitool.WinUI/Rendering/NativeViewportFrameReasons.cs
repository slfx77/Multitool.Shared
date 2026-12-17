// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Why a native viewport drew one frame; a frame may have both reasons.</summary>
[Flags]
public enum NativeViewportFrameReasons
{
    /// <summary>No reason was recorded, as in a default value.</summary>
    None = 0,

    /// <summary>An explicit invalidation requested the frame: a camera, sample, selection, size or state change.</summary>
    Invalidated = 1,

    /// <summary>The renderer asked for continuous frames, as during animation playback.</summary>
    Continuous = 2
}
