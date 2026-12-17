namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Pairs a source group with its already resolved comparison value for one sort pass.</summary>
/// <param name="Group">The source group being ordered.</param>
/// <param name="Value">Its already resolved sort-property value.</param>
internal sealed record KeyedSortGroup(SortGroup Group, object? Value);
