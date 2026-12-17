// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>What changed a map's selection, so hosts can avoid echoing their own requests back.</summary>
public enum MapSelectionOrigin
{
    /// <summary>A click on the map; repeated clicks on overlapping markers cycle through them.</summary>
    Click,

    /// <summary>A host call to <see cref="MapPreviewControl.Select" /> or a restored focus.</summary>
    Programmatic,

    /// <summary>The inspection panel's Back command restored the previous selection.</summary>
    Back,

    /// <summary>The inspection panel's Clear command cleared the selection.</summary>
    Clear,

    /// <summary>A new document, a cleared map or a layer checklist change discarded the selection.</summary>
    Reset
}
