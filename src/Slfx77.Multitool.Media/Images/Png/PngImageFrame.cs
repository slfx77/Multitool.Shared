// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Owns one complete straight-alpha canvas and the source frame's unrounded animation controls.</summary>
internal sealed class PngImageFrame
{
    /// <summary>Gets independently owned RGBA8 or little-endian RGBA16 canvas samples.</summary>
    internal byte[] Pixels { get; init; } = [];

    /// <summary>Gets the original delay numerator, including zero.</summary>
    internal ushort DelayNumerator { get; init; }

    /// <summary>Gets the original delay denominator; zero retains PNG's implicit denominator of 100.</summary>
    internal ushort DelayDenominator { get; init; }

    /// <summary>Gets the authored disposal operation, before the first-frame PREVIOUS fallback.</summary>
    internal byte DisposalMethod { get; init; }

    /// <summary>Gets the authored blend operation; Pixels already contains the composited canvas.</summary>
    internal byte BlendMethod { get; init; }
}
