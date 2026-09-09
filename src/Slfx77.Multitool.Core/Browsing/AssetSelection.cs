using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Tracks checked assets independently of preview focus, using directory selection rules.</summary>
public sealed class AssetSelection
{
    private readonly StringComparer _comparer;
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
    }

    /// <summary>The source identity captured by this selection.</summary>
    public string SourceId { get; }

    /// <summary>Checks or unchecks a file or entire subtree, replacing its descendant rules.</summary>
    /// <param name="path">The relative path, or empty for the source root.</param>
    /// <param name="selected">Whether the subtree should be selected.</param>
    public void SetSelected(string path, bool selected)
    {
        var normalized = AssetPath.Normalize(path);
        foreach (var descendant in _rules.Keys.Where(key => AssetPath.IsWithin(key, normalized, _comparer)).ToArray())
            _rules.Remove(descendant);

        _rules[normalized] = selected;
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
                if (lookup.TryGetValue(remaining, out var selected)) return selected;
                if (remaining.IsEmpty) return false;

                var separator = remaining.LastIndexOf('/');
                remaining = separator >= 0 ? remaining[..separator] : [];
            }
        }

        // Custom comparers may only support string keys. Preserve their exact equality semantics.
        while (true)
        {
            if (_rules.TryGetValue(current, out var selected)) return selected;

            if (current.Length == 0) return false;

            var separator = current.LastIndexOf('/');
            current = separator >= 0 ? current[..separator] : string.Empty;
        }
    }

    /// <summary>Materializes selected asset identities once, in deterministic path order.</summary>
    /// <param name="catalog">The source catalog, which can contain overlapping enumerations.</param>
    /// <returns>Deduplicated selected entries.</returns>
    public IReadOnlyList<AssetEntry> Resolve(IEnumerable<AssetEntry> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var entries = new SortedDictionary<string, AssetEntry>(_comparer);
        foreach (var entry in catalog)
        {
            if (!StringComparer.Ordinal.Equals(entry.Reference.SourceId, SourceId))
                throw new ArgumentException("The catalog contains assets from another source.", nameof(catalog));

            if (IsSelected(entry.Reference.Path)) entries.TryAdd(entry.Reference.Path, entry);
        }

        return entries.Values.ToArray();
    }
}
