// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>How a final code becomes display color.</summary>
public enum ScenePaletteLightOutputKind
{
    /// <summary>A palette index shows the palette's display RGBA8 entry, the state's overrides first.</summary>
    PaletteEntries,

    /// <summary>An x555 code widens each five-bit channel to eight bits as (v &lt;&lt; 3) | (v &gt;&gt; 2).</summary>
    X555Replicated,

    /// <summary>An RGB444 code widens each four-bit channel to eight bits as v x 17.</summary>
    Rgb444Times17
}
