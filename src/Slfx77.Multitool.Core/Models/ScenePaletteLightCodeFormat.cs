// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The color code a ColorCodes table holds.</summary>
public enum ScenePaletteLightCodeFormat
{
    /// <summary>Five bits each of red (bits 10 to 14), green (5 to 9) and blue (0 to 4).</summary>
    X555,

    /// <summary>Four bits each of red (bits 8 to 11), green (4 to 7) and blue (0 to 3).</summary>
    Rgb444
}
