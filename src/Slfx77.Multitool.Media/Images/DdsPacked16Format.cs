// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Identifies the exact packed legacy DDS masks without converting the original sixteen-bit pixels.</summary>
public enum DdsPacked16Format
{
    /// <summary>Five-bit blue/green/red components and one high alpha bit.</summary>
    Argb1555,

    /// <summary>Five-bit blue/red components and six-bit green, without alpha.</summary>
    Rgb565,

    /// <summary>Four-bit blue/green/red components and four high alpha bits.</summary>
    Argb4444
}
