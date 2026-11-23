// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Writes finite numeric fields with explicit round-trip precision for independent package readers.</summary>
internal static class BlenderPackageNumberWriter
{
    /// <summary>Preserves every source bit, including negative zero, without relying on shortest-decimal formatting.</summary>
    /// <param name="writer">The current JSON writer.</param>
    /// <param name="value">The exact stored value; Float32 callers first widen it exactly to Float64.</param>
    /// <param name="format">G9 for original Float32 values or G17 for original Float64 values.</param>
    /// <exception cref="ArgumentException">A nonfinite value cannot be represented by a JSON number.</exception>
    internal static void Write(Utf8JsonWriter writer, double value, ReadOnlySpan<char> format)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentException("Package numbers must be finite.", nameof(value));
        }

        if (BitConverter.DoubleToInt64Bits(value) == long.MinValue)
        {
            // A bare -0 becomes an integer zero in Python and loses its sign before conversion to a float.
            writer.WriteRawValue("-0.0");
            return;
        }

        Span<char> text = stackalloc char[32];
        if (!value.TryFormat(text, out var written, format, CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException("A package number exceeded its fixed formatting buffer.");
        }

        writer.WriteRawValue(text[..written]);
    }
}
