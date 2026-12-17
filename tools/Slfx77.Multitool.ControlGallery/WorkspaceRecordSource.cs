// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Code;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>One record of the browser concept's data; its fields are what the table can compare.</summary>
internal sealed record WorkspaceRecord(string Id, string Name, string Caption, IReadOnlyList<RecordSection> Sections, IReadOnlyDictionary<string, string> Fields)
{
    internal string Editor { get; init; } = string.Empty;
}

/// <summary>What one application puts into the shared Records page.</summary>
internal interface IWorkspaceRecordSource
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

    /// <summary>The command at the end of the toolbar, or null for Export CSV.</summary>
    UIElement? ToolbarCommand => null;

    /// <summary>Connects the source with the table it filters and whose checked records it exports.</summary>
    void Attach(RecordTable<WorkspaceRecord> table, Action refilter) { }

    /// <summary>The record's commands.</summary>
    UIElement[] Commands(WorkspaceRecord record) => [];

    /// <summary>The picture a field names, or null.</summary>
    FrameworkElement? Picture(RecordField field) => null;
}

/// <summary>Pictures cut from the concept's sheets.</summary>
internal static class SheetPicture
{
    /// <summary>A part of a sheet at a scale.</summary>
    internal static Canvas Cut(string path, double sheetWidth, Rect part, double scale)
    {
        var sheet = new Image { Source = new BitmapImage(new Uri(path)), Width = sheetWidth * scale, Stretch = Stretch.Uniform };
        Canvas.SetLeft(sheet, -part.X * scale);
        Canvas.SetTop(sheet, -part.Y * scale);
        var size = new Size(part.Width * scale, part.Height * scale);
        return new Canvas
        {
            Width = size.Width, Height = size.Height, Clip = new RectangleGeometry { Rect = new Rect(new Point(), size) }, Children = { sheet }
        };
    }

    /// <summary>A picture in a frame with its caption, as under a record's texture row.</summary>
    internal static StackPanel Framed(UIElement picture, string caption) => new()
    {
        Spacing = 4,
        Children =
        {
            new Border { Child = picture, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left }
                .Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreStageBrush"),
            new TextBlock { Text = caption, Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] }
        }
    };
}
