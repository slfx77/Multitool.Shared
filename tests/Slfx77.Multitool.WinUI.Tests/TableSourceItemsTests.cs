// SPDX-License-Identifier: 0BSD

using System.Collections;
using Slfx77.Multitool.WinUI.Tables;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Exercises the gallery/table's actual membership and sizing gate against lazy and equal-valued rows.</summary>
public sealed class TableSourceItemsTests
{
    /// <summary>An existing lazy occurrence needs one lookup and one already-created row read.</summary>
    [Fact]
    public void PresentLazyRowReadsOnlyItsMatchedIndex()
    {
        var row = new object();
        var source = new LazyRows(row);

        Assert.True(TableSourceItems.ContainsReference(source, row));

        Assert.Equal(1, source.Lookups);
        Assert.Equal(1, source.IndexReads);
    }

    /// <summary>A negative index proves absence without reading any row.</summary>
    [Fact]
    public void AbsentLazyRowDoesNotReadAnIndex()
    {
        var source = new LazyRows(new object());

        Assert.False(TableSourceItems.ContainsReference(source, new object()));

        Assert.Equal(1, source.Lookups);
        Assert.Equal(0, source.IndexReads);
    }

    /// <summary>The native generic list surface has the same bounded membership behavior.</summary>
    /// <param name="present">Whether the requested occurrence belongs to the source.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenericNativeListUsesOnlyTheMatchedIndex(bool present)
    {
        var row = new object();
        var source = new GenericLazyRows(row);

        Assert.Equal(present, TableSourceItems.ContainsReference(source, present ? row : new object()));

        Assert.Equal(1, source.Rows.Lookups);
        Assert.Equal(present ? 1 : 0, source.Rows.IndexReads);
    }

    /// <summary>Value equality cannot activate a retired occurrence after replacement.</summary>
    [Fact]
    public void EqualReplacementDoesNotAdmitTheStaleOccurrence()
    {
        var previous = new Row("same name");
        var replacement = new Row("same name");
        var source = new ArrayList { replacement };
        Assert.Equal(previous, replacement);

        Assert.False(TableSourceItems.ContainsReference(source, previous));
        Assert.True(TableSourceItems.ContainsReference(source, replacement));
    }

    /// <summary>Reference fallback finds a retained later row after an equal earlier match.</summary>
    [Fact]
    public void EqualEarlierRowDoesNotHideTheExactLaterOccurrence()
    {
        var first = new Row("same name");
        var second = new Row("same name");
        var source = new ArrayList { first, second };
        Assert.Equal(0, source.IndexOf(second));

        Assert.True(TableSourceItems.ContainsReference(source, second));
    }

    /// <summary>Enumerable-only sources retain exact reference membership.</summary>
    [Fact]
    public void NonListMembershipUsesReferenceIdentity()
    {
        var row = new Row("same name");
        var source = new EnumerableRows(row);

        Assert.False(TableSourceItems.ContainsReference(source, new Row("same name")));
        Assert.True(TableSourceItems.ContainsReference(source, row));
        Assert.Equal(2, source.Enumerations);
    }

    /// <summary>Removal reconciliation asks only about the supplied old occurrences.</summary>
    [Fact]
    public void LazyRemovalRetainsOnlyActuallyAbsentRows()
    {
        var retained = new object();
        var removed = new object();
        var source = new LazyRows(retained);
        var absent = new HashSet<object>(ReferenceEqualityComparer.Instance) { retained, removed };

        TableSourceItems.RemovePresent(absent, source);

        Assert.Same(removed, Assert.Single(absent));
        Assert.Equal(2, source.Lookups);
        Assert.Equal(1, source.IndexReads);
    }

    /// <summary>One removal cannot retire a duplicate reference still present in the source.</summary>
    [Fact]
    public void RemovingOneDuplicateReferenceKeepsItsSurvivingRow()
    {
        var row = new object();
        var source = new ArrayList { row, row };
        source.RemoveAt(0);
        var absent = new HashSet<object>(ReferenceEqualityComparer.Instance) { row };

        TableSourceItems.RemovePresent(absent, source);

        Assert.Empty(absent);
    }

    /// <summary>A new equal row does not retain the removed row's bitmap ownership.</summary>
    [Fact]
    public void EqualReplacementDoesNotKeepTheRemovedOccurrenceAlive()
    {
        var removed = new Row("same name");
        var source = new ArrayList { new Row("same name") };
        var absent = new HashSet<Row>(ReferenceEqualityComparer.Instance) { removed };

        TableSourceItems.RemovePresent(absent, source);

        Assert.Same(removed, Assert.Single(absent));
    }

    /// <summary>The enumerable fallback reconciles multiple removals in one pass.</summary>
    [Fact]
    public void NonListRemovalReconcilesAllOldRowsInOneTraversal()
    {
        var retained = new object();
        var removed = new object();
        var source = new EnumerableRows(retained, retained, new object());
        var absent = new HashSet<object>(ReferenceEqualityComparer.Instance) { retained, removed };

        TableSourceItems.RemovePresent(absent, source);

        Assert.Same(removed, Assert.Single(absent));
        Assert.Equal(1, source.Enumerations);
    }

