// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Writes a file size in the unit it reads best in, the same way on every page.</summary>
public static class SizeText
{
    private const double Unit = 1024;

    /// <summary>The size in bytes, KB, MB or GB, counted in steps of 1,024.</summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <param name="catalog">The window's texts and number format.</param>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The size is negative.</exception>
    public static string Format(long bytes, IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        return bytes switch
        {
            < 1 << 10 => catalog.Format("Size.Bytes", bytes),
            < 1 << 20 => catalog.Format("Size.Kilobytes", bytes / Unit),
            < 1 << 30 => catalog.Format("Size.Megabytes", bytes / (Unit * Unit)),
            _ => catalog.Format("Size.Gigabytes", bytes / (Unit * Unit * Unit))
        };
    }
}
