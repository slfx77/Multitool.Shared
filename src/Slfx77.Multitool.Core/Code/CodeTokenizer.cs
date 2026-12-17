// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Code;

/// <summary>Splits a script into colored pieces. The pieces cover the whole text in order, so joining them gives the text back.</summary>
public static class CodeTokenizer
{
    /// <summary>Splits a text.</summary>
    /// <param name="text">The text, with any line endings.</param>
    /// <param name="language">Its language.</param>
    /// <param name="isReference">Whether a word names a record, or null when nothing links.</param>
    /// <returns>The pieces in order, without gaps.</returns>
    public static IReadOnlyList<CodeToken> Tokenize(string text, CodeLanguage language, Func<string, bool>? isReference = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        return language switch
        {
            CodeLanguage.Geck => GeckTokenizer.Tokenize(text, isReference),
            CodeLanguage.Papyrus => PapyrusTokenizer.Tokenize(text, listing: false, isReference),
            CodeLanguage.PapyrusListing => PapyrusTokenizer.Tokenize(text, listing: true, isReference),
            _ => text.Length == 0 ? [] : [new CodeToken(0, text.Length, CodeTokenKind.Text)]
        };
    }
}
