namespace Slfx77.Multitool.Core.Assets;

/// <summary>Describes an asset without loading its payload.</summary>
/// <param name="Reference">The source-relative identity.</param>
/// <param name="Length">The known decoded length, or null when it is unavailable.</param>
/// <param name="MediaType">An optional media category or MIME type.</param>
/// <param name="Provenance">The container, layer, or original record supplying this entry.</param>
public sealed record AssetEntry(
    AssetReference Reference,
    long? Length,
    string? MediaType = null,
    string? Provenance = null);