    /// <summary>An empty old-row set requires no source access.</summary>
    [Fact]
    public void NoRemovedRowsDoesNotTouchTheSource()
    {
        var source = new LazyRows(new object());

        TableSourceItems.RemovePresent(new HashSet<object>(ReferenceEqualityComparer.Instance), source);

        Assert.Equal(0, source.Lookups);
        Assert.Equal(0, source.IndexReads);
    }

    /// <summary>The sizing opt-out does not realize or enumerate source rows.</summary>
    [Fact]
    public void DisabledMeasurementDoesNotReadOrEnumerateLazyRows()
    {
        var source = new LazyRows(new object());

        Assert.Empty(TableSourceItems.SnapshotForMeasurement(source, false));

        Assert.Equal(0, source.Lookups);
        Assert.Equal(0, source.IndexReads);
    }

    /// <summary>Enabled sizing still snapshots every source row in its original order.</summary>
    [Fact]
    public void EnabledMeasurementCapturesCompleteOrderAndRepeatedReferences()
    {
        var first = new object();
        var last = new object();
        var source = new ArrayList { first, null, first, last };

        var snapshot = TableSourceItems.SnapshotForMeasurement(source, true);
        source.Clear();

        Assert.Collection(snapshot,
            item => Assert.Same(first, item),
            static item => Assert.Null(item),
            item => Assert.Same(first, item),
            item => Assert.Same(last, item));
    }

    /// <summary>A changed collection cannot return a partially captured measurement input.</summary>
    [Fact]
    public void FailedMeasurementDoesNotPublishAPartialSnapshot()
    {
        static IEnumerable InvalidatedRows()
        {
            yield return new object();
            throw new InvalidOperationException("Source changed during enumeration.");
        }

        Assert.Throws<InvalidOperationException>(() =>
            TableSourceItems.SnapshotForMeasurement(InvalidatedRows(), true));
    }

    /// <summary>An absent source contributes no extra column width under either policy.</summary>
    /// <param name="measure">Whether unrealized source measurement is enabled.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingSourceHasNoRowsToMeasure(bool measure)
    {
        Assert.Empty(TableSourceItems.SnapshotForMeasurement(null, measure));
    }

    private sealed record Row(string Name);

    private sealed class EnumerableRows(params object[] rows) : IEnumerable
    {
        internal int Enumerations { get; private set; }

        public IEnumerator GetEnumerator()
        {
            Enumerations++;
            return rows.GetEnumerator();
        }
    }

    /// <summary>Models native ItemCollection's generic list surface without the nongeneric IList interface.</summary>
    private sealed class GenericLazyRows(params object[] rows) : IList<object?>
    {
        internal LazyRows Rows { get; } = new(rows);
        public int Count => Rows.Count;
        public bool IsReadOnly => true;

        public object? this[int index]
        {
            get => Rows[index];
            set => throw new NotSupportedException();
        }

        public int IndexOf(object? item)
        {
            return Rows.IndexOf(item);
        }

        public bool Contains(object? item)
        {
            return Rows.Contains(item);
        }

        public IEnumerator<object?> GetEnumerator()
        {
            throw new InvalidOperationException("Native list must not be enumerated.");
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public void CopyTo(object?[] array, int arrayIndex)
        {
            Rows.CopyTo(array, arrayIndex);
        }

        public void Add(object? item)
        {
            throw new NotSupportedException();
        }

        public void Insert(int index, object? item)
        {
            throw new NotSupportedException();
        }

        public bool Remove(object? item)
        {
            throw new NotSupportedException();
        }

        public void RemoveAt(int index)
        {
            throw new NotSupportedException();
        }

        public void Clear()
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Any whole-source read fails; only efficient existing-occurrence lookup is supported.</summary>
    private sealed class LazyRows : IList
    {
        private readonly Dictionary<object, int> _indices = new(ReferenceEqualityComparer.Instance);
        private readonly object[] _rows;

        internal LazyRows(params object[] rows)
        {
            _rows = rows;
            for (var index = 0; index < rows.Length; index++)
            {
                _indices.TryAdd(rows[index], index);
            }
        }

        internal int Lookups { get; private set; }
        internal int IndexReads { get; private set; }
        public int Count => throw new InvalidOperationException("Count must not be read.");
        public bool IsFixedSize => true;
        public bool IsReadOnly => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;

        public object? this[int index]
        {
            get
            {
                IndexReads++;
                return _rows[index];
            }
            set => throw new NotSupportedException();
        }

        public int IndexOf(object? value)
        {
            Lookups++;
            return value is not null && _indices.TryGetValue(value, out var index) ? index : -1;
        }

        public bool Contains(object? value)
        {
            throw new InvalidOperationException("Only exact index lookup is needed.");
        }

        public IEnumerator GetEnumerator()
        {
            throw new InvalidOperationException("Lazy source must not be enumerated.");
        }

        public void CopyTo(Array array, int index)
        {
            throw new InvalidOperationException("Lazy source must not be copied.");
        }

        public int Add(object? value)
        {
            throw new NotSupportedException();
        }

        public void Insert(int index, object? value)
        {
            throw new NotSupportedException();
        }

        public void Remove(object? value)
        {
            throw new NotSupportedException();
        }

        public void RemoveAt(int index)
        {
            throw new NotSupportedException();
        }

        public void Clear()
        {
            throw new NotSupportedException();
        }
    }
}
