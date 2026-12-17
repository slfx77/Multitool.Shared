using System.Globalization;

namespace Slfx77.Multitool.Core.Playback;

/// <summary>Parses bounded, nonnegative absolute playback positions without floating-point rounding.</summary>
public static class PlaybackPositionParser
{
    /// <summary>Maximum input length, including optional surrounding whitespace.</summary>
    public const int MaximumTextLength = 32;

    /// <summary>Reads seconds, minutes:seconds, or hours:minutes:seconds with an optional decimal fraction.</summary>
    /// <param name="text">ASCII digits with colon separators and up to seven fractional second digits after a period.</param>
    /// <param name="position">
    ///     The exact tick position on success, or zero when the text is invalid or exceeds
    ///     <see cref="TimeSpan.MaxValue" />.
    /// </param>
    /// <returns>
    ///     Whether the bounded text represents a nonnegative elapsed time. Signs, exponent notation, and incomplete
    ///     components are rejected.
    /// </returns>
    public static bool TryParse(ReadOnlySpan<char> text, out TimeSpan position)
    {
        position = TimeSpan.Zero;
        if (text.Length > MaximumTextLength)
        {
            return false;
        }

        text = text.Trim();
        var firstColon = text.IndexOf(':');
        long ticks = 0;
        if (firstColon >= 0)
        {
            if (!TryWhole(text[..firstColon], out var leading))
            {
                return false;
            }

            text = text[(firstColon + 1)..];
            var secondColon = text.IndexOf(':');
            if (secondColon >= 0)
            {
                if (!AddTicks(ref ticks, leading, TimeSpan.TicksPerHour) ||
                    !TryWhole(text[..secondColon], out var minutes) || minutes >= 60 ||
                    !AddTicks(ref ticks, minutes, TimeSpan.TicksPerMinute))
                {
                    return false;
                }

                text = text[(secondColon + 1)..];
            }
            else if (!AddTicks(ref ticks, leading, TimeSpan.TicksPerMinute))
            {
                return false;
            }
        }

        var period = text.IndexOf('.');
        var whole = period >= 0 ? text[..period] : text;
        if (!TryWhole(whole, out var seconds) || (firstColon >= 0 && seconds >= 60) ||
            !AddTicks(ref ticks, seconds, TimeSpan.TicksPerSecond))
        {
            return false;
        }

        if (period >= 0)
        {
            var fraction = text[(period + 1)..];
            if (fraction.Length > 7 || !TryWhole(fraction, out var fractionTicks))
            {
                return false;
            }

            for (var digits = fraction.Length; digits < 7; digits++)
            {
                fractionTicks *= 10;
            }

            if (!AddTicks(ref ticks, fractionTicks, 1))
            {
                return false;
            }
        }

        position = TimeSpan.FromTicks(ticks);
        return true;
    }

    /// <summary>Reads an unsigned integral component using invariant ASCII digits and bounded arithmetic.</summary>
    /// <param name="text">A nonempty sequence of decimal digits.</param>
    /// <param name="value">The parsed value on success, or zero on failure.</param>
    /// <returns>Whether the component fits in a signed 64-bit integer.</returns>
    private static bool TryWhole(ReadOnlySpan<char> text, out long value)
    {
        foreach (var character in text)
        {
            if (character is < '0' or > '9')
            {
                value = 0;
                return false;
            }
        }

        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Adds a nonnegative time component without overflowing the inclusive maximum position.</summary>
    /// <param name="ticks">The accumulated tick count, changed only on success.</param>
    /// <param name="value">The nonnegative integral component.</param>
    /// <param name="multiplier">The positive ticks per component unit.</param>
    /// <returns>Whether the complete accumulated time remains representable.</returns>
    private static bool AddTicks(ref long ticks, long value, long multiplier)
    {
        if (value > (long.MaxValue - ticks) / multiplier)
        {
            return false;
        }

        ticks += value * multiplier;
        return true;
    }
}
