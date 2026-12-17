namespace Slfx77.Multitool.Core.Layouts;

/// <summary>An entry offered by an application's Layouts catalog.</summary>
/// <param name="Kind">The invariant provider identity.</param>
/// <param name="Id">The invariant entry identity within the provider.</param>
/// <param name="Title">The entry's name.</param>
/// <param name="Detail">An optional second line in the list.</param>
/// <param name="RecordId">An optional app record key for navigation between Layouts and Records.</param>
public sealed record LayoutEntry(string Kind, string Id, string Title, string? Detail = null, string? RecordId = null)
{
    /// <summary>The accessible name of the list row.</summary>
    public override string ToString() => string.IsNullOrWhiteSpace(Detail) ? Title : $"{Title}, {Detail}";
}
