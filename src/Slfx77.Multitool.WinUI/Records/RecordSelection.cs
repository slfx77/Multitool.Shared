// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;

namespace Slfx77.Multitool.WinUI.Records;

/// <summary>Identifies one selection of a record, including a return to a previously selected row.</summary>
public sealed class RecordSelection
{
    internal RecordSelection(RecordNode record) => Record = record;

    /// <summary>The selected row whose details the application may prepare.</summary>
    public RecordNode Record { get; }
}

internal sealed class RecordSelectionState
{
    internal RecordSelection? Current { get; private set; }

    internal RecordSelection? Replace(RecordNode? record) =>
        Current = record is null ? null : new RecordSelection(record);

    internal bool IsCurrent(RecordSelection selection) => ReferenceEquals(selection, Current);
}
