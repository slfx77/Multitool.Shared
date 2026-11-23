using System.Globalization;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Retains table ordering for nulls, numeric/enum values, byte sizes, display durations and natural names.</summary>
internal sealed class DisplayValueComparer : IComparer<object?>
{
    /// <summary>The stateless comparison policy shared by table sort passes.</summary>
    public static DisplayValueComparer Instance { get; } = new();

    /// <summary>Orders nulls, classified strings, compatible enums and comparable values.</summary>
    /// <param name="left">The first comparison value.</param>
    /// <param name="right">The second comparison value.</param>
    public int Compare(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }

        if (left == null)
        {
            return -1;
        }

        if (right == null)
        {
            return 1;
        }

        if (left is string leftString && right is string rightString)
        {
            return CompareStrings(leftString, rightString);
        }

        if (left.GetType().IsEnum && right.GetType() == left.GetType())
        {
            return Convert.ToInt64(left, CultureInfo.InvariantCulture)
                .CompareTo(Convert.ToInt64(right, CultureInfo.InvariantCulture));
        }

        if (left is IComparable comparable && left.GetType().IsInstanceOfType(right))
        {
            return comparable.CompareTo(right);
        }

        return CompareStrings(left.ToString() ?? "", right.ToString() ?? "");
    }

    /// <summary>Orders strings by a per-value class, then by natural text or parsed quantity within that class.</summary>
    /// <param name="left">The first comparison value.</param>
    /// <param name="right">The second comparison value.</param>
    /// <remarks>Text precedes byte sizes, which precede durations. Equal quantities remain ties for stable source ordering.</remarks>
    private static int CompareStrings(string left, string right)
    {
        var leftKind = ClassifyString(left, out var leftBytes, out var leftTime);
        var rightKind = ClassifyString(right, out var rightBytes, out var rightTime);
        var kindComparison = leftKind.CompareTo(rightKind);
        if (kindComparison != 0)
        {
            return kindComparison;
        }

        return leftKind switch
        {
            DisplayStringKind.ByteSize => leftBytes.CompareTo(rightBytes),
            DisplayStringKind.Duration => leftTime.CompareTo(rightTime),
            _ => NaturalStringComparer.OrdinalIgnoreCase.Compare(left, right)
        };
    }

    /// <summary>Classifies one string independently of its comparison partner, retaining the existing parsing rules.</summary>
    /// <param name="value">The display value to classify.</param>
    /// <param name="bytes">Receives the original parser's quantity for a byte-size value.</param>
    /// <param name="duration">Receives the original parser's quantity for a duration value.</param>
    /// <returns>The deterministic class for a fixed parsing culture.</returns>
    private static DisplayStringKind ClassifyString(string value, out double bytes, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        if (TryParseByteSize(value, out bytes))
        {
            return DisplayStringKind.ByteSize;
        }

        return TryParseDisplayDuration(value, out duration) ? DisplayStringKind.Duration : DisplayStringKind.Text;
    }

    /// <summary>
    ///     Video durations are displayed as m:ss below one hour and h:mm:ss
    ///     above it. TimeSpan.TryParse interprets a two-part value as h:mm,
    ///     so parse the app's display contract explicitly.
    /// </summary>
    private static bool TryParseDisplayDuration(string value, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        var parts = value.Trim().Split(':');
        if (parts.Length is not (2 or 3))
        {
            return false;
        }

        if (!parts.All(static part => int.TryParse(
                part,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out _)))
        {
            return false;
        }

        var values = parts.Select(static part => int.Parse(
            part,
            NumberStyles.None,
            CultureInfo.InvariantCulture)).ToArray();
        var hours = parts.Length == 3 ? values[0] : 0;
        var minutes = parts.Length == 3 ? values[1] : values[0];
        var seconds = values[^1];
        if (hours < 0 || minutes < 0 || seconds is < 0 or > 59)
        {
            return false;
        }

        if (parts.Length == 3 && minutes > 59)
        {
            return false;
        }

        var totalSeconds = hours * 3600L + minutes * 60L + seconds;
        if (totalSeconds > TimeSpan.MaxValue.TotalSeconds)
        {
            return false;
        }

        duration = TimeSpan.FromSeconds(totalSeconds);
        return true;
    }

    /// <summary>Parses the original B, KB, MB or GB display form using invariant then current-culture numeric fallback.</summary>
    /// <param name="value">The existing row reference or display text.</param>
    /// <param name="bytes">Receives the parsed byte quantity on success.</param>
    private static bool TryParseByteSize(string value, out double bytes)
    {
        bytes = 0;
        var parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            return false;
        }

        var number = parts[0].Replace(",", "", StringComparison.Ordinal);
        if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount)
            && !double.TryParse(number, NumberStyles.Float, CultureInfo.CurrentCulture, out amount))
        {
            return false;
        }

        var multiplier = parts[1].ToUpperInvariant() switch
        {
            "B" => 1d,
            "KB" => 1024d,
            "MB" => 1024d * 1024,
            "GB" => 1024d * 1024 * 1024,
            _ => 0
        };
        if (multiplier <= 0)
        {
            return false;
        }

        bytes = amount * multiplier;
        return true;
    }
}
