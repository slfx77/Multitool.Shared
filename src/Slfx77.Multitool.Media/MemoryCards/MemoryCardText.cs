using System.Text;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>Decodes the text and names on a card.</summary>
internal static class MemoryCardText
{
    private static readonly Encoding ShiftJis = CodePagesEncodingProvider.Instance.GetEncoding(932)
                                                ?? throw new NotSupportedException("The Shift-JIS encoding is unavailable.");

    /// <summary>Decodes a zero-ended Shift-JIS title. Full-width letters, which most games use, become ordinary ones.</summary>
    internal static string Title(ReadOnlySpan<byte> field) =>
        ShiftJis.GetString(UntilZero(field)).Normalize(NormalizationForm.FormKC).Trim();

    /// <summary>Decodes a zero-ended file name. A byte outside ASCII is kept as the character of the same value.</summary>
    internal static string Name(ReadOnlySpan<byte> field) => Encoding.Latin1.GetString(UntilZero(field));

    private static ReadOnlySpan<byte> UntilZero(ReadOnlySpan<byte> field)
    {
        var end = field.IndexOf((byte)0);
        return end < 0 ? field : field[..end];
    }
}
