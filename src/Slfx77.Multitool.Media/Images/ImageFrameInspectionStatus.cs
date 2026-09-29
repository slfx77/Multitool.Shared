// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Explains whether structural image-frame discovery reached its supported container end.</summary>
public enum ImageFrameInspectionStatus
{
    /// <summary>The complete supported frame sequence was structurally inspected.</summary>
    Complete,

    /// <summary>The selectable prefix reaches the caller's frame-count limit.</summary>
    FrameLimit,

    /// <summary>The next frame cannot fit the aggregate decoded-pixel budget.</summary>
    MemoryLimit,

    /// <summary>The layout or its dimensions cannot be represented by bounded indexed decoding.</summary>
    UnsupportedLayout
}
