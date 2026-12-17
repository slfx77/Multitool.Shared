// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Code;

/// <summary>Collects the tokens of a text in order and joins neighbors of one kind that need no link.</summary>
internal sealed class CodeTokenList
{
    private readonly List<CodeToken> _tokens = [];

    internal IReadOnlyList<CodeToken> Tokens => _tokens;

    internal void Add(int start, int length, CodeTokenKind kind)
    {
        if (length == 0)
        {
            return;
        }
        if (_tokens.Count > 0 && _tokens[^1] is var last && last.Kind == kind && kind != CodeTokenKind.Reference)
        {
            _tokens[^1] = last with { Length = last.Length + length };
        }
        else
        {
            _tokens.Add(new CodeToken(start, length, kind));
        }
    }
}
