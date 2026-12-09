// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Resolves a fixed set of exactly named sources through one loader, such as an assembly's embedded shaders.</summary>
/// <remarks>
///     A root and an include are both looked up by their exact name; an include does not resolve relative to the source
///     that includes it, so a set with includes names every header by its full name. The canonical name of every source
///     is the name it was asked by. Names compare ordinally. The loader is called on every request and must return the
///     same text for the life of the table, from any thread; the table keeps no text of its own.
/// </remarks>
public sealed class ShaderSourceTable : IShaderSourceProvider
{
    private readonly Func<string, string> _load;
    private readonly FrozenSet<string> _names;

    /// <summary>Creates a table over the given names.</summary>
    /// <param name="names">Every name the table resolves.</param>
    /// <param name="load">Returns the complete text of one of the names.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A name is blank or appears twice.</exception>
    public ShaderSourceTable(IEnumerable<string> names, Func<string, string> load)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(load);
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("A shader source name cannot be blank.", nameof(names));
            }

            if (!set.Add(name))
            {
                throw new ArgumentException($"The shader source name '{name}' appears twice.", nameof(names));
            }
        }

        _names = set.ToFrozenSet(StringComparer.Ordinal);
        _load = load;
    }

    /// <summary>Gets every name the table resolves.</summary>
    public IReadOnlySet<string> Names => _names;

    /// <summary>Loads one source by its exact name.</summary>
    /// <param name="name">The root name or the exact include operand.</param>
    /// <param name="includingSource">The including source, which does not change the lookup.</param>
    /// <returns>The source under the requested name.</returns>
    /// <exception cref="FileNotFoundException">The table has no source of that name.</exception>
    /// <exception cref="InvalidOperationException">The loader returned no text.</exception>
    public ShaderSource Load(string name, string? includingSource)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!_names.Contains(name))
        {
            var from = includingSource is null ? string.Empty : $" (included from '{includingSource}')";
            throw new FileNotFoundException($"The shader source '{name}'{from} is not in this table.", name);
        }

        var text = _load(name) ?? throw new InvalidOperationException($"The shader source '{name}' loaded no text.");
        return new ShaderSource(name, text);
    }
}
