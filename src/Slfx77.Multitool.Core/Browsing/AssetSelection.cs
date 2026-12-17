using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Tracks checked assets independently of preview focus, using directory selection rules.</summary>
public sealed class AssetSelection
{
    private readonly StringComparer _comparer;
    private readonly Dictionary<AssetReference, bool> _occurrenceRules;
    private readonly AssetReferenceComparer _referenceComparer;
    private readonly Dictionary<string, bool> _rules;

    /// <summary>Creates an empty selection for one source.</summary>
    /// <param name="sourceId">The source to which selected assets belong.</param>
    /// <param name="comparer">The source's path comparer.</param>
    public AssetSelection(string sourceId, StringComparer comparer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentNullException.ThrowIfNull(comparer);
        SourceId = sourceId;
        _comparer = comparer;
        _rules = new Dictionary<string, bool>(comparer);
        _referenceComparer = new AssetReferenceComparer(comparer);
        _occurrenceRules = new Dictionary<AssetReference, bool>(_referenceComparer);
    }

    /// <summary>The source identity captured by this selection.</summary>
    public string SourceId { get; }

    /// <summary>Checks or unchecks every occurrence at a path or subtree, replacing covered path and exact-reference rules.</summary>
    /// <param name="path">The relative path, or empty for the source root.</param>
    /// <param name="selected">Whether the subtree should be selected.</param>
    public void SetSelected(string path, bool selected)
    {
        var normalized = AssetPath.Normalize(path);
        foreach (var descendant in _rules.Keys.Where(key => AssetPath.IsWithin(key, normalized, _comparer)).ToArray())
        {
            _rules.Remove(descendant);
        }

        foreach (var reference in _occurrenceRules.Keys
                     .Where(key => AssetPath.IsWithin(key.Path, normalized, _comparer)).ToArray())
        {
            _occurrenceRules.Remove(reference);
        }

        _rules[normalized] = selected;
    }

    /// <summary>Overrides one exact source occurrence without changing sibling occurrences or descendant path rules.</summary>
    /// <param name="reference">The complete identity within this selection's source.</param>
    /// <param name="selected">Whether this exact identity is selected.</param>
    /// <exception cref="ArgumentException">The reference belongs to another source.</exception>
    /// <exception cref="ArgumentNullException">The reference is null.</exception>
    public void SetSelected(AssetReference reference, bool selected)
    {
        ValidateReference(reference);
        _occurrenceRules[reference] = selected;
    }

    /// <summary>Tests an exact reference against its override, then the nearest covering path rule.</summary>
    /// <param name="reference">The complete identity within this selection's source.</param>
    /// <returns>Whether this exact occurrence is selected.</returns>
    /// <exception cref="ArgumentException">The reference belongs to another source.</exception>
    /// <exception cref="ArgumentNullException">The reference is null.</exception>
    public bool IsSelected(AssetReference reference)
    {
        ValidateReference(reference);
        return _occurrenceRules.TryGetValue(reference, out var selected) ? selected : IsSelected(reference.Path);
    }

    /// <summary>Tests a file against its nearest explicit selection rule.</summary>
    /// <param name="path">A source-relative path.</param>
    /// <returns>Whether the file is selected.</returns>
    public bool IsSelected(string path)
    {
        var current = AssetPath.Normalize(path);
        if (_rules.TryGetAlternateLookup<ReadOnlySpan<char>>(out var lookup))
        {
            var remaining = current.AsSpan();
            while (true)
            {
                if (lookup.TryGetValue(remaining, out var selected))
                {
                    return selected;
                }

                if (remaining.IsEmpty)
                {
                    return false;
                }

                var separator = remaining.LastIndexOf('/');
                remaining = separator >= 0 ? remaining[..separator] : [];
            }
        }

        // Custom comparers may only support string keys. Preserve their exact equality semantics.
        while (true)
        {
            if (_rules.TryGetValue(current, out var selected))
            {
                return selected;
            }

            if (current.Length == 0)
            {
                return false;
            }

            var separator = current.LastIndexOf('/');
            current = separator >= 0 ? current[..separator] : string.Empty;
        }
    }

    /// <summary>Materializes each selected occurrence once, in deterministic path and ordinal occurrence order.</summary>
    /// <param name="catalog">The source catalog, which can contain overlapping enumerations.</param>
    /// <returns>Deduplicated selected entries.</returns>
    public IReadOnlyList<AssetEntry> Resolve(IEnumerable<AssetEntry> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var entries = new SortedDictionary<AssetReference, AssetEntry>(_referenceComparer);
        foreach (var entry in catalog)
        {
            if (!StringComparer.Ordinal.Equals(entry.Reference.SourceId, SourceId))
            {
                throw new ArgumentException("The catalog contains assets from another source.", nameof(catalog));
            }

            if (IsSelected(entry.Reference))
            {
                entries.TryAdd(entry.Reference, entry);
            }
        }

        return entries.Values.ToArray();
    }

    /// <summary>Rejects references outside this source before reading or changing exact selection overrides.</summary>
    /// <param name="reference">The complete identity supplied by the caller.</param>
    /// <exception cref="ArgumentNullException">The reference is null.</exception>
    /// <exception cref="ArgumentException">The source identity differs under ordinal comparison.</exception>
    private void ValidateReference(AssetReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (!StringComparer.Ordinal.Equals(reference.SourceId, SourceId))
        {
            throw new ArgumentException("The asset belongs to another selection source.", nameof(reference));
        }
    }
}
