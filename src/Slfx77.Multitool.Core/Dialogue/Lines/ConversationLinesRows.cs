// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.Core.Dialogue.Lines;

/// <summary>
///     The Lines table's rows: one group per topic in the given order, each holding its lines in stored order within
///     one anchor scope. Nothing can be checked, and the voice status is the row status.
/// </summary>
/// <remarks>
///     Immutable: the rows never change, so <see cref="RowsChanged" /> is never raised. A display language change
///     needs new rows. Each group's line rows are built on its first expansion and kept, so later calls return the same
///     objects.
/// </remarks>
public sealed class ConversationLinesRows : ITableRows<ConversationLinesRow>
{
    private readonly Dictionary<ConversationLinesRow, IReadOnlyList<ConversationLinesRow>> _children =
        new(ReferenceEqualityComparer.Instance);
    private readonly ConversationIndex _index;
    private readonly Dictionary<ConversationLinesRow, IReadOnlyList<ConversationLine>> _lines =
        new(ReferenceEqualityComparer.Instance);
    private readonly IStringCatalog _strings;

    /// <summary>Builds one group row per topic.</summary>
    /// <param name="index">The document's index.</param>
    /// <param name="topics">Group order; an unknown key throws.</param>
    /// <param name="anchor">The anchor scope for LinesOf, or null for every line.</param>
    /// <param name="strings">The display catalog the row texts are built with.</param>
    /// <exception cref="ArgumentNullException">The index, the topics or the catalog is null.</exception>
    /// <exception cref="ArgumentException">A topic key is null or unknown, or the anchor is unknown.</exception>
    public ConversationLinesRows(ConversationIndex index, IEnumerable<ConversationKey> topics,
        ConversationKey? anchor, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(topics);
        ArgumentNullException.ThrowIfNull(strings);
        if (anchor is not null && index.Anchor(anchor) is null)
        {
            throw new ArgumentException($"Unknown anchor '{anchor.Value}'.", nameof(anchor));
        }

        _index = index;
        _strings = strings;
        var roots = new List<ConversationLinesRow>();
        foreach (var key in topics)
        {
            if (key is null)
            {
                throw new ArgumentException("A topic key is null.", nameof(topics));
            }

            var topic = index.Topic(key)
                ?? throw new ArgumentException($"Unknown topic '{key.Value}'.", nameof(topics));
            var lines = index.LinesOf(topic.Key, anchor);
            var group = ConversationLinesRow.ForGroup(topic, lines.Count, strings);
            _lines.Add(group, lines);
            roots.Add(group);
        }

        Roots = roots;
    }

    /// <summary>Gets one group row per topic, in the given order.</summary>
    public IReadOnlyList<ConversationLinesRow> Roots { get; }

    /// <summary>Never raised: the rows are immutable.</summary>
    public event EventHandler? RowsChanged
    {
        add { }
        remove { }
    }

    /// <summary>Whether a row is a group with at least one line in scope.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>Whether the row can be expanded.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public bool CanExpand(ConversationLinesRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return _lines.TryGetValue(row, out var lines) && lines.Count > 0;
    }

    /// <summary>A group's line rows in stored order, built once; a line row has none.</summary>
    /// <param name="row">A row of the table.</param>
    /// <param name="cancellationToken">Cancelled when the table refreshes or is disposed.</param>
    /// <returns>The same row objects on every call.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    /// <exception cref="ArgumentException">The row is a group of other rows.</exception>
    public ValueTask<IReadOnlyList<ConversationLinesRow>> ChildrenAsync(ConversationLinesRow row,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        cancellationToken.ThrowIfCancellationRequested();
        if (row.Kind == ConversationLinesRowKind.Line)
        {
            return ValueTask.FromResult<IReadOnlyList<ConversationLinesRow>>([]);
        }

        if (_children.TryGetValue(row, out var built))
        {
            return ValueTask.FromResult(built);
        }

        if (!_lines.TryGetValue(row, out var lines))
        {
            throw new ArgumentException("The group is not one of these rows.", nameof(row));
        }

        var children = new ConversationLinesRow[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            children[i] = ConversationLinesRow.ForLine(row.Topic, lines[i], i + 1, _index, _strings);
        }

        _children.Add(row, children);
        return ValueTask.FromResult<IReadOnlyList<ConversationLinesRow>>(children);
    }

    /// <summary>No row can be checked.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>False.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public bool CanCheck(ConversationLinesRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return false;
    }

    /// <summary>No row has a check to explain.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>Null.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public string? CheckBlockedReason(ConversationLinesRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return null;
    }

    /// <summary>The row's voice status, the same object the voice column shows.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>The status, or null for a group or a line with no voice.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public TableStatus? Status(ConversationLinesRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Voice;
    }

    /// <summary>The detail under a topic's group header, or null for a line.</summary>
    /// <param name="row">A row of the table.</param>
    public string? GroupDetail(ConversationLinesRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Detail;
    }
}
