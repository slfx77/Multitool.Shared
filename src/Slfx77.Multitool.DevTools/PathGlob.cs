using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

namespace Slfx77.Multitool.DevTools;

/// <summary>Matches repository-relative paths against explicit directory patterns.</summary>
/// <remarks>
///     A pattern uses <c>*</c> for any run of characters inside one segment, <c>**</c> for any run of whole
///     segments, and <c>?</c> for one character inside a segment. A pattern ending in <c>/</c> is read as that
///     directory and everything beneath it; a pattern with no wildcard at all matches only that exact path, so
///     covering a directory requires writing the <c>/</c> or the <c>/**</c>. Matching is ordinal and
///     case-sensitive, because the analyzed paths are produced from the repository's own casing rather than from
///     a user-typed argument.
/// </remarks>
public static class PathGlob
{
    private static readonly ConcurrentDictionary<string, Regex> Compiled = new(StringComparer.Ordinal);

    /// <summary>Reports whether one repository-relative path belongs to a pattern.</summary>
    /// <param name="pattern">A directory pattern in this class's syntax.</param>
    /// <param name="path">A repository-relative path, in either separator style.</param>
    /// <returns>Whether the pattern covers the path.</returns>
    public static bool IsMatch(string pattern, string path)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(path);
        return Compiled.GetOrAdd(pattern, Compile).IsMatch(SourceDiscovery.Normalize(path));
    }

    /// <summary>
    ///     Counts the leading segments a pattern names literally, which is how two patterns covering the same
    ///     file are ordered: the one that names more of the path without a wildcard is the more specific claim.
    /// </summary>
    /// <param name="pattern">A directory pattern in this class's syntax.</param>
    /// <returns>The number of leading wildcard-free segments.</returns>
    public static int LiteralDepth(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var depth = 0;
        foreach (var segment in SourceDiscovery.Normalize(pattern).Split('/'))
        {
            if (segment.Length == 0)
            {
                continue;
            }

            if (segment.Contains('*', StringComparison.Ordinal)
                || segment.Contains('?', StringComparison.Ordinal))
            {
                break;
            }

            depth++;
        }

        return depth;
    }

    /// <summary>Translates one pattern into an anchored regular expression that never crosses a segment on a single star.</summary>
    private static Regex Compile(string pattern)
    {
        var normalized = SourceDiscovery.Normalize(pattern);
        if (normalized.EndsWith('/'))
        {
            normalized += "**";
        }

        var builder = new StringBuilder("^");
        for (var index = 0; index < normalized.Length; index++)
        {
            var character = normalized[index];
            if (character == '?')
            {
                builder.Append("[^/]");
                continue;
            }

            if (character != '*')
            {
                builder.Append(Regex.Escape(character.ToString()));
                continue;
            }

            var doubled = index + 1 < normalized.Length && normalized[index + 1] == '*';
            if (doubled && index + 2 < normalized.Length && normalized[index + 2] == '/')
            {
                // A leading or interior "**/" must also match zero directories, so "a/**/b.cs" covers "a/b.cs".
                builder.Append("(?:[^/]+/)*");
                index += 2;
            }
            else if (doubled)
            {
                builder.Append(".*");
                index += 1;
            }
            else
            {
                builder.Append("[^/]*");
            }
        }

        return new Regex(builder.Append('$').ToString(), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }
}
