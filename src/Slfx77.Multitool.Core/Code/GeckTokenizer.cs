// SPDX-License-Identifier: 0BSD
using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Slfx77.Multitool.Core.Code;

/// <summary>Colors Bethesda script source by the place of each word in its line.</summary>
internal static partial class GeckTokenizer
{
    private static readonly FrozenSet<string> Keywords = new[]
    {
        "scn", "scriptname", "begin", "end", "if", "elseif", "else", "endif", "set", "to", "return"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> Types = new[] { "short", "int", "long", "float", "ref", "reference" }
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> Selves = new[] { "player", "playerref", "getself" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    internal static IReadOnlyList<CodeToken> Tokenize(string text, Func<string, bool>? isReference)
    {
        var declared = Declarations().Matches(text).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tokens = new CodeTokenList();
        // Previous: the last word or sign of this line. Command: the next bare word is a command, not an argument.
        // Target: between Set and To, where a name is the variable being set.
        string previous = string.Empty;
        bool command = true, member = false, target = false;
        foreach (Match match in Pieces().Matches(text))
        {
            string piece = match.Value;
            if (match.Groups["space"].Success)
            {
                tokens.Add(match.Index, match.Length, CodeTokenKind.Text);
                if (!piece.Contains('\n', StringComparison.Ordinal))
                {
                    continue;
                }
                previous = string.Empty;
                (command, member, target) = (true, false, false);
                continue;
            }
            if (match.Groups["sign"].Success)
            {
                member = piece == ".";
                tokens.Add(match.Index, match.Length, member ? CodeTokenKind.Text : CodeTokenKind.Operator);
                if (piece is not ("." or ")"))
                {
                    command = true;
                }
                previous = piece;
                continue;
            }
            var kind = match.Groups["comment"].Success ? CodeTokenKind.Comment
                : match.Groups["string"].Success ? CodeTokenKind.String
                : match.Groups["number"].Success ? CodeTokenKind.Number
                : Word(piece);
            tokens.Add(match.Index, match.Length, kind);
            member = false;
            previous = piece;
        }
        return tokens.Tokens;

        CodeTokenKind Word(string word)
        {
            if (Keywords.Contains(word))
            {
                command = !Is(word, "begin") && !Is(word, "scn") && !Is(word, "scriptname");
                target = Is(word, "set");
                return CodeTokenKind.Keyword;
            }
            bool calls = command;
            command = false;
            if (Types.Contains(word) || Is(previous, "begin") || Is(previous, "scn") || Is(previous, "scriptname"))
            {
                return CodeTokenKind.Type;
            }
            if (member)
            {
                return target || declared.Contains(word) || Prefixed().IsMatch(word) ? CodeTokenKind.Variable : CodeTokenKind.Command;
            }
            if (declared.Contains(word))
            {
                return CodeTokenKind.Variable;
            }
            if (Selves.Contains(word) || isReference?.Invoke(word) == true)
            {
                return CodeTokenKind.Reference;
            }
            if (Is(previous, "set"))
            {
                return CodeTokenKind.Variable;
            }
            return calls ? CodeTokenKind.Command : CodeTokenKind.Argument;
        }
    }

    private static bool Is(string word, string other) => word.Equals(other, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^[ \t]*(?:short|int|long|float|ref|reference)[ \t]+(\w+)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Declarations();

    [GeneratedRegex("""(?<comment>;[^\r\n]*)|(?<string>"[^"\r\n]*"?)|(?<number>\d+(?:\.\d+)?(?![\w.]))|(?<word>\w+)|(?<space>\s+)|(?<sign>.)""", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Pieces();

    // The editor's own naming habit for variables: bDone, iCount, fTimer.
    [GeneratedRegex("^[bfnis][A-Z]", RegexOptions.CultureInvariant)]
    private static partial Regex Prefixed();
}
