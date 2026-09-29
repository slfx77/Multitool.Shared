// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Supplies independently encoded animation bytes for normalization compatibility tests.</summary>
internal static class ImageNormalizationFixture
{
    /// <summary>Builds a one-pixel red frame followed by a one-pixel blue frame, using explicit two-color GIF LZW codes.</summary>
    /// <returns>An owned two-frame GIF with no external palette or file dependencies.</returns>
    internal static byte[] TwoFrameGif()
    {
        return
        [
            71, 73, 70, 56, 57, 97, 1, 0, 1, 0, 128, 0, 0, 255, 0, 0, 0, 0, 255,
            44, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 68, 1, 0,
            44, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 76, 1, 0, 59
        ];
    }
}
