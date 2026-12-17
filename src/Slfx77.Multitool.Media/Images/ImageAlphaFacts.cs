// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Records measured transparency in straight-alpha pixels rather than a format's declared alpha channel.</summary>
/// <param name="HasTransparency">Whether at least one pixel has alpha below 255.</param>
/// <param name="HasSoftAlpha">Whether at least one pixel has alpha strictly between zero and 255.</param>
public readonly record struct ImageAlphaFacts(bool HasTransparency, bool HasSoftAlpha);
