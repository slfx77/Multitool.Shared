namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Compares display strings case-insensitively, treating consecutive ASCII digits as one number.</summary>
/// <remarks>
///     Equal numeric runs defer leading-zero ties until later segments have been compared.
///     Case-only variants compare equally. The algorithm is extracted from NeversoftMultitool.
/// </remarks>
public sealed class NaturalStringComparer : IComparer<string?>
{
    /// <summary>Creates the shared immutable comparer instance.</summary>
    private NaturalStringComparer()
    {
    }

    /// <summary>Gets the comparer that combines natural numeric ordering with invariant case folding.</summary>
    public static NaturalStringComparer OrdinalIgnoreCase { get; } = new();

    /// <summary>Orders nulls first, numeric runs by value and remaining characters without case sensitivity.</summary>
    /// <param name="left">The first display string, or null.</param>
    /// <param name="right">The second display string, or null.</param>
    /// <returns>A negative value, zero or a positive value when the first string precedes, equals or follows the second.</returns>
    public int Compare(string? left, string? right)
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

        var leftIndex = 0;
        var rightIndex = 0;
        while (leftIndex < left.Length && rightIndex < right.Length)
        {
            if (IsAsciiDigit(left[leftIndex]) && IsAsciiDigit(right[rightIndex]))
            {
                var leftStart = leftIndex;
                var rightStart = rightIndex;
                while (leftIndex < left.Length && IsAsciiDigit(left[leftIndex]))
                {
                    leftIndex++;
                }

                while (rightIndex < right.Length && IsAsciiDigit(right[rightIndex]))
                {
                    rightIndex++;
                }

                var leftDigits = left.AsSpan(leftStart, leftIndex - leftStart).TrimStart('0');
                var rightDigits = right.AsSpan(rightStart, rightIndex - rightStart).TrimStart('0');
                var lengthComparison = leftDigits.Length.CompareTo(rightDigits.Length);
                if (lengthComparison != 0)
                {
                    return lengthComparison;
                }

                var digitComparison = leftDigits.CompareTo(rightDigits, StringComparison.Ordinal);
                if (digitComparison != 0)
                {
                    return digitComparison;
                }

                continue;
            }

            var characterComparison = char.ToUpperInvariant(left[leftIndex])
                .CompareTo(char.ToUpperInvariant(right[rightIndex]));
            if (characterComparison != 0)
            {
                return characterComparison;
            }

            leftIndex++;
            rightIndex++;
        }

        if (leftIndex == left.Length && rightIndex != right.Length)
        {
            return -1;
        }

        if (rightIndex == right.Length && leftIndex != left.Length)
        {
            return 1;
        }

        var totalLengthComparison = left.Length.CompareTo(right.Length);
        return totalLengthComparison != 0
            ? totalLengthComparison
            : StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }

    /// <summary>Recognizes the ASCII digits admitted to numeric runs.</summary>
    /// <param name="value">The character being classified.</param>
    /// <returns>True for characters zero through nine; false for all other characters, including other digit scripts.</returns>
    private static bool IsAsciiDigit(char value)
    {
        return value is >= '0' and <= '9';
    }
}
