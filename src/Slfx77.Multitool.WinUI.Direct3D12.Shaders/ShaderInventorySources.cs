// SPDX-License-Identifier: 0BSD

using System.Text.RegularExpressions;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The texts an inventory's roots and their includes resolve to, and every source that did not resolve.</summary>
/// <remarks>
///     Includes are found by reading <c>#include</c> lines, also in branches the preprocessor would skip, and are
///     resolved through the inventory's provider relative to the canonical name of the including source, as the compiler
///     resolves them. Only a <see cref="FileNotFoundException" />, the provider's contract for a missing source, becomes a
///     problem; any other provider failure propagates.
/// </remarks>
internal sealed class ShaderInventorySources
{
    private static readonly Regex IncludeDirective = new("""^[ \t]*#[ \t]*include[ \t]*["<]([^">\r\n]+)[">]""",
        RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private readonly Dictionary<string, IReadOnlyList<string>> _closures = new(StringComparer.Ordinal);
    private readonly List<string> _problems = [];
    private readonly SortedDictionary<string, string> _texts = new(StringComparer.Ordinal);

    /// <summary>Starts an empty result.</summary>
    private ShaderInventorySources()
    {
    }

    /// <summary>Gets canonical name to text for every root and include reached, ordered ordinally by name.</summary>
    internal IReadOnlyDictionary<string, string> Texts => _texts;

    /// <summary>Gets one sentence per root or include that did not resolve, or per name that resolved to two texts.</summary>
    internal IReadOnlyList<string> Problems => _problems;

    /// <summary>Gets, per root name the permutations use, the canonical names of the root and of every include it reaches.</summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> Closures => _closures;

    /// <summary>Loads every root the inventory's permutations name and every include those roots reach.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <returns>The texts and the problems found.</returns>
    internal static ShaderInventorySources Load(ShaderInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var result = new ShaderInventorySources();
        var roots = inventory.Permutations.Select(static permutation => permutation.SourceName)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        foreach (var rootName in roots)
        {
            ShaderSource root;
            try
            {
                root = inventory.Sources.Load(rootName, null);
            }
            catch (FileNotFoundException exception)
            {
                result._problems.Add($"the root '{rootName}' does not resolve: {exception.Message}");
                continue;
            }

            result._closures.Add(rootName, result.Walk(inventory.Sources, root));
        }

        return result;
    }

    /// <summary>Records a root and everything it includes, depth first in directive order.</summary>
    /// <param name="sources">The inventory's provider.</param>
    /// <param name="root">The loaded root.</param>
    /// <returns>The canonical names reached from the root, the root first.</returns>
    private string[] Walk(IShaderSourceProvider sources, ShaderSource root)
    {
        var reached = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<ShaderSource>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var source = pending.Pop();
            if (!visited.Add(source.Name))
            {
                continue;
            }

            Record(source);
            reached.Add(source.Name);
            var includes = IncludeDirective.Matches(source.Text);
            for (var index = includes.Count - 1; index >= 0; index--)
            {
                var operand = includes[index].Groups[1].Value;
                try
                {
                    pending.Push(sources.Load(operand, source.Name));
                }
                catch (FileNotFoundException exception)
                {
                    _problems.Add($"'{operand}' included from '{source.Name}' does not resolve: {exception.Message}");
                }
            }
        }

        return [.. reached];
    }

    /// <summary>Keeps a source's text, or records a problem when its name already holds another text.</summary>
    /// <param name="source">A loaded source.</param>
    private void Record(ShaderSource source)
    {
        if (_texts.TryGetValue(source.Name, out var kept))
        {
            if (!string.Equals(kept, source.Text, StringComparison.Ordinal))
            {
                _problems.Add($"the name '{source.Name}' resolved to two different texts");
            }

            return;
        }

        _texts.Add(source.Name, source.Text);
    }
}
