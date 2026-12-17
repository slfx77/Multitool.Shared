// SPDX-License-Identifier: 0BSD
using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Slfx77.Multitool.Core.Code;

/// <summary>Colors Papyrus source and the listing of a compiled script.</summary>
internal static partial class PapyrusTokenizer
{
    private static readonly FrozenSet<string> Keywords = new[]
    {
        "scriptname", "extends", "import", "property", "endproperty", "auto", "autoreadonly", "function", "endfunction", "event",
        "endevent", "state", "endstate", "if", "elseif", "else", "endif", "while", "endwhile", "return", "new", "as", "native", "global",
        "conditional", "hidden", "true", "false", "none", "self", "parent"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> Types = new[] { "int", "float", "bool", "string" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    internal static IReadOnlyList<CodeToken> Tokenize(string text, bool listing, Func<string, bool>? isReference)
    {
        var tokens = new CodeTokenList();
        var pieces = Pieces().Matches(text);
        string previous = string.Empty;
        bool first = true;
        for (int i = 0; i < pieces.Count; i++)
        {
            var match = pieces[i];
            string piece = match.Value;
            if (match.Groups["space"].Success)
            {
                tokens.Add(match.Index, match.Length, CodeTokenKind.Text);
                if (piece.Contains('\n', StringComparison.Ordinal))
                {
                    (previous, first) = (string.Empty, true);
                }
                continue;
            }
            string next = Next(pieces, i);
            if (match.Groups["comment"].Success)
            {
                tokens.Add(match.Index, match.Length, CodeTokenKind.Comment);
            }
            else if (match.Groups["string"].Success)
            {
                tokens.Add(match.Index, match.Length, CodeTokenKind.String);
            }
            else if (match.Groups["number"].Success)
            {
                tokens.Add(match.Index, match.Length, CodeTokenKind.Number);
            }
            else if (match.Groups["member"].Success)
            {
                if (listing)
                {
                    tokens.Add(match.Index, match.Length, first ? CodeTokenKind.Keyword : CodeTokenKind.Text);
                }
                else
                {
                    tokens.Add(match.Index, 1, CodeTokenKind.Operator);
                    tokens.Add(match.Index + 1, match.Length - 1, next == "(" ? CodeTokenKind.Command : CodeTokenKind.Argument);
                }
                previous = piece;
            }
            else if (match.Groups["word"].Success)
            {
                tokens.Add(match.Index, match.Length, listing ? Listed(piece, previous) : Word(piece, previous, next, isReference));
                previous = piece;
            }
            else
            {
                tokens.Add(match.Index, match.Length, CodeTokenKind.Operator);
            }
            first = false;
        }
        return tokens.Tokens;
    }

    private static string Next(MatchCollection pieces, int index)
    {
        for (int i = index + 1; i < pieces.Count; i++)
        {
            if (!pieces[i].Groups["space"].Success)
            {
                return pieces[i].Value;
            }
            if (pieces[i].Value.Contains('\n', StringComparison.Ordinal))
            {
                break;
            }
        }
        return string.Empty;
    }

    private static CodeTokenKind Word(string word, string previous, string next, Func<string, bool>? isReference)
    {
        if (Keywords.Contains(word))
        {
            return CodeTokenKind.Keyword;
        }
        if (Types.Contains(word) || IsAny(previous, "scriptname", "extends", "as", "new") || IsAny(next, "property", "function"))
        {
            return CodeTokenKind.Type;
        }
        if (next == "(")
        {
            return CodeTokenKind.Command;
        }
        if (IsAny(previous, "property") || word.StartsWith("::", StringComparison.Ordinal))
        {
            return CodeTokenKind.Variable;
        }
        return isReference?.Invoke(word) == true ? CodeTokenKind.Reference : CodeTokenKind.Argument;
    }

    private static CodeTokenKind Listed(string word, string previous)
    {
        if (IsAny(previous, ".object", "extends", ".return"))
        {
            return CodeTokenKind.Type;
        }
        if (IsAny(word, "extends"))
        {
            return CodeTokenKind.Keyword;
        }
        if (word.Length > 1 && Instruction().IsMatch(word))
        {
            return CodeTokenKind.Command;
        }
        return word.StartsWith("::", StringComparison.Ordinal) ? CodeTokenKind.Variable : CodeTokenKind.Argument;
    }

    private static bool IsAny(string word, params ReadOnlySpan<string> others)
    {
        foreach (string other in others)
        {
            if (word.Equals(other, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    [GeneratedRegex("""(?<comment>;/(?:(?!/;)[\s\S])*(?:/;)?|;[^\r\n]*|\{[^}]*\}?)|(?<string>"(?:[^"\\\r\n]|\\.)*"?)|(?<member>\.\w+)|(?<number>0x[0-9a-fA-F]+|\d+(?:\.\d+)?(?![\w.]))|(?<word>[\w:]+)|(?<space>\s+)|(?<sign>.)""", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Pieces();

    [GeneratedRegex("^[A-Z_]+$", RegexOptions.CultureInvariant)]
    private static partial Regex Instruction();
}
