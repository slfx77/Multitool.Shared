namespace Slfx77.Multitool.Core.Tests;

/// <summary>Provides independently notifying rows whose value equality is unrelated to their mutable sort names.</summary>
internal sealed class ValueEqualSortedTableTestRow : SortedTableTestRow
{
    private readonly string _equalityKey;

    /// <summary>Creates a distinct row identity with a stable equality key and independently sortable name.</summary>
    /// <param name="equalityKey">The value shared by rows that compare equal despite distinct object identities.</param>
    /// <param name="name">The mutable synthetic display name used by the table sort.</param>
    public ValueEqualSortedTableTestRow(string equalityKey, string name) : base(name)
    {
        _equalityKey = equalityKey;
    }

    /// <summary>Compares stable keys without considering object identity or the current sort name.</summary>
    /// <param name="obj">The candidate row with which to compare this row's value.</param>
    /// <returns>True when the other fixture row has the same ordinal equality key.</returns>
    public override bool Equals(object? obj)
    {
        return obj is ValueEqualSortedTableTestRow other &&
               StringComparer.Ordinal.Equals(_equalityKey, other._equalityKey);
    }

    /// <summary>Hashes only the stable equality key so renaming cannot change collection equality behavior.</summary>
    /// <returns>The ordinal hash of the fixture's equality key.</returns>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(_equalityKey);
    }
}
