namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Describes one adapter-defined asset type without owning assets or localizing its label.</summary>
public sealed class BrowserTypeFilterOption
{
    /// <summary>Creates an immutable type caption and count using the adapter's stable ordinal identity.</summary>
    /// <param name="id">Nonblank machine identity; whitespace and case are preserved.</param>
    /// <param name="labelKey">Nonblank localization key, resolved by the presentation layer.</param>
    /// <param name="count">Number of source items belonging to this type, including zero.</param>
    /// <exception cref="ArgumentNullException">An identity or label key is null.</exception>
    /// <exception cref="ArgumentException">An identity or label key is empty or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative.</exception>
    public BrowserTypeFilterOption(string id, string labelKey, long count)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(labelKey);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Id = id;
        LabelKey = labelKey;
        Count = count;
    }

    /// <summary>The case-sensitive, ordinal identity supplied by the adapter.</summary>
    public string Id { get; }

    /// <summary>The presentation layer's localization key; it is not an asset identity.</summary>
    public string LabelKey { get; }

    /// <summary>The nonnegative number of source items reported by the adapter.</summary>
    public long Count { get; }
}
