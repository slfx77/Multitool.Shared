using System.Collections;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes adversarial Count/indexer behavior at the controller's external collection boundary.</summary>
internal sealed class InspectionTestList : IReadOnlyList<InspectionResult>
{
    private readonly Func<int> _count;
    private readonly Func<int, InspectionResult> _read;

    /// <summary>Retains the bounded test callbacks without invoking either one.</summary>
    /// <param name="count">Count accessor used to observe preflight and stale-list admission.</param>
    /// <param name="read">Indexer used to cancel, throw or attempt reentry during copying.</param>
    internal InspectionTestList(Func<int> count, Func<int, InspectionResult> read)
    {
        _count = count;
        _read = read;
    }

    /// <summary>Invokes the actual Count callback so tests observe whether the collection was accessed.</summary>
    public int Count => _count();

    /// <summary>Invokes the indexed callback without concealing mutation, exceptions or cancellation.</summary>
    /// <param name="index">Requested provider-result index.</param>
    public InspectionResult this[int index] => _read(index);

    /// <summary>Rejects unexpected enumeration; the bounded controller contract reads Count and each index once.</summary>
    /// <returns>No enumerator is supplied by this adversarial list.</returns>
    public IEnumerator<InspectionResult> GetEnumerator()
    {
        throw new NotSupportedException("The probe expects indexed reads.");
    }

    /// <summary>Rejects non-generic enumeration through the same test boundary.</summary>
    /// <returns>No enumerator is supplied.</returns>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
