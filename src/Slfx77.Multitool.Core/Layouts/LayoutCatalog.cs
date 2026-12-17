using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Layouts;

/// <summary>The searchable layout entries and providers for one application source.</summary>
public sealed class LayoutCatalog
{
    private readonly Dictionary<string, ILayoutProvider> _providers = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Kind, string Id), LayoutEntry> _entries = [];
    private readonly Dictionary<string, LayoutEntry> _records = new(StringComparer.Ordinal);

    /// <summary>Collects the layout entries without opening their documents.</summary>
    public LayoutCatalog(IEnumerable<ILayoutProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        foreach (var provider in providers)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(provider.Kind);
            _providers.Add(provider.Kind, provider);
            foreach (var entry in provider.Entries)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);
                if (!string.Equals(entry.Kind, provider.Kind, StringComparison.Ordinal))
                {
                    throw new ArgumentException("A layout entry must name the provider that listed it.", nameof(providers));
                }

                _entries.Add((entry.Kind, entry.Id), entry);
            }
        }

        Entries = _entries.Values.OrderBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal)
            .ThenBy(entry => entry.Kind, StringComparer.Ordinal)
            .ToArray();
        foreach (var entry in Entries)
        {
            if (entry.RecordId is { } recordId)
            {
                _records.TryAdd(recordId, entry);
            }
        }
    }

    /// <summary>A catalog before any source is loaded.</summary>
    public static LayoutCatalog Empty { get; } = new([]);

    /// <summary>Entries sorted by title, then by identifier and kind.</summary>
    public IReadOnlyList<LayoutEntry> Entries { get; }

    /// <summary>Finds the loaded entry by its provider and entry identifiers.</summary>
    public LayoutEntry? Find(string kind, string id) => _entries.GetValueOrDefault((kind, id));

    /// <summary>Finds the first layout associated with a record, in catalog order.</summary>
    public LayoutEntry? FindForRecord(string recordId) => _records.GetValueOrDefault(recordId);

    /// <summary>Filters by title and detail in the existing display order. A blank query shows all entries.</summary>
    public IReadOnlyList<LayoutEntry> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Entries;
        }

        var text = query.Trim();
        return Entries.Where(entry => entry.Title.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                                      entry.Detail?.Contains(text, StringComparison.OrdinalIgnoreCase) == true)
            .ToArray();
    }

    /// <summary>Opens a catalog entry on a worker while the caller holds a lease on the source.</summary>
    public ILayoutDocument Open(LayoutEntry entry, IAssetSource source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(source);
        if (Find(entry.Kind, entry.Id) is not { } listed || listed != entry)
        {
            throw new ArgumentException("The layout entry does not belong to this catalog.", nameof(entry));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return _providers[listed.Kind].Open(listed, source, cancellationToken);
    }
}
