namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Retains a parent sort item and its following child references with their original stable group position.</summary>
/// <param name="SortItem">The parent row supplying this group's comparison value.</param>
/// <param name="Items">The parent followed by its exact child references in source order.</param>
/// <param name="OriginalIndex">The group's original source position used to break equal-key ties.</param>
internal sealed record SortGroup(object? SortItem, List<object?> Items, int OriginalIndex);
