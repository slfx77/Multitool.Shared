namespace Slfx77.Multitool.Benchmarks.Selection;

/// <summary>Provides distinct reference identities and a mutable numeric sort key for table measurements.</summary>
/// <param name="index">The immutable source position and initial sort key.</param>
internal sealed class TableProjectionBenchmarkRow(int index)
{
    /// <summary>The immutable position in the borrowed source array.</summary>
    public int Index { get; } = index;

    /// <summary>The public property read by the table's normal sort-property path.</summary>
    public int SortValue { get; set; } = index;
}
