// SPDX-License-Identifier: 0BSD

using System.Collections;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>Reads borrowed row membership and optional sizing inputs without realizing a lazy list.</summary>
internal static class TableSourceItems
{
    /// <summary>Checks exact occurrence identity using a list's lookup before falling back to reference enumeration.</summary>
    /// <remarks>
    ///     A lazy IList should implement efficient IndexOf and return the existing row at that index.
    ///     An equal-valued different occurrence needs the reference fallback; a negative index proves absence.
    /// </remarks>
    internal static bool ContainsReference(IEnumerable source, object item)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(item);
        if (source is IList list)
        {
            var index = list.IndexOf(item);
            if (index < 0)
            {
                return false;
            }

            if (ReferenceEquals(list[index], item))
            {
                return true;
            }
        }
        else if (source is IList<object?> genericList)
        {
            var index = genericList.IndexOf(item);
            if (index < 0)
            {
                return false;
            }

            if (ReferenceEquals(genericList[index], item))
            {
                return true;
            }
        }

        foreach (var current in source)
        {
            if (ReferenceEquals(current, item))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Leaves only removed occurrences absent from the committed source, retaining surviving duplicates.</summary>
    internal static void RemovePresent<T>(HashSet<T> removed, IEnumerable source) where T : class
    {
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(source);
        if (removed.Count == 0)
        {
            return;
        }

        if (source is IList or IList<object?>)
        {
            removed.RemoveWhere(item => ContainsReference(source, item));
            return;
        }

        foreach (var current in source)
        {
            if (current is T item)
            {
                removed.Remove(item);
            }
        }
    }

    /// <summary>Captures source display rows only when unrealized-row measurement is enabled.</summary>
    /// <remarks>
    ///     The disabled path does not read Count, indices or an enumerator. Native header and realized-row
    ///     measurement remain the caller's responsibility. Enabled snapshots preserve the existing complete fit.
    /// </remarks>
    internal static object?[] SnapshotForMeasurement(IEnumerable? source, bool measuresUnrealizedRows)
    {
        return measuresUnrealizedRows && source is not null ? source.Cast<object?>().ToArray() : [];
    }
}
