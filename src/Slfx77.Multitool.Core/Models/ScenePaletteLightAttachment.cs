// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Where a palette light sits.</summary>
public enum ScenePaletteLightAttachment
{
    /// <summary>At its engine-frame position.</summary>
    Fixed,

    /// <summary>At the uncorrected eye plus its position, read as an engine-frame offset.</summary>
    Eye
}
