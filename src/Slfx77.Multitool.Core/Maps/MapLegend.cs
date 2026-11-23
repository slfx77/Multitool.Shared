// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>An ordered, immutable set of marker categories; markers refer to a category by its ordinal here.</summary>
/// <remarks>
///     Ordinal references keep per-marker storage and per-frame visibility checks to an array index, matching the
///     enum-indexed category tables native world maps already use. Identities remain the stable public names.
/// </remarks>
public sealed class MapLegend
{
    private readonly FrozenDictionary<string, int> _indices;

    /// <summary>Copies categories in display order and validates unique identities and the category limit.</summary>
    /// <param name="categories">Ordered categories; the ordinal of each is the index markers use.</param>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">The collection holds null or an identity repeats.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds <see cref="MapLimits.MaximumCategories" />.</exception>
    public MapLegend(IReadOnlyList<MapCategory> categories)
    {
        Categories = MapValidation.Copy(categories, MapLimits.MaximumCategories, nameof(categories));
        var indices = new Dictionary<string, int>(Categories.Count, StringComparer.Ordinal);
        for (var index = 0; index < Categories.Count; index++)
        {
            if (!indices.TryAdd(Categories[index].Id, index))
            {
                throw new ArgumentException("Map category identities must be unique.", nameof(categories));
            }
        }

        _indices = indices.ToFrozenDictionary(StringComparer.Ordinal);
        DefaultVisibleIds = Categories.Where(static category => category.VisibleByDefault)
            .Select(static category => category.Id).ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Gets the shared legend without categories, used by documents that carry no markers.</summary>
    public static MapLegend Empty { get; } = new([]);

    /// <summary>Gets the copied categories in display order.</summary>
    public IReadOnlyList<MapCategory> Categories { get; }

    /// <summary>Gets the identities of the categories that are initially visible.</summary>
    public IReadOnlySet<string> DefaultVisibleIds { get; }

    /// <summary>Finds a category ordinal by its exact identity.</summary>
    /// <param name="id">The category identity.</param>
    /// <param name="index">The ordinal when found; otherwise minus one.</param>
    /// <returns>True when the legend contains the category.</returns>
    public bool TryGetIndex(string id, out int index)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (_indices.TryGetValue(id, out index))
        {
            return true;
        }

        index = -1;
        return false;
    }
}
