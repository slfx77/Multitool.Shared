// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>
/// Records an application already builds as a <see cref="RecordNode" /> tree for the shared Records page: headings, their types,
/// and records whose data is a <see cref="RecordDocument" />.
/// </summary>
/// <remarks>
/// A root whose children are records is a type of its own under the heading the application names for it. A group inside a type,
/// such as the heads among character parts, fills the records' Part column. Every short field of a record is a column the table
/// can compare. Children that load later are not read.
/// </remarks>
public sealed class RecordNodeSource : IWorkspaceRecordSource
{
    private readonly IReadOnlyList<RecordNode> _roots;
    private readonly LocalizationController _localization;
    private readonly Func<string, string?>? _headingOf;
    private readonly IReadOnlyDictionary<string, string[]>? _columns;
    private readonly Func<object, Task>? _openLink;
    private readonly Dictionary<string, (string Name, List<WorkspaceRecord> Rows)> _types = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _typeOf = new(StringComparer.Ordinal);
    private string _first = string.Empty;

    /// <summary>Keeps the tree; <see cref="LoadAsync" /> reads it.</summary>
    /// <param name="roots">The headings and types, in the order the list shows them.</param>
    /// <param name="localization">The window's display language.</param>
    /// <param name="headingOf">The heading of a root that is a type of its own, by its key, or null for its own name.</param>
    /// <param name="columns">The columns each type starts with, by type key; a type left out starts with its first varying fields.</param>
    /// <param name="openLink">Opens a link that names no record, such as a file.</param>
    public RecordNodeSource(IReadOnlyList<RecordNode> roots, LocalizationController localization, Func<string, string?>? headingOf = null,
        IReadOnlyDictionary<string, string[]>? columns = null, Func<object, Task>? openLink = null)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(localization);
        (_roots, _localization, _headingOf, _columns, _openLink) = (roots, localization, headingOf, columns, openLink);
    }

    /// <inheritdoc />
    public IReadOnlyList<RecordTypeFamily> Families { get; private set; } = [];

    /// <inheritdoc />
    public string First => _first;

    /// <inheritdoc />
    public IReadOnlyList<string> Orders => [Shared("Records.Order.Name"), Shared("Records.Order.Index"), Shared("Records.Order.File")];

    /// <inheritdoc />
    public Task LoadAsync()
    {
        var headings = new List<(string Name, List<RecordTypeItem> Types)>();
        foreach (var root in _roots)
        {
            var children = root.KnownChildren ?? [];
            var isType = children.Any(static child => child.Data is RecordDocument);
            var name = isType ? _headingOf?.Invoke(root.Key) ?? root.DisplayName : root.DisplayName;
            var index = headings.FindIndex(heading => string.Equals(heading.Name, name, StringComparison.Ordinal));
            if (index < 0)
            {
                headings.Add((name, []));
                index = headings.Count - 1;
            }
            IReadOnlyList<RecordNode> groups = isType ? [root] : children;
            foreach (var group in groups)
            {
                var rows = new List<WorkspaceRecord>();
                Walk(group, null, group.DisplayName, rows);
                if (rows.Count == 0)
                {
                    continue;
                }
                _types[group.Key] = (group.DisplayName, rows);
                _typeOf[group.Key] = group.Key;
                foreach (var row in rows)
                {
                    _typeOf[row.Id] = group.Key;
                }
                if (_first.Length == 0)
                {
                    _first = rows[0].Id;
                }
                headings[index].Types.Add(new RecordTypeItem(group.Key, group.DisplayName, rows.Count));
            }
        }
        Families = [.. headings.Where(static heading => heading.Types.Count > 0).Select(static heading => new RecordTypeFamily(heading.Name, heading.Types))];
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public string? TypeOf(string id) => _typeOf.GetValueOrDefault(id);

    /// <inheritdoc />
    public string OrderColumn(string type, int order) => order == 1 ? Shared("Records.Column.Index") : Shared("Records.Column.File");

    /// <inheritdoc />
    public string SearchHint(string type) => string.Format(_localization.Language.Culture, Shared("Records.FindIn"), _types[type].Name);

    /// <inheritdoc />
    public (string Name, int Count) Describe(string type) => (_types[type].Name, _types[type].Rows.Count);

    /// <inheritdoc />
    public IReadOnlyList<string>? Compared(string type) => _columns?.GetValueOrDefault(type);

    /// <inheritdoc />
    public Task<IReadOnlyList<WorkspaceRecord>> ReadAsync(string type) => Task.FromResult<IReadOnlyList<WorkspaceRecord>>(_types[type].Rows);

    /// <inheritdoc />
    public Task OpenLinkAsync(object target) => _openLink?.Invoke(target) ?? Task.CompletedTask;

    // A type's rows are every record under it; a group inside it names the records' part.
    private void Walk(RecordNode node, string? part, string type, List<WorkspaceRecord> rows)
    {
        foreach (var child in node.KnownChildren ?? [])
        {
            if (child.Data is RecordDocument document)
            {
                rows.Add(Record(child, document, part, type));
            }
            else
            {
                Walk(child, child.DisplayName, type, rows);
            }
        }
    }

    private WorkspaceRecord Record(RecordNode node, RecordDocument document, string? part, string type)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        if (part is not null)
        {
            fields[Shared("Records.Column.Part")] = part;
        }
        foreach (var section in document.Sections)
        {
            if (section.Count is { } count)
            {
                fields[section.Title] = count.ToString(_localization.Language.Culture);
                continue;
            }
            foreach (var field in section.Fields)
            {
                if (field is { Name.Length: > 0, Value.Length: > 0 and <= 48, Children.Count: 0 } && !field.Value.Contains('\n'))
                {
                    fields.TryAdd(field.Name, field.Value);
                }
            }
        }
        fields.TryAdd(Shared("Records.Column.Index"), node.Key[(node.Key.LastIndexOf('/') + 1)..]);
        if (!string.IsNullOrEmpty(node.Detail))
        {
            fields[Shared("Records.Column.File")] = node.Detail;
        }
        // The caption names the file a record comes from, not its whole path.
        var caption = string.Join(" · ", new[] { part ?? type, document.Caption == node.Detail ? Path.GetFileName(node.Detail) : document.Caption }
            .Where(static text => !string.IsNullOrEmpty(text)));
        return new WorkspaceRecord(node.Key, node.DisplayName, caption, document.Sections, fields) { Editor = node.Id ?? string.Empty };
    }

    private string Shared(string key) =>
        SharedStrings.Create(_localization.Language.Culture, _localization.Language.IsPseudoLocalized).GetString(key);
}
