namespace Slfx77.Multitool.Core.Tests;

/// <summary>Supplies parent or child membership through an application-style inherited marker interface.</summary>
internal sealed class SortedTableTestGroupRow : SortedTableTestRow, ISortedTableTestEntry
{
    /// <summary>Creates a synthetic grouped row.</summary>
    /// <param name="name">The display name used when this row is a group parent.</param>
    /// <param name="isChild">True when the row follows its preceding parent.</param>
    public SortedTableTestGroupRow(string name, bool isChild) : base(name)
    {
        IsChildEntry = isChild;
    }

    /// <summary>Gets whether this row follows a parent instead of starting its own group.</summary>
    public bool IsChildEntry { get; }
}
