// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Code;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One record of an application's data; its fields are what the Records table can compare.</summary>
public sealed record WorkspaceRecord(string Id, string Name, string Caption, IReadOnlyList<RecordSection> Sections, IReadOnlyDictionary<string, string> Fields)
{
    /// <summary>The editor ID, searched with the name; empty when the format has none.</summary>
    public string Editor { get; init; } = string.Empty;
}

/// <summary>What one application puts into the shared Records page.</summary>
public interface IWorkspaceRecordSource
{
    /// <summary>The record types under their headings.</summary>
    IReadOnlyList<RecordTypeFamily> Families { get; }

    /// <summary>The record that opens without an address.</summary>
    string First { get; }

    /// <summary>The orders of the simple list, by name first.</summary>
    IReadOnlyList<string> Orders { get; }

    /// <summary>Columns every type has besides its fields, such as the editor ID.</summary>
    IReadOnlyList<TableColumn<WorkspaceRecord>> Keys => [];

    /// <summary>Whether records name others or files, for the Links page.</summary>
    bool HasLinks => true;

    /// <summary>Reads what the page needs before it opens.</summary>
    Task LoadAsync();

    /// <summary>The type of a record or of the type itself, or null when the source has no such record.</summary>
    string? TypeOf(string id);

    /// <summary>The column of a simple list's order after the first.</summary>
    string OrderColumn(string type, int order);

    /// <summary>The hint of the search box.</summary>
    string SearchHint(string type);

    /// <summary>The name and the number of records under the table.</summary>
    (string Name, int Count) Describe(string type);

    /// <summary>The columns a type starts with, or null for its first varying fields.</summary>
    IReadOnlyList<string>? Compared(string type);

    /// <summary>The records of a type.</summary>
    Task<IReadOnlyList<WorkspaceRecord>> ReadAsync(string type);

    /// <summary>The record an editor ID names, for the links in scripts.</summary>
    CodeLink? Link(string word) => null;

    /// <summary>A render beside the title, or null.</summary>
    UIElement? Portrait(WorkspaceRecord record) => null;

    /// <summary>Whether the records have check boxes. The table then keeps all of them and a type only narrows it.</summary>
    bool HasChecks => false;

    /// <summary>Whether a type and the source's own filters show a record.</summary>
    bool Shows(string type, WorkspaceRecord record) => true;

    /// <summary>The source's own inspector pages.</summary>
    IReadOnlyList<WorkspacePage> Pages => [];

    /// <summary>Whether one of the source's own pages applies to a record; a page that does not leaves the panel.</summary>
    bool ShowsPage(WorkspaceRecord record, string page) => true;

    /// <summary>Whether the source finds records of every type at once; the type list then starts with All types.</summary>
    bool FindsAll => false;

    /// <summary>Finds records of every type that hold a text, in the source's order.</summary>
    /// <param name="text">The search box's text, trimmed and not empty.</param>
    /// <param name="limit">The most records wanted; the page asks for one more than it shows, to tell a cut list.</param>
    /// <param name="cancellationToken">Cancelled when the text changes again or the page leaves All types.</param>
    /// <returns>The records found.</returns>
    Task<IReadOnlyList<WorkspaceRecord>> FindAllAsync(string text, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WorkspaceRecord>>([]);

    /// <summary>The command at the end of the toolbar, or null for Export CSV.</summary>
    UIElement? ToolbarCommand => null;

    /// <summary>Whether the toolbar shows Export CSV when the source names no command of its own.</summary>
    bool HasExportCsv => true;

    /// <summary>Connects the source with the table it filters and whose checked records it exports.</summary>
    void Attach(RecordTable<WorkspaceRecord> table, Action refilter) { }

    /// <summary>The record's commands.</summary>
    UIElement[] Commands(WorkspaceRecord record) => [];

    /// <summary>
    ///     Opens a link that names no record, such as a file, or an ID <see cref="TypeOf" /> does not place; records the page
    ///     opens itself.
    /// </summary>
    /// <param name="target">The link's target.</param>
    /// <returns>Completion after the application opened it.</returns>
    Task OpenLinkAsync(object target) => Task.CompletedTask;

    /// <summary>Names the group of the Links page a link is listed under, or null for the page's own grouping.</summary>
    /// <param name="target">A link target of the record's fields.</param>
    /// <returns>The group's display name, or null.</returns>
    string? LinkGroup(object target) => null;

    /// <summary>The picture a field names, or null.</summary>
    FrameworkElement? Picture(RecordField field) => null;
}
