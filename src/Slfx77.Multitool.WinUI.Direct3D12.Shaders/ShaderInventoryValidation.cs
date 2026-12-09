// SPDX-License-Identifier: 0BSD

using System.Text.RegularExpressions;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The rules every shader set's tests hold its inventory to, generalized from BMT's inventory tests.</summary>
/// <remarks>
///     <para>
///         Keys are distinct by construction (<see cref="ShaderInventory" /> refuses a shared key). This check adds: every
///         source the set ships is reached by a permutation and every permutation names a shipped source; every root and
///         include resolves; every permutation's entry point is declared in its root or an include the root reaches; and
///         every function a shipped root declares under the set's entry-point naming rule is reached by a permutation of
///         that root, so a new entry point without a permutation fails the set's test instead of compiling at run time.
///     </para>
///     <para>
///         Declarations are found by reading text: a line that starts, after optional attributes, with a type and a name
///         followed by an opening parenthesis. A declaration inside a comment or a skipped branch counts. The check reads
///         every source through the inventory's provider and never compiles.
///     </para>
/// </remarks>
public static class ShaderInventoryValidation
{
    private static readonly Regex Declaration = new(
        @"^[ \t]*(?:\[[^\]\r\n]*\][ \t]*)*(?!return\b)[A-Za-z_]\w*(?:[ \t]*<[^>\r\n]*>)?[ \t]+([A-Za-z_]\w*)[ \t]*\(",
        RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>Checks an inventory against the sources its set ships and its entry-point naming rule.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <param name="shippedRoots">Every root source name the set ships (headers excluded), as the provider resolves it.</param>
    /// <param name="entryPointNames">Matches the names the set gives its entry points, such as <c>^(?:VS|PS|CS)[A-Z]\w*$</c>.</param>
    /// <returns>One sentence per broken rule, in a stable order; empty when the inventory holds every rule.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<string> Validate(ShaderInventory inventory, IEnumerable<string> shippedRoots,
        Regex entryPointNames)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(shippedRoots);
        ArgumentNullException.ThrowIfNull(entryPointNames);
        var walk = ShaderInventorySources.Load(inventory);
        var problems = new List<string>(walk.Problems);
        var shipped = new SortedSet<string>(shippedRoots, StringComparer.Ordinal);
        var byRoot = inventory.Permutations.ToLookup(static permutation => permutation.SourceName,
            StringComparer.Ordinal);
        foreach (var root in shipped)
        {
            if (!byRoot.Contains(root))
            {
                problems.Add($"the source '{root}' is reached by no permutation");
            }
        }

        foreach (var permutation in inventory.Permutations)
        {
            if (!shipped.Contains(permutation.SourceName))
            {
                problems.Add($"'{permutation.Key}' names the source '{permutation.SourceName}', which the set does not ship");
            }
        }

        foreach (var (root, closure) in walk.Closures.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            CheckEntryPoints(walk, root, closure, byRoot[root], entryPointNames, problems);
        }

        return problems;
    }

    /// <summary>Checks one root's permutations against the functions the root and its includes declare.</summary>
    /// <param name="walk">The loaded texts.</param>
    /// <param name="root">The root name the permutations use.</param>
    /// <param name="closure">The canonical names reached from the root, the root first.</param>
    /// <param name="permutations">The root's permutations.</param>
    /// <param name="entryPointNames">The set's entry-point naming rule.</param>
    /// <param name="problems">Receives one sentence per broken rule.</param>
    private static void CheckEntryPoints(ShaderInventorySources walk, string root, IReadOnlyList<string> closure,
        IEnumerable<ShaderPermutation> permutations, Regex entryPointNames, List<string> problems)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in closure)
        {
            declared.UnionWith(Declarations(walk.Texts[name]));
        }

        var reached = new HashSet<string>(StringComparer.Ordinal);
        foreach (var permutation in permutations)
        {
            reached.Add(permutation.EntryPoint);
            if (!declared.Contains(permutation.EntryPoint))
            {
                problems.Add(
                    $"'{permutation.Key}': the entry point '{permutation.EntryPoint}' is declared in neither '{root}' nor an include it reaches");
            }
        }

        foreach (var name in Declarations(walk.Texts[closure[0]]).Distinct(StringComparer.Ordinal)
                     .Order(StringComparer.Ordinal))
        {
            if (entryPointNames.IsMatch(name) && !reached.Contains(name))
            {
                problems.Add($"the entry point '{name}' of '{root}' is reached by no permutation");
            }
        }
    }

    /// <summary>Lists the names of the functions a text declares.</summary>
    /// <param name="text">HLSL text.</param>
    /// <returns>The names, in text order, possibly repeated.</returns>
    private static IEnumerable<string> Declarations(string text)
    {
        return Declaration.Matches(text).Select(static match => match.Groups[1].Value);
    }
}
