// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>One shader set: an identifier, the provider of its source texts and every permutation it compiles.</summary>
/// <remarks>
///     <para>
///         Each inventory is built into one pack per application (<see cref="ShaderInventoryPack" />), and an
///         application reads its bytecode only from such packs (<see cref="ShaderPackCache" />). Keys are distinct: the
///         constructor refuses a list in which two permutations share a key. <see cref="ShaderInventoryValidation" />
///         checks the remaining rules a set's tests hold it to: every source and entry point is reached and every
///         include resolves.
///     </para>
///     <para>
///         The identifier names the pack file, so it holds lower-case letters, digits and single hyphens only. The
///         provider is borrowed; it must return the same texts for the life of the inventory and be safe from any thread.
///         The inventory itself is immutable.
///     </para>
/// </remarks>
public sealed class ShaderInventory
{
    private static readonly Regex IdentifierRule = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private readonly FrozenDictionary<string, ShaderPermutation> _byKey;
    private readonly ShaderPermutation[] _permutations;

    /// <summary>Checks and keeps a shader set.</summary>
    /// <param name="identifier">The set's identifier, such as <c>neutral</c> or <c>bethesda</c>.</param>
    /// <param name="sources">The borrowed provider of every root and include text.</param>
    /// <param name="permutations">Every permutation of the set.</param>
    /// <exception cref="ArgumentNullException">An argument or a permutation is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The identifier breaks its rule, the list is empty, or two permutations share a key;
    ///     the message names every shared key.
    /// </exception>
    public ShaderInventory(string identifier, IShaderSourceProvider sources,
        IEnumerable<ShaderPermutation> permutations)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(permutations);
        if (!IdentifierRule.IsMatch(identifier))
        {
            throw new ArgumentException(
                $"The inventory identifier '{identifier}' must be lower-case letters and digits in hyphen-separated words.",
                nameof(identifier));
        }

        var list = permutations.ToArray();
        if (list.Length == 0)
        {
            throw new ArgumentException($"The inventory '{identifier}' has no permutation.", nameof(permutations));
        }

        var byKey = new Dictionary<string, ShaderPermutation>(list.Length, StringComparer.Ordinal);
        var shared = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var permutation in list)
        {
            ArgumentNullException.ThrowIfNull(permutation, nameof(permutations));
            if (!byKey.TryAdd(permutation.Key, permutation))
            {
                shared.Add(permutation.Key);
            }
        }

        if (shared.Count > 0)
        {
            throw new ArgumentException(
                $"The inventory '{identifier}' lists these keys more than once: {string.Join(" ; ", shared)}",
                nameof(permutations));
        }

        Identifier = identifier;
        Sources = sources;
        _byKey = byKey.ToFrozenDictionary(StringComparer.Ordinal);
        _permutations = [.. list.OrderBy(static permutation => permutation.Key, StringComparer.Ordinal)];
        Compilers = [.. list.Select(static permutation => permutation.Compiler).Distinct().Order()];
    }

    /// <summary>Gets the set's identifier.</summary>
    public string Identifier { get; }

    /// <summary>Gets the borrowed provider of the set's source texts.</summary>
    public IShaderSourceProvider Sources { get; }

    /// <summary>Gets every permutation, ordered ordinally by key.</summary>
    public IReadOnlyList<ShaderPermutation> Permutations => _permutations;

    /// <summary>Gets the compilers the permutations' shader models decide, each once, in enumeration order.</summary>
    public IReadOnlyList<ShaderCompilerFamily> Compilers { get; }

    /// <summary>Finds a permutation by its exact key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="permutation">The permutation, or null when the set has no such key.</param>
    /// <returns>True when the set holds the key.</returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    public bool TryGetPermutation(string key, [NotNullWhen(true)] out ShaderPermutation? permutation)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _byKey.TryGetValue(key, out permutation);
    }

    /// <summary>Loads a permutation's root and builds the exact text and canonical name the compiler receives.</summary>
    /// <param name="permutation">A permutation of this set.</param>
    /// <returns>The root under its canonical name, with the permutation's prepended definitions in front of its text.</returns>
    /// <exception cref="ArgumentNullException">The permutation is null.</exception>
    /// <exception cref="ArgumentException">The permutation is not one of this set's.</exception>
    /// <exception cref="FileNotFoundException">The provider cannot resolve the root.</exception>
    public ShaderSource LoadRoot(ShaderPermutation permutation)
    {
        ArgumentNullException.ThrowIfNull(permutation);
        if (!_byKey.TryGetValue(permutation.Key, out var own) || !ReferenceEquals(own, permutation))
        {
            throw new ArgumentException($"'{permutation.Key}' is not a permutation of '{Identifier}'.",
                nameof(permutation));
        }

        var root = Sources.Load(permutation.SourceName, null);
        return new ShaderSource(root.Name, permutation.ComposeRootText(root.Text));
    }

    /// <summary>Loads the text of every root the permutations name and of every include those roots reach.</summary>
    /// <returns>Canonical name to text, ordered ordinally by name.</returns>
    /// <exception cref="InvalidDataException">A root or include does not resolve; the message names each one.</exception>
    /// <remarks>
    ///     Includes are found by reading <c>#include</c> lines, including those in branches the preprocessor would skip, so
    ///     the set holds every text any permutation could read. Pack fingerprints cover exactly these texts.
    /// </remarks>
    public IReadOnlyDictionary<string, string> LoadSourceTexts()
    {
        var walk = ShaderInventorySources.Load(this);
        if (walk.Problems.Count > 0)
        {
            throw new InvalidDataException(
                $"The inventory '{Identifier}' has sources that do not resolve: {string.Join(" ; ", walk.Problems)}");
        }

        return walk.Texts;
    }
}
